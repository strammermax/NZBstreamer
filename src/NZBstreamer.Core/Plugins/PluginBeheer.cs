using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace NZBstreamer.Core.Plugins;

/// <summary>Toestand van een plugin voor het pluginscherm.</summary>
public sealed record PluginStatus(string Id, bool Ingeschakeld, bool Draait, int? Poort, int Herstarts, string? Fout);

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
    private readonly Action<string, Exception?>? logFout;
    private readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(2) };
    private readonly ConcurrentDictionary<string, Lopend> lopend = new();
    private readonly object statusLock = new();
    private readonly HashSet<string> uitgeschakeld = new(StringComparer.Ordinal);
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
        public required CancellationTokenSource Cts;
        public Task? Taak;
    }

    public PluginBeheer(string dataMap, Func<string> kernUrl, Action<string, Exception?>? logFout = null)
    {
        this.dataMap = dataMap;
        pluginMap = Path.Combine(dataMap, "plugins");
        this.kernUrl = kernUrl;
        this.logFout = logFout;
        try { foreach (var id in File.ReadAllLines(StatusPad)) if (PluginPakket.GeldigId(id)) uitgeschakeld.Add(id); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        baan = OperatingSystem.IsWindows() ? MaakBaanDieKindprocessenMeesluit() : IntPtr.Zero;
    }

    // Een losgekoppeld proces (hard gekilld in Taakbeheer, crash) voert geen Dispose-/StopAsync-code
    // meer uit. Zonder deze Job staan geabandonneerde plugin-exe's dan nog te draaien; Windows sluit
    // zelf alle handles van een gekild proces, dus ook deze Job-handle, wat door
    // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE meteen alle toegewezen pluginprocessen meeneemt.
    private readonly nint baan;

    [StructLayout(LayoutKind.Sequential)]
    private struct JOBOBJECT_BASIC_LIMIT_INFORMATION
    {
        public long PerProcessUserTimeLimit, PerJobUserTimeLimit;
        public uint LimitFlags;
        public nuint MinimumWorkingSetSize, MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public nint Affinity;
        public uint PriorityClass, SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IO_COUNTERS { public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount, ReadTransferCount, WriteTransferCount, OtherTransferCount; }

    [StructLayout(LayoutKind.Sequential)]
    private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
    {
        public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
        public IO_COUNTERS IoInfo;
        public nuint ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
    }

    private const uint JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x2000;
    private const int JobObjectExtendedLimitInformation = 9;

    [DllImport("kernel32.dll", SetLastError = true)] private static extern nint CreateJobObjectW(nint lpJobAttributes, string? lpName);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool SetInformationJobObject(nint hJob, int JobObjectInfoClass, ref JOBOBJECT_EXTENDED_LIMIT_INFORMATION lpJobObjectInfo, uint cbJobObjectInfoLength);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool AssignProcessToJobObject(nint hJob, nint hProcess);

    private static nint MaakBaanDieKindprocessenMeesluit()
    {
        var hJob = CreateJobObjectW(IntPtr.Zero, null);
        if (hJob == IntPtr.Zero) return IntPtr.Zero;
        var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION { BasicLimitInformation = { LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE } };
        SetInformationJobObject(hJob, JobObjectExtendedLimitInformation, ref info, (uint)Marshal.SizeOf<JOBOBJECT_EXTENDED_LIMIT_INFORMATION>());
        return hJob;
    }

    private string StatusPad => Path.Combine(dataMap, "plugins-uitgeschakeld.json");

    public IReadOnlyList<PluginStatus> Status() => PluginCatalogus.Lees(pluginMap).Plugins.OrderBy(m => m.Id, StringComparer.Ordinal)
        .Select(m => {
            lopend.TryGetValue(m.Id, out var l);
            return new PluginStatus(m.Id, Ingeschakeld(m.Id), l?.Klaar == true && l.Proces is { HasExited: false }, l?.Klaar == true ? l.Poort : null, l?.Herstarts ?? 0, l?.Fout);
        }).ToList();

    public bool Ingeschakeld(string id) { lock (statusLock) return !uitgeschakeld.Contains(id); }

    public async Task<bool> ZetIngeschakeldAsync(string id, bool aan)
    {
        var m = PluginCatalogus.Lees(pluginMap).Plugins.FirstOrDefault(p => p.Id == id);
        if (m is null) return false;
        lock (statusLock)
        {
            if (aan) uitgeschakeld.Remove(id); else uitgeschakeld.Add(id);
            Directory.CreateDirectory(dataMap);
            var tijdelijk = StatusPad + ".nieuw";
            File.WriteAllLines(tijdelijk, uitgeschakeld.OrderBy(id => id, StringComparer.Ordinal));
            File.Move(tijdelijk, StatusPad, overwrite: true);
        }
        if (aan) Start(m); else await StopAsync(id).ConfigureAwait(false);
        return true;
    }

    /// <summary>Welke plugin hoort bij dit token? Null = onbekend (vergelijking in constante tijd).</summary>
    public PluginManifest? VanToken(string? token)
    {
        if (string.IsNullOrEmpty(token)) return null;
        var b = System.Text.Encoding.ASCII.GetBytes(token);
        return lopend.Values.FirstOrDefault(l => CryptographicOperations.FixedTimeEquals(System.Text.Encoding.ASCII.GetBytes(l.Token), b))?.Manifest;
    }

    /// <summary>Adres van een draaiende plugin, of null.</summary>
    public Uri? Adres(string id) => lopend.TryGetValue(id, out var l) && l.Klaar && l.Proces is { HasExited: false } ? new Uri($"http://127.0.0.1:{l.Poort}/") : null;

    public IReadOnlyList<(PluginManifest Manifest, Uri Adres)> Draaiende() => lopend.Values
        .Where(l => l.Klaar && l.Proces is { HasExited: false }).Select(l => (l.Manifest, new Uri($"http://127.0.0.1:{l.Poort}/"))).ToList();

    public async Task MeldGebeurtenisAsync(string soort, int aantal, CancellationToken ct = default, long? gebruikerId = null)
    {
        foreach (var (m, adres) in Draaiende().Where(x => x.Manifest.Gebeurtenissen?.Contains(soort) == true))
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromSeconds(5));
                using var inhoud = JsonContent.Create(new PluginGebeurtenis(soort, aantal, gebruikerId), PluginJson.Default.PluginGebeurtenis);
                using var antwoord = await http.PostAsync(new Uri(adres, "gebeurtenis"), inhoud, timeout.Token).ConfigureAwait(false);
                if (!antwoord.IsSuccessStatusCode)
                {
                    var details = await antwoord.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
                    logFout?.Invoke($"Plugin {m.Id} weigerde gebeurtenis {soort}: HTTP {(int)antwoord.StatusCode}. {details}", null);
                }
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { logFout?.Invoke($"Plugin {m.Id} reageerde niet op gebeurtenis {soort}.", e); }
    }

    /// <summary>Start alle geldige plugins (op de achtergrond; wacht niet).</summary>
    public void StartAlles()
    {
        foreach (var m in PluginCatalogus.Lees(pluginMap).Plugins) if (Ingeschakeld(m.Id)) Start(m);
    }

    /// <summary>Start één plugin (als hij nog niet loopt).</summary>
    public void Start(PluginManifest m)
    {
        if (stop.IsCancellationRequested || !Ingeschakeld(m.Id) || lopend.ContainsKey(m.Id)) return;
        var l = new Lopend { Manifest = m, Token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)), Cts = CancellationTokenSource.CreateLinkedTokenSource(stop.Token) };
        if (lopend.TryAdd(m.Id, l)) l.Taak = Task.Run(() => HoudLevendAsync(l));
    }

    /// <summary>Stopt één plugin en wacht tot het proces weg is (bestanden zijn daarna vrij). False = liep niet.</summary>
    public async Task<bool> StopAsync(string id)
    {
        if (!lopend.TryRemove(id, out var l)) return false;
        await l.Cts.CancelAsync().ConfigureAwait(false);
        if (l.Proces is { HasExited: false } p) try { p.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
        if (l.Taak is { } t) try { await t.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false); } catch (Exception e) when (e is TimeoutException or OperationCanceledException) { }
        l.Cts.Dispose();
        return true;
    }

    /// <summary>
    /// Installeert (of up-/downgradet) een plugin uit een ZIP (5.12). De ZIP wordt eerst veilig uitgepakt en gecontroleerd;
    /// pas daarna stopt de oude versie en komt de nieuwe op zijn plek. Instellingen en gegevens blijven staan.
    /// </summary>
    public async Task<PluginInstallatie> InstalleerAsync(Stream zip, bool starten = true, CancellationToken ct = default)
    {
        var tmp = Path.Combine(dataMap, "plugin-tmp");
        var (map, m) = await PluginPakket.UitpakkenAsync(zip, tmp, ct).ConfigureAwait(false);
        var doel = Path.Combine(pluginMap, m.Id);
        var oud = PluginCatalogus.Lees(pluginMap).Plugins.FirstOrDefault(p => p.Id == m.Id)?.Versie;
        await StopAsync(m.Id).ConfigureAwait(false);
        Directory.CreateDirectory(pluginMap);
        string? weg = null;
        if (Directory.Exists(doel))
        {
            weg = Path.Combine(tmp, "oud-" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(6)));
            Directory.Move(doel, weg);
        }
        try { Directory.Move(map, doel); }
        catch (IOException) { if (weg is not null) Directory.Move(weg, doel); throw; }       // oude versie terugzetten
        if (weg is not null) try { Directory.Delete(weg, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        if (starten) Start(m);
        return new PluginInstallatie(m, oud);
    }

    /// <summary>Stopt en verwijdert een plugin; met <paramref name="metGegevens"/> ook zijn gegevensmap. False = bestaat niet.</summary>
    public async Task<bool> VerwijderAsync(string id, bool metGegevens)
    {
        var doel = Path.Combine(pluginMap, id);
        if (!PluginPakket.GeldigId(id) || !Directory.Exists(doel)) return false;
        await StopAsync(id).ConfigureAwait(false);
        Directory.Delete(doel, true);
        lock (statusLock) { if (uitgeschakeld.Remove(id)) File.WriteAllLines(StatusPad, uitgeschakeld.OrderBy(pluginId => pluginId, StringComparer.Ordinal)); }
        var eigen = Path.Combine(dataMap, "plugin-data", id);
        if (metGegevens && Directory.Exists(eigen)) Directory.Delete(eigen, true);
        return true;
    }

    private async Task HoudLevendAsync(Lopend l)
    {
        var stop = l.Cts;
        var wacht = TimeSpan.FromSeconds(2);
        while (!stop.IsCancellationRequested)
        {
            var begin = DateTime.UtcNow;
            try { await DraaiAsync(l).ConfigureAwait(false); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or InvalidOperationException)
            { l.Fout = e.Message; logFout?.Invoke($"Plugin {l.Manifest.Id} kon niet starten of is gestopt.", e); }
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
        var stop = l.Cts;
        var map = Path.Combine(pluginMap, m.Id);
        var programma = Path.Combine(map, m.Programma);
        if (OperatingSystem.IsWindows() && !File.Exists(programma) && File.Exists(programma + ".exe")) programma += ".exe";
        var viaDotnet = false;
        if (!File.Exists(programma) && File.Exists(programma + ".dll"))
        {
            var dotnet = Environment.GetEnvironmentVariable("DOTNET_ROOT");
            var dotnetExe = OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet";
            var kandidaat = string.IsNullOrWhiteSpace(dotnet) ? null : Path.Combine(dotnet, dotnetExe);
            programma = kandidaat is not null && File.Exists(kandidaat) ? kandidaat : dotnetExe;
            viaDotnet = true;
        }
        else if (!File.Exists(programma)) throw new IOException($"Pluginprogramma ontbreekt: {m.Programma}.");
        if (viaDotnet && !HeeftAspNetCore10(programma))
            throw new IOException("Voor deze generieke plugin is de ASP.NET Core Runtime 10 nodig. Installeer versie 10.0 en start de plugin opnieuw.");
        var eigen = Path.Combine(dataMap, "plugin-data", m.Id);
        Directory.CreateDirectory(eigen);
        l.Poort = VrijePoort();

        var psi = new ProcessStartInfo(programma)
        {
            WorkingDirectory = map,
            UseShellExecute = false,
            CreateNoWindow = OperatingSystem.IsWindows(),
            WindowStyle = ProcessWindowStyle.Hidden,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        if (viaDotnet) psi.ArgumentList.Add(Path.Combine(map, m.Programma + ".dll"));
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
        p.ErrorDataReceived += (_, e) => { if (e.Data is not null) { lock (log) log.WriteLine(e.Data); logFout?.Invoke($"Plugin {m.Id}: {e.Data}", null); } };
        try { p.Start(); }
        catch (System.ComponentModel.Win32Exception e) when (viaDotnet)
        { throw new IOException("Voor deze generieke plugin is de ASP.NET Core Runtime 10 nodig. Installeer die runtime en start de plugin opnieuw.", e); }
        if (baan != IntPtr.Zero) try { AssignProcessToJobObject(baan, p.Handle); } catch (InvalidOperationException) { }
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
            if (!l.Klaar && !p.HasExited) { l.Fout = "Plugin antwoordt niet op /health."; logFout?.Invoke($"Plugin {m.Id} antwoordt niet op /health.", null); p.Kill(entireProcessTree: true); }
            await p.WaitForExitAsync(stop.Token).ConfigureAwait(false);
            if (l.Fout is null) l.Fout = $"Gestopt met code {p.ExitCode}.";
            if (p.ExitCode != 0) logFout?.Invoke($"Plugin {m.Id} stopte met code {p.ExitCode}.", null);
        }
        catch (OperationCanceledException) { }
        finally
        {
            if (!p.HasExited) try { p.Kill(entireProcessTree: true); p.WaitForExit(5000); } catch (InvalidOperationException) { }
        }
    }

    private static bool HeeftAspNetCore10(string dotnet)
    {
        try
        {
            using var proces = new Process { StartInfo = new ProcessStartInfo(dotnet, "--list-runtimes") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true } };
            if (!proces.Start()) return false;
            var regels = proces.StandardOutput.ReadToEnd() + proces.StandardError.ReadToEnd();
            return proces.WaitForExit(5000) && proces.ExitCode == 0 && regels.Split('\n').Any(r => r.StartsWith("Microsoft.AspNetCore.App 10.", StringComparison.Ordinal));
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or IOException) { return false; }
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
