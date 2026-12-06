using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace NZBstreamer.Core.Plugins;

/// <summary>Toestand van een plugin voor het pluginscherm.</summary>
public sealed record PluginStatus(string Id, bool Draait, int? Poort, int Herstarts, string? Fout);

/// <summary>
/// Start plugins als los proces (3.1) en houdt ze in leven. Elke plugin krijgt via omgevingsvariabelen:
/// <list type="bullet">
/// <item><c>NZBSTREAMER_POORT</c>: luister op 127.0.0.1 op deze poort (de kern stuurt <c>/api/plugin/&lt;id&gt;/…</c> door);</item>
/// <item><c>NZBSTREAMER_URL</c> + <c>NZBSTREAMER_TOKEN</c>: de kern-API, met kop <c>X-Plugin-Token</c>;</item>
/// <item><c>NZBSTREAMER_DATA</c>: eigen gegevensmap; <c>NZBSTREAMER_PLUGIN</c>: het id.</item>
/// </list>
/// Een plugin moet <c>GET /health</c> beantwoorden. Crasht hij, dan herstart de kern hem (wachttijd loopt op tot 60 s).
/// </summary>
public sealed class PluginBeheer : IAsyncDisposable
{
    private readonly string pluginMap, dataMap;
    private readonly Func<string> kernUrl;
    private readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(2) };
    private readonly ConcurrentDictionary<string, Lopend> lopend = new();
    private readonly CancellationTokenSource stop = new();

    private sealed class Lopend
    {
        public required PluginManifest Manifest;
        public required string Token;
        public Process? Proces;
        public int Poort;
        public int Herstarts;
        public string? Fout;
        public bool Klaar;
    }

    public PluginBeheer(string dataMap, Func<string> kernUrl)
    {
        this.dataMap = dataMap;
        pluginMap = Path.Combine(dataMap, "plugins");
        this.kernUrl = kernUrl;
    }

    public IReadOnlyList<PluginStatus> Status() => lopend.Values.OrderBy(l => l.Manifest.Id, StringComparer.Ordinal)
        .Select(l => new PluginStatus(l.Manifest.Id, l.Klaar && l.Proces is { HasExited: false }, l.Klaar ? l.Poort : null, l.Herstarts, l.Fout)).ToList();

    /// <summary>Welke plugin hoort bij dit token? Null = onbekend (vergelijking in constante tijd).</summary>
    public PluginManifest? VanToken(string? token)
    {
        if (string.IsNullOrEmpty(token)) return null;
        var b = System.Text.Encoding.ASCII.GetBytes(token);
        return lopend.Values.FirstOrDefault(l => CryptographicOperations.FixedTimeEquals(System.Text.Encoding.ASCII.GetBytes(l.Token), b))?.Manifest;
    }

    /// <summary>Adres van een draaiende plugin, of null.</summary>
    public Uri? Adres(string id) => lopend.TryGetValue(id, out var l) && l.Klaar && l.Proces is { HasExited: false } ? new Uri($"http://127.0.0.1:{l.Poort}/") : null;

    /// <summary>Start alle geldige plugins (op de achtergrond; wacht niet).</summary>
    public void StartAlles()
    {
        foreach (var m in PluginCatalogus.Lees(pluginMap).Plugins)
            if (!lopend.ContainsKey(m.Id))
            {
                var l = new Lopend { Manifest = m, Token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)) };
                if (lopend.TryAdd(m.Id, l)) _ = Task.Run(() => HoudLevendAsync(l));
            }
    }

    private async Task HoudLevendAsync(Lopend l)
    {
        var wacht = TimeSpan.FromSeconds(2);
        while (!stop.IsCancellationRequested)
        {
            var begin = DateTime.UtcNow;
            try { await DraaiAsync(l).ConfigureAwait(false); }
            catch (Exception e) when (e is IOException or System.ComponentModel.Win32Exception or InvalidOperationException) { l.Fout = e.Message; }
            l.Klaar = false;
            if (stop.IsCancellationRequested) return;
            if (DateTime.UtcNow - begin > TimeSpan.FromMinutes(5)) wacht = TimeSpan.FromSeconds(2);    // liep een tijd goed
            l.Herstarts++;
            try { await Task.Delay(wacht, stop.Token).ConfigureAwait(false); } catch (OperationCanceledException) { return; }
            wacht = TimeSpan.FromSeconds(Math.Min(60, wacht.TotalSeconds * 2));
        }
    }

    private async Task DraaiAsync(Lopend l)
    {
        var m = l.Manifest;
        var map = Path.Combine(pluginMap, m.Id);
        var programma = Path.Combine(map, m.Programma);
        if (OperatingSystem.IsWindows() && !File.Exists(programma) && File.Exists(programma + ".exe")) programma += ".exe";
        if (!File.Exists(programma)) throw new IOException($"Programma niet gevonden: {m.Programma}");
        var eigen = Path.Combine(dataMap, "plugin-data", m.Id);
        Directory.CreateDirectory(eigen);
        l.Poort = VrijePoort();

        var psi = new ProcessStartInfo(programma) { WorkingDirectory = map, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        psi.Environment["NZBSTREAMER_POORT"] = l.Poort.ToString(System.Globalization.CultureInfo.InvariantCulture);
        psi.Environment["NZBSTREAMER_URL"] = kernUrl();
        psi.Environment["NZBSTREAMER_TOKEN"] = l.Token;
        psi.Environment["NZBSTREAMER_DATA"] = eigen;
        psi.Environment["NZBSTREAMER_PLUGIN"] = m.Id;

        var logPad = Path.Combine(eigen, "plugin.log");
        if (File.Exists(logPad) && new FileInfo(logPad).Length > 5_000_000) File.Delete(logPad);
        await using var log = new StreamWriter(new FileStream(logPad, FileMode.Append, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
        using var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
        p.OutputDataReceived += (_, e) => { if (e.Data is not null) lock (log) log.WriteLine(e.Data); };
        p.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (log) log.WriteLine(e.Data); };
        p.Start();
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        l.Proces = p;
        l.Fout = null;
        try
        {
            // Klaar zodra /health antwoordt (max 15 s).
            for (var i = 0; i < 60 && !p.HasExited && !stop.IsCancellationRequested; i++)
            {
                try
                {
                    using var r = await http.GetAsync($"http://127.0.0.1:{l.Poort}/health", stop.Token).ConfigureAwait(false);
                    if (r.IsSuccessStatusCode) { l.Klaar = true; break; }
                }
                catch (HttpRequestException) { }
                catch (TaskCanceledException) when (!stop.IsCancellationRequested) { }
                await Task.Delay(250, stop.Token).ConfigureAwait(false);
            }
            if (!l.Klaar && !p.HasExited) { l.Fout = "Plugin antwoordt niet op /health."; p.Kill(entireProcessTree: true); }
            await p.WaitForExitAsync(stop.Token).ConfigureAwait(false);
            if (l.Fout is null) l.Fout = $"Gestopt met code {p.ExitCode}.";
        }
        catch (OperationCanceledException) { }
        finally
        {
            if (!p.HasExited) try { p.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
        }
    }

    private static int VrijePoort()
    {
        using var t = new TcpListener(IPAddress.Loopback, 0);
        t.Start();
        return ((IPEndPoint)t.LocalEndpoint).Port;
    }

    public async ValueTask DisposeAsync()
    {
        await stop.CancelAsync().ConfigureAwait(false);
        foreach (var l in lopend.Values)
            if (l.Proces is { HasExited: false } p) try { p.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
        http.Dispose();
    }
}
