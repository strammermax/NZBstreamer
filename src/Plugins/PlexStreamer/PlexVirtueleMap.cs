using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using NZBstreamer.Core.Streamen;
using NZBstreamer.Streamer;

namespace NZBstreamer.Plugins.PlexStreamer;

public sealed record PlexBestand(string Pad, long Grootte, string? StreamAdres, string? SchijfPad, bool Video, string NzbId);
public sealed record PlexMapItem(string Naam, bool Map, long Grootte);

/// <summary>Alleen-lezen catalogus van filmvideo's en bijbehorende lokale posters, ondertitels en NFO's.</summary>
public sealed class PlexVirtueleMap(HttpClient http, string bronMap)
{
    public const int BlokGrootte = 8 * 1024 * 1024;
    public const int MaxBlokken = 24;
    public const int MaxMetingenPerRonde = 50;
    private string root = Path.GetFullPath(bronMap);
    private Dictionary<string, PlexBestand> bestanden = new(StringComparer.OrdinalIgnoreCase);
    private readonly object cacheSlot = new();
    private readonly Dictionary<(string Pad, int Blok), LinkedListNode<((string Pad, int Blok) Sleutel, byte[] Bytes)>> cache = [];
    private readonly LinkedList<((string Pad, int Blok) Sleutel, byte[] Bytes)> volgorde = [];
    private readonly ConcurrentDictionary<(string Pad, int Blok), Lazy<Task<byte[]>>> bezig = new();

    public IReadOnlyDictionary<string, PlexBestand> Bestanden => Volatile.Read(ref bestanden);

    public async Task VernieuwAsync(IEnumerable<StreamerItem> items, CancellationToken ct)
        => await VernieuwAsync(items, root, null, ct);

    public async Task VernieuwAsync(IEnumerable<StreamerItem> items, string bron, string? serverAdres, CancellationToken ct)
    {
        root = Path.GetFullPath(bron);
        var server = Uri.TryCreate(serverAdres, UriKind.Absolute, out var expected) ? expected : null;
        var vorige = Bestanden.Values.Where(x => x.Video).ToDictionary(x => x.NzbId, StringComparer.Ordinal);
        var nieuw = new Dictionary<string, PlexBestand>(StringComparer.OrdinalIgnoreCase);
        var metingen = 0;
        foreach (var item in items)
        {
            ct.ThrowIfCancellationRequested();
            var delen = item.Pad.Replace('\\', '/').Split('/');
            if (delen.Length != 3 || delen[0] != "Films" || !delen[2].EndsWith(".strm", StringComparison.OrdinalIgnoreCase)) continue;
            var strm = PadBinnenBron(item.Pad);
            if (!File.Exists(strm)) continue;
            var adres = (await File.ReadAllTextAsync(strm, ct)).Trim();
            if (!Uri.TryCreate(adres, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") ||
                !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Fragment) || !uri.AbsolutePath.StartsWith("/api/stream/", StringComparison.Ordinal)) continue;
            if (server is not null && (uri.Scheme != server.Scheme || !string.Equals(uri.Host, server.Host, StringComparison.OrdinalIgnoreCase) || uri.Port != server.Port)) continue;
            var folder = delen[1];
            if (vorige.TryGetValue(item.NzbId, out var eerder) && eerder.StreamAdres == adres &&
                string.Equals(Path.GetDirectoryName(eerder.Pad)?.Replace('\\', '/'), folder, StringComparison.OrdinalIgnoreCase))
                nieuw[eerder.Pad] = eerder;
            else if (metingen >= MaxMetingenPerRonde)
            {
                VoegSidecarsToe(nieuw, item, strm, folder);
                continue;
            }
            else
            {
                metingen++;
            try
            {
                using var head = new HttpRequestMessage(HttpMethod.Head, uri);
                using var response = await http.SendAsync(head, HttpCompletionOption.ResponseHeadersRead, ct);
                if (!response.IsSuccessStatusCode) continue; // ingepakt of niet beschikbaar
                var size = response.Content.Headers.ContentLength;
                var ext = Extensie(response.Content.Headers.ContentType?.MediaType);
                if (size is null or <= 0 || ext is null) continue;
                var title = Path.GetFileNameWithoutExtension(delen[2]);
                var virtueel = $"{folder}/{title}{ext}";
                nieuw[virtueel] = new(virtueel, size.Value, adres, null, true, item.NzbId);
            }
            catch (Exception e) when (e is HttpRequestException or IOException or UnauthorizedAccessException or TaskCanceledException)
            {
                if (e is OperationCanceledException && ct.IsCancellationRequested) throw;
            }
            }
            VoegSidecarsToe(nieuw, item, strm, folder);
        }
        Volatile.Write(ref bestanden, nieuw);
        lock (cacheSlot) { cache.Clear(); volgorde.Clear(); }
    }

    private void VoegSidecarsToe(Dictionary<string, PlexBestand> nieuw, StreamerItem item, string strm, string folder)
    {
        foreach (var sidecar in Directory.EnumerateFiles(Path.GetDirectoryName(strm)!))
        {
            var ext = Path.GetExtension(sidecar).ToLowerInvariant();
            if (ext is not (".jpg" or ".jpeg" or ".png" or ".srt" or ".nfo")) continue;
            var safePath = PadBinnenBron(sidecar);
            var path = $"{folder}/{Path.GetFileName(sidecar)}";
            nieuw.TryAdd(path, new(path, new FileInfo(safePath).Length, null, safePath, false, item.NzbId));
        }
    }

