using System.Diagnostics;
using System.Text.Json;
using NZBstreamer.Core.Downloaden;

namespace NZBstreamer.Core.Streamen;

public sealed record IngebouwdeOndertitel(int Nr, string? Taal, string Label, string Codec);

/// <summary>Leest tekstsporen uit een al gedownloade video en zet een gekozen spoor om naar WebVTT.</summary>
public static class IngebouwdeOndertitels
{
    private const int MaxUitvoer = 5 * 1024 * 1024;
    private static readonly HashSet<string> TekstCodecs = new(StringComparer.OrdinalIgnoreCase)
        { "subrip", "ass", "ssa", "webvtt", "mov_text", "text", "microdvd" };

    public static string? ZoekProbe() => Programma.Zoek(["ffprobe"], []);
    public static string? ZoekFfmpeg() => Programma.Zoek(["ffmpeg"], []);

    public static async Task<List<IngebouwdeOndertitel>> LijstAsync(string video, string ffprobe, CancellationToken ct = default)
    {
        var (code, json) = await DraaiAsync(ffprobe,
            ["-v", "error", "-show_entries", "stream=index,codec_type,codec_name:stream_tags=language,title:stream_disposition=forced", "-of", "json", video],
            512 * 1024, ct).ConfigureAwait(false);
        if (code != 0) return [];
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("streams", out var streams) || streams.ValueKind != JsonValueKind.Array) return [];
        var resultaat = new List<IngebouwdeOndertitel>();
        foreach (var stream in streams.EnumerateArray())
        {
            if (stream.GetProperty("codec_type").GetString() != "subtitle") continue;
            var codec = stream.GetProperty("codec_name").GetString() ?? "";
            if (!TekstCodecs.Contains(codec)) continue; // Bitmapsporen zijn geen WebVTT-tekst.
            var nr = stream.GetProperty("index").GetInt32();
            var tags = stream.TryGetProperty("tags", out var t) ? t : default;
            var codeTaal = tags.ValueKind == JsonValueKind.Object && tags.TryGetProperty("language", out var l) ? l.GetString() : null;
            var titel = tags.ValueKind == JsonValueKind.Object && tags.TryGetProperty("title", out var n) ? n.GetString() : null;
            var taal = Taal(codeTaal);
            var geforceerd = stream.TryGetProperty("disposition", out var d) && d.TryGetProperty("forced", out var f) && f.GetInt32() != 0;
            var label = !string.IsNullOrWhiteSpace(titel) ? titel.Trim() : taal switch { "nl" => "Nederlands", "en" => "Engels", _ => $"Ondertitelspoor {resultaat.Count + 1}" };
            if (geforceerd && !label.Contains("geforceerd", StringComparison.OrdinalIgnoreCase)) label += " (geforceerd)";
            resultaat.Add(new(nr, taal, label, codec));
            if (resultaat.Count >= 32) break;
        }
        return resultaat.OrderBy(x => x.Taal == "nl" ? 0 : x.Taal == "en" ? 1 : 2).ThenBy(x => x.Nr).ToList();
    }

    public static async Task<string?> AlsVttAsync(string video, int nr, string ffmpeg, CancellationToken ct = default)
    {
        var sporen = await LijstAsync(video, ZoekProbe() ?? throw new IOException("ffprobe ontbreekt."), ct).ConfigureAwait(false);
        if (sporen.All(x => x.Nr != nr)) return null;
        var (code, vtt) = await DraaiAsync(ffmpeg,
            ["-hide_banner", "-loglevel", "error", "-nostdin", "-i", video, "-map", $"0:{nr}", "-c:s", "webvtt", "-f", "webvtt", "pipe:1"],
            MaxUitvoer, ct).ConfigureAwait(false);
        return code == 0 && vtt.StartsWith("WEBVTT", StringComparison.Ordinal) ? vtt : null;
    }

    private static string? Taal(string? taal) => taal?.ToLowerInvariant() switch
    {
        "nl" or "nld" or "dut" or "dutch" => "nl",
        "en" or "eng" or "english" => "en",
        "de" or "deu" or "ger" or "german" => "de",
        "fr" or "fra" or "fre" or "french" => "fr",
        "es" or "spa" or "spanish" => "es",
        _ => null,
    };

    private static async Task<(int Code, string Uitvoer)> DraaiAsync(string programma, IEnumerable<string> args, int limiet, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(programma) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        foreach (var arg in args) psi.ArgumentList.Add(arg);
        using var p = Process.Start(psi) ?? throw new IOException($"Kan {Path.GetFileName(programma)} niet starten.");
        var fout = p.StandardError.ReadToEndAsync(ct);
        using var output = new MemoryStream();
        var buffer = new byte[16 * 1024];
        try
        {
            int n;
            while ((n = await p.StandardOutput.BaseStream.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
            {
                if (output.Length + n > limiet) { p.Kill(entireProcessTree: true); throw new InvalidDataException("De ondertiteluitvoer is te groot."); }
                output.Write(buffer, 0, n);
            }
            await p.WaitForExitAsync(ct).ConfigureAwait(false);
            await fout.ConfigureAwait(false);
        }
        catch (OperationCanceledException) { if (!p.HasExited) p.Kill(entireProcessTree: true); throw; }
        return (p.ExitCode, System.Text.Encoding.UTF8.GetString(output.ToArray()));
    }
}
