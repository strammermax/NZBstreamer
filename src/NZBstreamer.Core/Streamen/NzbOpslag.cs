using System.Security.Cryptography;
using NZBstreamer.Core.Nzb;

namespace NZBstreamer.Core.Streamen;

/// <summary>Bewaart geüploade NZB's in <c>data/nzb/{id}.nzb</c>; id = eerste 16 hex-tekens van de SHA-256 (zelfde NZB = zelfde id).</summary>
public sealed class NzbOpslag(string map)
{
    public const int MaxGrootte = 32 * 1024 * 1024;
    private string Map => Path.Combine(map, "nzb");

    /// <summary>Controleert (parseert) en bewaart. Gooit <see cref="NzbFout"/> bij ongeldige inhoud.</summary>
    public (string Id, NzbDocument Nzb) Bewaar(byte[] inhoud)
    {
        if (inhoud.Length > MaxGrootte) throw new NzbFout($"NZB is groter dan {MaxGrootte / 1024 / 1024} MB.");
        var nzb = NzbParser.Lees(new MemoryStream(inhoud, writable: false)).Sorteer();
        if (nzb.Bestanden.Count == 0) throw new NzbFout("De NZB bevat geen bestanden.");
        var id = Convert.ToHexStringLower(SHA256.HashData(inhoud))[..16];
        Directory.CreateDirectory(Map);
        var pad = Pad(id);
        if (!File.Exists(pad)) { File.WriteAllBytes(pad + ".nieuw", inhoud); File.Move(pad + ".nieuw", pad, overwrite: true); }
        return (id, nzb);
    }

    public NzbDocument? Lees(string id)
    {
        if (!GeldigId(id) || !File.Exists(Pad(id))) return null;
        using var f = File.OpenRead(Pad(id));
        return NzbParser.Lees(f).Sorteer();
    }

    /// <summary>Leest de oorspronkelijke NZB-bytes om ze ongewijzigd naar een externe downloader te sturen.</summary>
    public byte[]? LeesBytes(string id) => GeldigId(id) && File.Exists(Pad(id)) ? File.ReadAllBytes(Pad(id)) : null;

    /// <summary>Alle opgeslagen NZB-ids (voor de nachtelijke controle, 5.8).</summary>
    public IEnumerable<string> Ids() => Directory.Exists(Map)
        ? Directory.EnumerateFiles(Map, "*.nzb").Select(Path.GetFileNameWithoutExtension).OfType<string>().Where(GeldigId) : [];

    public static bool GeldigId(string id) => id.Length == 16 && id.All(char.IsAsciiHexDigitLower);
    private string Pad(string id) => Path.Combine(Map, id + ".nzb");

    private static readonly string[] Video = [".mkv", ".mp4", ".m4v", ".avi", ".ts", ".m2ts", ".webm", ".mov", ".wmv", ".mpg"];

    /// <summary>Het af te spelen bestand: het grootste videobestand. Null als er geen los videobestand is (bijv. alleen RAR).</summary>
    public static NzbBestand? KiesVideo(NzbDocument nzb)
        => nzb.Bestanden.Where(b => IsVideo(b.Bestandsnaam)).MaxBy(b => b.TotaleGrootte);

    public static bool IsVideo(string naam) => Video.Contains(Path.GetExtension(naam).ToLowerInvariant());

    public static string ContentType(string naam) => Path.GetExtension(naam).ToLowerInvariant() switch
    {
        ".mkv" => "video/x-matroska",
        ".mp4" or ".m4v" => "video/mp4",
        ".webm" => "video/webm",
        ".avi" => "video/x-msvideo",
        ".ts" or ".m2ts" => "video/mp2t",
        ".mov" => "video/quicktime",
        ".mp3" => "audio/mpeg",
        ".flac" => "audio/flac",
        ".m4a" => "audio/mp4",
        ".aac" => "audio/aac",
        ".ogg" => "audio/ogg",
        ".opus" => "audio/ogg",
        ".wav" => "audio/wav",
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        _ => "application/octet-stream",
    };
}