    public IReadOnlyList<string> Mappen(string? pad)
    {
        if (string.IsNullOrEmpty(pad) || pad == "/")
            return Bestanden.Keys.Select(x => x.Split('/')[0]).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToArray();
        var prefix = pad.Trim('/') + "/";
        return Bestanden.Keys.Where(x => x.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .Select(x => x[prefix.Length..]).Where(x => !x.Contains('/')).Order(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public IReadOnlyList<PlexMapItem> Kinderen(string? pad)
    {
        var prefix = string.IsNullOrEmpty(pad) || pad == "/" ? "" : pad.Trim('/') + "/";
        var children = new Dictionary<string, PlexMapItem>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Bestanden.Values)
        {
            if (!file.Pad.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
            var rest = file.Pad[prefix.Length..];
            var slash = rest.IndexOf('/');
            if (slash >= 0) children.TryAdd(rest[..slash], new(rest[..slash], true, 0));
            else children[rest] = new(rest, false, file.Grootte);
        }
        return children.Values.OrderBy(x => x.Naam, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public PlexBestand? Bestand(string pad) => Bestanden.TryGetValue(pad.TrimStart('/').Replace('\\', '/'), out var x) ? x : null;

    public async Task<byte[]> LeesAsync(string pad, long offset, int lengte, CancellationToken ct = default)
    {
        var file = Bestand(pad) ?? throw new FileNotFoundException();
        if (offset < 0 || lengte < 0 || offset >= file.Grootte || lengte == 0) return [];
        var eind = Math.Min(file.Grootte, offset + lengte);
        if (!file.Video)
        {
            var bytes = new byte[(int)(eind - offset)];
            await using var fs = new FileStream(file.SchijfPad!, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.Asynchronous | FileOptions.RandomAccess);
            fs.Position = offset;
            var gelezen = await fs.ReadAsync(bytes, ct);
            return gelezen == bytes.Length ? bytes : bytes[..gelezen];
        }
        var output = new byte[(int)(eind - offset)];
        var geschreven = 0;
        while (offset < eind)
        {
            var blok = (int)(offset / BlokGrootte);
            var data = await LeesBlokAsync(file, blok, ct);
            var binnen = (int)(offset - (long)blok * BlokGrootte);
            var n = (int)Math.Min(Math.Min(data.Length - binnen, eind - offset), output.Length - geschreven);
            if (n <= 0) throw new IOException("De mediaserver gaf een onvolledig blok terug.");
            data.AsMemory(binnen, n).CopyTo(output.AsMemory(geschreven));
            offset += n;
            geschreven += n;
        }
        return output;
    }

    private async Task<byte[]> LeesBlokAsync(PlexBestand file, int blok, CancellationToken ct)
    {
        var key = (file.Pad, blok);
        lock (cacheSlot) if (cache.TryGetValue(key, out var hit)) { volgorde.Remove(hit); volgorde.AddFirst(hit); return hit.Value.Bytes; }
        var lazy = bezig.GetOrAdd(key, _ => new Lazy<Task<byte[]>>(() => HaalBlokAsync(file, blok, ct), LazyThreadSafetyMode.ExecutionAndPublication));
        try
        {
            var bytes = await lazy.Value;
            lock (cacheSlot)
            {
                if (!cache.ContainsKey(key))
                {
                    var node = volgorde.AddFirst((key, bytes)); cache[key] = node;
                    while (cache.Count > MaxBlokken) { var last = volgorde.Last!; cache.Remove(last.Value.Sleutel); volgorde.RemoveLast(); }
                }
            }
            return bytes;
        }
        finally { bezig.TryRemove(key, out _); }
    }

    private async Task<byte[]> HaalBlokAsync(PlexBestand file, int blok, CancellationToken ct)
    {
        var start = (long)blok * BlokGrootte;
        var expected = (int)Math.Min(BlokGrootte, file.Grootte - start);
        for (var poging = 0; poging < 2; poging++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, file.StreamAdres);
            request.Headers.Range = new RangeHeaderValue(start, start + expected - 1);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (response.StatusCode != HttpStatusCode.PartialContent) continue;
            var bytes = await response.Content.ReadAsByteArrayAsync(ct);
            if (bytes.Length == expected && response.Content.Headers.ContentRange?.From == start && response.Content.Headers.ContentRange?.To == start + expected - 1) return bytes;
        }
        throw new IOException("De mediaserver gaf een onvolledig bytebereik terug.");
    }

    public string PadBinnenBron(string relatief)
    {
        var full = Path.GetFullPath(Path.IsPathFullyQualified(relatief) ? relatief : Path.Combine(root, relatief.Replace('/', Path.DirectorySeparatorChar)));
        var prefix = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Pad valt buiten de bronmap.");
        var directory = Directory.Exists(full) ? full : Path.GetDirectoryName(full)!;
        for (var parent = directory; parent.Length >= root.Length; parent = Path.GetDirectoryName(parent) ?? "")
        {
            if ((Directory.Exists(parent) || File.Exists(parent)) && (File.GetAttributes(parent) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("Koppelingen in de bronmap zijn niet toegestaan.");
            if (string.Equals(parent, root, StringComparison.OrdinalIgnoreCase)) break;
        }
        return full;
    }

    private static string? Extensie(string? mime) => mime?.ToLowerInvariant() switch
    {
        "video/x-matroska" => ".mkv", "video/mp4" => ".mp4", "video/x-msvideo" => ".avi", "video/quicktime" => ".mov",
        "video/webm" => ".webm", "video/mp2t" => ".ts", "video/mpeg" => ".mpg", "video/x-ms-wmv" => ".wmv", _ => null
    };
}
