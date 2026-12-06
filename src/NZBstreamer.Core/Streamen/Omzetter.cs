using System.Diagnostics;
using System.Globalization;
using NZBstreamer.Core.Downloaden;

namespace NZBstreamer.Core.Streamen;

/// <summary>
/// Zet tijdens het kijken om naar fragmented MP4 voor de browser: video gekopieerd (geen herencoderen, weinig CPU),
/// geluid naar AAC stereo. Bron is een URL (dan kan ffmpeg zelf zoeken met Range) of een stream via stdin.
/// </summary>
public sealed class Omzetter(string ffmpeg)
{
    public static Omzetter? Zoek() => Programma.Zoek(["ffmpeg"], []) is { } p ? new Omzetter(p) : null;

    /// <param name="url">Bron als http-URL; null = <paramref name="invoer"/> via stdin.</param>
    /// <param name="start">Beginpositie in seconden (doorspoelen = opnieuw aanvragen met start).</param>
    public async Task ZetOmAsync(string? url, Stream? invoer, double start, IReadOnlyDictionary<string, string> headers, Stream uitvoer, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(ffmpeg) { RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = url is null, UseShellExecute = false, CreateNoWindow = true };
        foreach (var a in Argumenten(url, start, headers)) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi) ?? throw new IOException("Kan ffmpeg niet starten.");
        _ = p.StandardError.BaseStream.CopyToAsync(Stream.Null, CancellationToken.None);   // leeg houden, anders blokkeert ffmpeg
        try
        {
            var invoeren = url is null && invoer is not null
                ? Task.Run(async () => { try { await invoer.CopyToAsync(p.StandardInput.BaseStream, ct).ConfigureAwait(false); } catch (IOException) { } finally { try { p.StandardInput.Close(); } catch { } } }, CancellationToken.None)
                : Task.CompletedTask;
            await p.StandardOutput.BaseStream.CopyToAsync(uitvoer, ct).ConfigureAwait(false);
            await invoeren.ConfigureAwait(false);
            await p.WaitForExitAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            if (!p.HasExited) try { p.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
        }
    }

    internal static List<string> Argumenten(string? url, double start, IReadOnlyDictionary<string, string> headers)
    {
        List<string> a = ["-hide_banner", "-loglevel", "error", "-nostdin"];
        if (url is null) a.Remove("-nostdin");
        if (start > 0) a.AddRange(["-ss", start.ToString("0.###", CultureInfo.InvariantCulture)]);
        if (url is not null && headers.Count > 0) a.AddRange(["-headers", string.Concat(headers.Select(h => $"{h.Key}: {h.Value}\r\n"))]);
        a.AddRange(["-i", url ?? "pipe:0",
            "-map", "0:v:0", "-map", "0:a:0?", "-sn", "-dn",
            "-c:v", "copy", "-c:a", "aac", "-ac", "2", "-b:a", "192k",
            "-movflags", "frag_keyframe+empty_moov+default_base_moof", "-f", "mp4", "pipe:1"]);
        return a;
    }
}
