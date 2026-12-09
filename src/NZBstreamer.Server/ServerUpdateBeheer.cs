using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using NZBstreamer.Core.Instellingen;

namespace NZBstreamer.Server;

public sealed record ServerUpdateStatus(string HuidigeVersie, string? NieuwsteVersie, string? Tag, string? ReleaseUrl,
    string? Bestand, string? Sha256, string Fase, string? Melding, DateTimeOffset? Gecontroleerd);

/// <summary>Zoekt pc-v releases op GitHub en controleert downloadbestanden met de SHA-256-digest van GitHub.</summary>
public sealed class ServerUpdateBeheer(string dataMap, Version huidigeVersie)
{
    private const string ReleaseApi = "https://api.github.com/repos/strammermax/NZBstreamer/releases?per_page=100";
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(10) };
    private readonly SemaphoreSlim controleSlot = new(1, 1);
    private ReleaseUpdate? beschikbaar;
    private ServerUpdateStatus status = new(huidigeVersie.ToString(), null, null, null, null, null, "onbekend", null, null);

    public ServerUpdateStatus Status => Volatile.Read(ref status);

    public ServerUpdateStatus ZetFase(string fase, string? melding) => Publiceer(Status with { Fase = fase, Melding = melding });

    public async Task<ServerUpdateStatus> ControleerAsync(CancellationToken ct = default)
    {
        await controleSlot.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            Volatile.Write(ref status, Status with { Fase = "controleren", Melding = null });
            using var request = NieuwVerzoek(ReleaseApi);
            using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false), cancellationToken: ct).ConfigureAwait(false);
            var nieuwste = json.RootElement.EnumerateArray()
                .Select(LeesRelease)
                .Where(r => r is not null)
                .Cast<Release>()
                .Where(r => r.Versie > huidigeVersie)
                .OrderByDescending(r => r.Versie)
                .FirstOrDefault();
            if (nieuwste is null)
            {
                beschikbaar = null;
                return Publiceer(new(huidigeVersie.ToString(), huidigeVersie.ToString(), null, null, null, null, "actueel", "NZBstreamer is actueel.", DateTimeOffset.UtcNow));
            }

            var assetNaam = AssetNaam(nieuwste.Versie);
            var asset = nieuwste.Assets.FirstOrDefault(a => a.Naam == assetNaam)
                ?? throw new InvalidDataException($"De release {nieuwste.Tag} bevat geen ondersteund updatebestand ({assetNaam}).");
            if (!asset.Digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) || asset.Digest.Length != 71
                || !asset.Digest[7..].All(Uri.IsHexDigit))
                throw new InvalidDataException("GitHub leverde geen geldige SHA-256-digest voor het updatebestand.");
            beschikbaar = new(nieuwste.Tag, nieuwste.Versie, nieuwste.Url, asset.Naam, asset.AssetApiUrl, asset.Digest[7..].ToLowerInvariant());
            return Publiceer(new(huidigeVersie.ToString(), nieuwste.Versie.ToString(), nieuwste.Tag, nieuwste.Url, asset.Naam,
                asset.Digest[7..].ToLowerInvariant(), "beschikbaar", $"Versie {nieuwste.Versie} is beschikbaar.", DateTimeOffset.UtcNow));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception e) when (e is HttpRequestException or IOException or JsonException or InvalidDataException or InvalidOperationException)
        {
            beschikbaar = null;
            return Publiceer(Status with { Fase = "fout", Melding = e.Message, Gecontroleerd = DateTimeOffset.UtcNow });
        }
        finally { controleSlot.Release(); }
    }

    public async Task<string> DownloadAsync(CancellationToken ct = default)
    {
        var release = beschikbaar ?? throw new InvalidOperationException("Controleer eerst of er een update beschikbaar is.");
        var map = Path.Combine(dataMap, "updates", release.Tag);
        Directory.CreateDirectory(map);
        var doel = Path.Combine(map, release.Bestandsnaam);
        var tijdelijk = doel + ".download";
        try
        {
            using var request = NieuwVerzoek(release.AssetApiUrl);
            request.Headers.Accept.Clear();
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/octet-stream"));
            using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            await using (var bron = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
            await using (var doelStream = new FileStream(tijdelijk, FileMode.Create, FileAccess.Write, FileShare.None, 128 * 1024, FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await bron.CopyToAsync(doelStream, ct).ConfigureAwait(false);
                await doelStream.FlushAsync(ct).ConfigureAwait(false);
                doelStream.Flush(flushToDisk: true);
            }
            await using var controle = File.OpenRead(tijdelijk);
            var hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(controle, ct).ConfigureAwait(false));
            if (!CryptographicOperations.FixedTimeEquals(Convert.FromHexString(hash), Convert.FromHexString(release.Sha256)))
                throw new InvalidDataException("De SHA-256-controle van de GitHub-download is mislukt.");
            File.Move(tijdelijk, doel, overwrite: true);
            Publiceer(Status with { Fase = "gedownload", Melding = "De release is gedownload en de SHA-256-controle is geslaagd." });
            return doel;
        }
        catch
        {
            try { File.Delete(tijdelijk); } catch (IOException) { }
            throw;
        }
    }

    private ServerUpdateStatus Publiceer(ServerUpdateStatus nieuw)
    {
        Volatile.Write(ref status, nieuw);
        return nieuw;
    }

    private static HttpRequestMessage NieuwVerzoek(string url)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd("NZBstreamer-updater/1.0");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return request;
    }

    private string AssetNaam(Version versie)
    {
        var v = versie.ToString();
        if (OperatingSystem.IsWindows() && RuntimeInformation.ProcessArchitecture == Architecture.X64) return $"nzbstreamer-{v}-x64.msi";
        if (OperatingSystem.IsLinux())
        {
            var architectuur = RuntimeInformation.ProcessArchitecture switch
            {
                Architecture.X64 => "linux-x64",
                Architecture.Arm64 => "linux-arm64",
                _ => throw new PlatformNotSupportedException("Automatische serverupdates zijn beschikbaar voor Linux x64 en arm64.")
            };
            return $"nzbstreamer-{v}-{architectuur}.tar.gz";
        }
        throw new PlatformNotSupportedException("Automatische serverupdates zijn beschikbaar voor Windows x64 en Linux x64/arm64.");
    }

    private static Release? LeesRelease(JsonElement e)
    {
        if (!e.TryGetProperty("tag_name", out var tagJson) || tagJson.GetString() is not { } tag || !tag.StartsWith("pc-v", StringComparison.Ordinal)
            || !Version.TryParse(tag[4..], out var versie) || !e.TryGetProperty("assets", out var assets)) return null;
        var url = e.TryGetProperty("html_url", out var html) ? html.GetString() : null;
        var bestanden = assets.EnumerateArray().Select(a => new ReleaseBestand(
            a.GetProperty("name").GetString() ?? "",
            a.GetProperty("url").GetString() ?? "",
            a.TryGetProperty("digest", out var digest) ? digest.GetString() ?? "" : "",
            a.TryGetProperty("size", out var size) ? size.GetInt64() : 0)).ToArray();
        return new(tag, versie, url ?? "", bestanden);
    }

    private sealed record Release(string Tag, Version Versie, string Url, ReleaseBestand[] Assets);
    private sealed record ReleaseBestand(string Naam, string AssetApiUrl, string Digest, long Grootte);
    private sealed record ReleaseUpdate(string Tag, Version Versie, string ReleaseUrl, string Bestandsnaam, string AssetApiUrl, string Sha256);
}
