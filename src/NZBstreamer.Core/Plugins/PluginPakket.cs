using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace NZBstreamer.Core.Plugins;

/// <summary>Uitkomst van een installatie: het nieuwe manifest en de versie die er stond (null = nieuw).</summary>
public sealed record PluginInstallatie(PluginManifest Plugin, string? VorigeVersie);

/// <summary>Een pluginpakket (ZIP) dat niet geïnstalleerd kan worden; de melding is voor de gebruiker.</summary>
public sealed class PluginPakketFout(string melding) : Exception(melding);

/// <summary>
/// Pluginpakket (5.12): een ZIP met <c>plugin.json</c> in de root (of in één map in de root) plus het programma.
/// Uitpakken gebeurt veilig: geen paden buiten de map, grenzen aan aantal en grootte, manifest gecontroleerd.
/// </summary>
public static class PluginPakket
{
    public const long MaxZip = 200L << 20;          // 200 MB
    public const long MaxUitgepakt = 1L << 30;      // 1 GB
    public const int MaxBestanden = 10_000;

    public static bool GeldigId(string id) => id.Length is > 0 and <= 64 && id.All(ch => char.IsAsciiLetterLower(ch) || char.IsAsciiDigit(ch) || ch == '-');

    /// <summary>Pakt uit in een nieuwe map onder <paramref name="tmpMap"/>; geeft map en manifest. Gooit <see cref="PluginPakketFout"/>.</summary>
    public static async Task<(string Map, PluginManifest Manifest)> UitpakkenAsync(Stream zip, string tmpMap, CancellationToken ct = default)
    {
        Directory.CreateDirectory(tmpMap);
        var naam = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(6));
        var zipPad = Path.Combine(tmpMap, naam + ".zip");
        var map = Path.Combine(tmpMap, "nieuw-" + naam);
        try
        {
            await using (var f = new FileStream(zipPad, FileMode.CreateNew, FileAccess.Write))
                await Kopieer(zip, f, MaxZip, "Het pakket is groter dan 200 MB.", ct).ConfigureAwait(false);
            await PakUit(zipPad, map, ct).ConfigureAwait(false);
            var m = Lees(map);
            MaakUitvoerbaar(map, m);
            return (map, m);
        }
        catch
        {
            try { if (Directory.Exists(map)) Directory.Delete(map, true); } catch (IOException) { }
            throw;
        }
        finally
        {
            File.Delete(zipPad);
        }
    }

    private static async Task PakUit(string zipPad, string map, CancellationToken ct)
    {
        ZipArchive zip;
        var bestand = File.OpenRead(zipPad);
        try { zip = await ZipArchive.CreateAsync(bestand, ZipArchiveMode.Read, leaveOpen: false, entryNameEncoding: null, ct).ConfigureAwait(false); }
        catch (InvalidDataException) { await bestand.DisposeAsync().ConfigureAwait(false); throw new PluginPakketFout("Dit is geen geldig ZIP-bestand."); }
        await using var _ = zip.ConfigureAwait(false);
        if (zip.Entries.Count > MaxBestanden) throw new PluginPakketFout("Het pakket bevat te veel bestanden.");

        // plugin.json in de root, of alles in één map met daarin plugin.json.
        var namen = zip.Entries.Select(e => e.FullName.Replace('\\', '/')).ToList();
        var voorvoegsel = "";
        if (!namen.Contains("plugin.json"))
        {
            var tops = namen.Select(n => n.Split('/')[0]).Distinct().ToList();
            if (tops.Count == 1 && namen.Contains(tops[0] + "/plugin.json")) voorvoegsel = tops[0] + "/";
            else throw new PluginPakketFout("plugin.json ontbreekt in het pakket.");
        }

        var basis = Path.GetFullPath(map) + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(basis);
        long totaal = 0;
        foreach (var e in zip.Entries)
        {
            var rel = e.FullName.Replace('\\', '/');
            if (!rel.StartsWith(voorvoegsel, StringComparison.Ordinal)) continue;
            rel = rel[voorvoegsel.Length..];
            if (rel.Length == 0) continue;
            var doel = Path.GetFullPath(Path.Combine(basis, rel.Replace('/', Path.DirectorySeparatorChar)));
            if (!doel.StartsWith(basis, StringComparison.Ordinal) || Path.IsPathRooted(rel) || rel.Contains(':'))
                throw new PluginPakketFout("Het pakket bevat een ongeldig pad.");
            if (rel.EndsWith('/')) { Directory.CreateDirectory(doel); continue; }
            Directory.CreateDirectory(Path.GetDirectoryName(doel)!);
            var bron = await e.OpenAsync(ct).ConfigureAwait(false);
            await using (bron.ConfigureAwait(false))
            await using (var uit = new FileStream(doel, FileMode.CreateNew, FileAccess.Write))
                totaal += await Kopieer(bron, uit, MaxUitgepakt - totaal, "Het pakket is uitgepakt groter dan 1 GB.", ct).ConfigureAwait(false);
        }
    }

    private static PluginManifest Lees(string map)
    {
        PluginManifest? m;
        try { m = JsonSerializer.Deserialize(File.ReadAllText(Path.Combine(map, "plugin.json")), PluginJson.Default.PluginManifest); }
        catch (JsonException e) { throw new PluginPakketFout("plugin.json is ongeldig: " + e.Message); }
        if (PluginCatalogus.Fout(m, null) is { } f) throw new PluginPakketFout("plugin.json: " + f + ".");
        var prog = Path.Combine(map, m!.Programma);
        if (!File.Exists(prog) && !(OperatingSystem.IsWindows() && File.Exists(prog + ".exe")))
            throw new PluginPakketFout($"Het programma '{m.Programma}' staat niet in het pakket.");
        return m;
    }

    /// <summary>ZIP bewaart het uitvoerrecht niet altijd: op Linux/macOS het programma uitvoerbaar maken.</summary>
    private static void MaakUitvoerbaar(string map, PluginManifest m)
    {
        if (OperatingSystem.IsWindows()) return;
        var prog = Path.Combine(map, m.Programma);
        if (File.Exists(prog))
            File.SetUnixFileMode(prog, File.GetUnixFileMode(prog) | UnixFileMode.UserRead | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute);
    }

    private static async Task<long> Kopieer(Stream bron, Stream doel, long max, string teGroot, CancellationToken ct)
    {
        var buf = new byte[81920];
        long n = 0;
        int r;
        while ((r = await bron.ReadAsync(buf, ct).ConfigureAwait(false)) > 0)
        {
            n += r;
            if (n > max) throw new PluginPakketFout(teGroot);
            await doel.WriteAsync(buf.AsMemory(0, r), ct).ConfigureAwait(false);
        }
        return n;
    }
}
