using System.Diagnostics;

namespace NZBstreamer.Core.Downloaden;

public enum UitpakUitslag { Ok, WachtwoordFout, Mislukt }

/// <summary>Poort: archief uitpakken (RAR/7z/ZIP). Uitvoerbare bestanden worden nooit uitgepakt.</summary>
public interface IUitpakker
{
    Task<(UitpakUitslag Uitslag, string Melding)> PakUitAsync(string archief, string doel, string? wachtwoord, CancellationToken ct);

    /// <summary>Heeft het archief een wachtwoord nodig? null = onbekend (dan wordt een werkend wachtwoord niet onthouden).</summary>
    Task<bool?> VersleuteldAsync(string archief, CancellationToken ct) => Task.FromResult<bool?>(null);
}

/// <summary>Poort: release herstellen met PAR2.</summary>
public interface IHersteller
{
    Task<bool> HerstelAsync(string par2Index, CancellationToken ct);
}

/// <summary>Adapter: 7-Zip als los programma (7z / 7zz / 7za). Geen shell; argumenten als lijst.</summary>
public sealed class ZevenZip(string programma) : IUitpakker
{
    /// <summary>Bestanden die nooit uitgepakt worden.</summary>
    public static readonly string[] Uitgesloten = ["*.exe", "*.com", "*.bat", "*.cmd", "*.scr", "*.msi", "*.dll", "*.ps1", "*.vbs", "*.js", "*.lnk", "*.jar", "*.sh"];

    public static ZevenZip? Zoek()
        => Programma.Zoek(["7z", "7zz", "7za"], [@"C:\Program Files\7-Zip\7z.exe", @"C:\Program Files (x86)\7-Zip\7z.exe"]) is { } p ? new ZevenZip(p) : null;

    public async Task<(UitpakUitslag, string)> PakUitAsync(string archief, string doel, string? wachtwoord, CancellationToken ct)
    {
        // -p altijd meegeven (leeg = geen), anders wacht 7-Zip op invoer.
        List<string> args = ["x", "-y", "-bd", "-o" + doel, "-p" + (wachtwoord ?? "")];
        args.AddRange(Uitgesloten.Select(u => "-xr!" + u));
        args.Add(archief);
        var (code, uit) = await Programma.DraaiAsync(programma, args, ct).ConfigureAwait(false);
        if (code is 0 or 1) return (UitpakUitslag.Ok, "");
        if (uit.Contains("Wrong password", StringComparison.OrdinalIgnoreCase) || uit.Contains("Can not open encrypted archive", StringComparison.OrdinalIgnoreCase))
            return (UitpakUitslag.WachtwoordFout, "Wachtwoord klopt niet.");
        return (UitpakUitslag.Mislukt, $"Uitpakken mislukt (7-Zip code {code}).");
    }

    /// <summary>Alleen de inhoudsopgave lezen (snel): versleutelde koppen of "Encrypted = +" bij een bestand.</summary>
    public async Task<bool?> VersleuteldAsync(string archief, CancellationToken ct)
    {
        var (code, uit) = await Programma.DraaiAsync(programma, ["l", "-slt", "-p", archief], ct).ConfigureAwait(false);
        if (uit.Contains("Wrong password", StringComparison.OrdinalIgnoreCase) || uit.Contains("Can not open encrypted archive", StringComparison.OrdinalIgnoreCase)) return true;
        if (code != 0) return null;
        return uit.Contains("Encrypted = +", StringComparison.Ordinal);
    }
}

/// <summary>Adapter: par2cmdline (<c>par2 r</c>).</summary>
public sealed class Par2(string programma) : IHersteller
{
    public static Par2? Zoek() => Programma.Zoek(["par2"], []) is { } p ? new Par2(p) : null;

    public async Task<bool> HerstelAsync(string par2Index, CancellationToken ct)
        => (await Programma.DraaiAsync(programma, ["r", "-q", par2Index], ct).ConfigureAwait(false)).Code == 0;
}

public static class Programma
{
    /// <summary>Mappen met meegeleverde hulpprogramma's (zie tools/README.md): naast de server, dan bovenliggend (ontwikkelen).</summary>
    public static IEnumerable<string> ToolMappen()
    {
        var os = OperatingSystem.IsWindows() ? "windows" : "linux";
        for (var map = new DirectoryInfo(AppContext.BaseDirectory); map is not null; map = map.Parent)
        {
            yield return Path.Combine(map.FullName, "tools", os);
            yield return Path.Combine(map.FullName, "tools");
        }
    }

    public static string? Zoek(string[] namen, string[] vasteplekken)
    {
        var exts = OperatingSystem.IsWindows() ? new[] { ".exe", "" } : [""];
        foreach (var map in ToolMappen().Concat((Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)))
            foreach (var n in namen)
                foreach (var e in exts)
                    if (File.Exists(Path.Combine(map, n + e))) return Path.Combine(map, n + e);
        return vasteplekken.FirstOrDefault(File.Exists);
    }

    public static async Task<(int Code, string Uitvoer)> DraaiAsync(string programma, IEnumerable<string> args, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(programma) { RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true, UseShellExecute = false, CreateNoWindow = true };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi) ?? throw new IOException($"Kan {Path.GetFileName(programma)} niet starten.");
        p.StandardInput.Close();
        var uit = p.StandardOutput.ReadToEndAsync(ct);
        var fout = p.StandardError.ReadToEndAsync(ct);
        try { await p.WaitForExitAsync(ct).ConfigureAwait(false); }
        catch (OperationCanceledException) { try { p.Kill(entireProcessTree: true); } catch { } throw; }
        return (p.ExitCode, await uit.ConfigureAwait(false) + await fout.ConfigureAwait(false));
    }
}
