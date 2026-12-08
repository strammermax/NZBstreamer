using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using NZBstreamer.Core.Downloaden;
using NZBstreamer.Core.Nntp;

namespace NZBstreamer.Core.Spotnet;

public sealed record Afbeelding(string Pad, string Type);
public sealed record AfbeeldingCacheInfo(int Items,long Bytes);

/// <summary>
/// Spotafbeeldingen één keer van de newsserver halen en op schijf bewaren (<c>data/afbeeldingen</c>). Optioneel een
/// verkleinde versie (posterbreedte) via ffmpeg. Gelijktijdige aanvragen voor dezelfde spot delen één ophaalactie;
/// "geen afbeelding" wordt ook onthouden. De map blijft onder <c>maxBytes</c> (oudste eerst weg).
/// </summary>
public sealed class AfbeeldingCache(string map, Func<IOverzichtBron> koppen, Func<IArtikelBron> bodies, Func<string?> ffmpeg, long maxBytes = 500L * 1024 * 1024)
{
    private readonly ConcurrentDictionary<string, Lazy<Task<Afbeelding?>>> bezig = new();
    private readonly SemaphoreSlim tegelijk = new(4, 4);
    private int schrijfteller;

    public static readonly int[] Breedtes = [200, 400];

    public AfbeeldingCacheInfo Info()
    {
        if(!Directory.Exists(map))return new(0,0);
        var files=new DirectoryInfo(map).EnumerateFiles("*",SearchOption.AllDirectories).ToArray();return new(files.Length,files.Sum(f=>f.Length));
    }
    public async Task WisAsync(CancellationToken ct=default)
    {
        var slots=0;
        try{for(;slots<4;slots++)await tegelijk.WaitAsync(ct);if(!Directory.Exists(map))return;foreach(var f in Directory.EnumerateFiles(map,"*",SearchOption.AllDirectories)){ct.ThrowIfCancellationRequested();File.Delete(f);}foreach(var d in Directory.EnumerateDirectories(map,"*",SearchOption.AllDirectories).OrderByDescending(x=>x.Length))Directory.Delete(d);}
        finally{for(var i=0;i<slots;i++)tegelijk.Release();}
    }

    public async Task<Afbeelding?> HaalAsync(string messageId, int? breedte, CancellationToken ct = default)
    {
        var id = messageId.Trim().Trim('<', '>');
        var sleutel = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(id)))[..32];
        var basis = Path.Combine(map, sleutel[..2], sleutel);
        var origineel = await Gedeeld(basis, () => OrigineelAsync(id, basis)).WaitAsync(ct).ConfigureAwait(false);
        if (origineel is null || breedte is null) return origineel;
        var b = Breedtes.FirstOrDefault(x => x >= breedte, Breedtes[^1]);
        var klein = $"{basis}-{b}.jpg";
        return await Gedeeld(klein, () => VerkleinAsync(origineel, klein, b)).WaitAsync(ct).ConfigureAwait(false) ?? origineel;
    }

    private Task<Afbeelding?> Gedeeld(string sleutel, Func<Task<Afbeelding?>> maak)
    {
        var lui = bezig.GetOrAdd(sleutel, _ => new Lazy<Task<Afbeelding?>>(maak));
        _ = lui.Value.ContinueWith(_ => bezig.TryRemove(new(sleutel, lui)), TaskScheduler.Default);
        return lui.Value;
    }

    private async Task<Afbeelding?> OrigineelAsync(string id, string basis)
    {
        foreach (var (ext, type) in Typen)
            if (File.Exists(basis + ext)) { Raak(basis + ext); return new(basis + ext, type); }
        if (File.Exists(basis + ".geen") && File.GetLastWriteTimeUtc(basis + ".geen") > DateTime.UtcNow.AddDays(-1)) return null;

        await tegelijk.WaitAsync().ConfigureAwait(false);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(basis)!);
            byte[]? bytes = null;
            try
            {
                if (await SpotDetail.LeesAsync(koppen(), id).ConfigureAwait(false) is { Afbeelding.Count: > 0 } s)
                    bytes = await SpotDetail.LeesBinairAsync(bodies(), s.Afbeelding, gecomprimeerd: false, 5 * 1024 * 1024).ConfigureAwait(false);
            }
            catch (Exception e) when (e is ArtikelNietGevonden or ArgumentException or InvalidDataException) { }
            var type = bytes is null ? null : Soort(bytes);
            if (type is null)
            {
                await File.WriteAllBytesAsync(basis + ".geen", []).ConfigureAwait(false);
                return null;
            }
            var pad = basis + Typen.First(t => t.Type == type).Ext;
            await SchrijfAsync(pad, bytes!).ConfigureAwait(false);
            return new(pad, type);
        }
        finally { tegelijk.Release(); }
    }

    private async Task<Afbeelding?> VerkleinAsync(Afbeelding bron, string doel, int breedte)
    {
        if (File.Exists(doel)) { Raak(doel); return new(doel, "image/jpeg"); }
        if (ffmpeg() is not { } f) return null;
        var tijdelijk = doel + ".tmp.jpg";
        var (code, _) = await Programma.DraaiAsync(f, ["-hide_banner", "-loglevel", "error", "-nostdin", "-y", "-i", bron.Pad,
            "-vf", $"scale='min({breedte},iw)':-2", "-frames:v", "1", "-q:v", "4", tijdelijk], CancellationToken.None).ConfigureAwait(false);
        if (code != 0 || !File.Exists(tijdelijk)) { File.Delete(tijdelijk); return null; }
        File.Move(tijdelijk, doel, overwrite: true);
        Opruimen();
        return new(doel, "image/jpeg");
    }

    private async Task SchrijfAsync(string pad, byte[] bytes)
    {
        var tijdelijk = pad + ".tmp";
        await File.WriteAllBytesAsync(tijdelijk, bytes).ConfigureAwait(false);
        File.Move(tijdelijk, pad, overwrite: true);
        Opruimen();
    }

    private static void Raak(string pad)
    {
        try { File.SetLastAccessTimeUtc(pad, DateTime.UtcNow); } catch (IOException) { }
    }

    /// <summary>Elke 50 schrijfacties: boven het maximum de minst recent gebruikte bestanden weg.</summary>
    private void Opruimen()
    {
        if (Interlocked.Increment(ref schrijfteller) % 50 != 0 || !Directory.Exists(map)) return;
        var bestanden = new DirectoryInfo(map).EnumerateFiles("*", SearchOption.AllDirectories).OrderBy(f => f.LastAccessTimeUtc).ToList();
        var totaal = bestanden.Sum(f => f.Length);
        foreach (var f in bestanden)
        {
            if (totaal <= maxBytes * 9 / 10) break;
            totaal -= f.Length;
            try { f.Delete(); } catch (IOException) { }
        }
    }

    private static readonly (string Ext, string Type)[] Typen = [(".jpg", "image/jpeg"), (".png", "image/png"), (".gif", "image/gif"), (".webp", "image/webp")];

    public static string? Soort(byte[] b) => b switch
    {
        [0xFF, 0xD8, ..] => "image/jpeg",
        [0x89, 0x50, 0x4E, 0x47, ..] => "image/png",
        [0x47, 0x49, 0x46, ..] => "image/gif",
        [0x52, 0x49, 0x46, 0x46, _, _, _, _, 0x57, 0x45, 0x42, 0x50, ..] => "image/webp",
        _ => null,
    };
}
