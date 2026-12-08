using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Drawing;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Principal;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;
using System.Runtime.InteropServices;
using NZBstreamer.Core.Instellingen;
using System.Windows.Forms;

namespace NZBstreamer.Desktop;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if (args.Contains("--ServiceTray", StringComparer.OrdinalIgnoreCase))
        {
            Application.Run(new ServiceTrayContext());
            return;
        }
        if (args.Contains("--ClientOnly", StringComparer.OrdinalIgnoreCase))
        {
            ClientModus.Start(args);
            return;
        }
        var dataIndex = Array.FindIndex(args, a => a.Equals("--Data", StringComparison.OrdinalIgnoreCase));
        var dataMap = dataIndex >= 0 && dataIndex + 1 < args.Length ? args[dataIndex + 1] : args.FirstOrDefault(a => a.StartsWith("--Data=", StringComparison.OrdinalIgnoreCase))?.Split('=', 2)[1];
        dataMap ??= Environment.GetEnvironmentVariable("NZBSTREAMER_DESKTOP_DATA");
        if (string.IsNullOrWhiteSpace(dataMap))
            dataMap = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NZBstreamer", "data");
        else dataMap = Path.GetFullPath(dataMap);
        Directory.CreateDirectory(dataMap);
        InitialiseerGebruikersmodus(dataMap);

        var sid = WindowsIdentity.GetCurrent().User?.Value ?? Environment.UserName;
        var mapHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(dataMap.ToUpperInvariant())))[..16];
        using var enkel = new Mutex(initiallyOwned: true, $"Local\\NZBstreamer-{sid}-{mapHash}", out var eerste);
        if (!eerste)
        {
            OpenBestaandeAsync(dataMap).GetAwaiter().GetResult();
            return;
        }
        try { File.Delete(Path.Combine(dataMap, "desktop-port.txt")); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        Application.Run(new TrayContext(dataMap));
    }

    private static async Task OpenBestaandeAsync(string dataMap)
    {
        var poortPad = Path.Combine(dataMap, "desktop-port.txt");
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        for (var poging = 0; poging < 60; poging++)
        {
            try
            {
                if (int.TryParse(File.ReadAllText(poortPad).Trim(), out var poort) && poort is > 0 and <= 65535)
                {
                    var adres = $"http://127.0.0.1:{poort}";
                    using var antwoord = await http.GetAsync(adres + "/api/health");
                    if (antwoord.IsSuccessStatusCode)
                    {
                        Process.Start(new ProcessStartInfo(adres) { UseShellExecute = true });
                        return;
                    }
                }
            }
            catch (IOException) { }
            catch (HttpRequestException) { }
            catch (TaskCanceledException) { }
            await Task.Delay(500);
        }
        MessageBox.Show("NZBstreamer is al gestart, maar de webpagina antwoordt nog niet.", "NZBstreamer", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    internal static void InitialiseerGebruikersmodus(string dataMap)
    {
        var modusPad = Path.Combine(dataMap, "gebruikers-modus.txt");
        if (File.Exists(modusPad) || File.Exists(Path.Combine(dataMap, "gebruikers.db")) || File.Exists(Path.Combine(dataMap, "settings.json"))) return;
        try
        {
            var modus = Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\Software\NZBstreamer", "AccountMode", "Een") as string;
            File.WriteAllText(modusPad, string.Equals(modus, "Meerdere", StringComparison.OrdinalIgnoreCase) ? "meerdere" : "een");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
    }
}

internal static class ClientModus
{
    private sealed record ClientInstellingen(string ServerAdres);

    public static void Start(string[] args)
    {
        var instellingenPad = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NZBstreamer", "client.json");
        var adresIndex = Array.FindIndex(args, a => a.Equals("--ClientUrl", StringComparison.OrdinalIgnoreCase));
        var adres = adresIndex >= 0 && adresIndex + 1 < args.Length ? args[adresIndex + 1] : LeesAdres(instellingenPad);
        if (!ClientServerAdres.IsGeldig(adres)) adres = VraagAdres(adres, instellingenPad);
        else if (adresIndex >= 0 && !BewaarAdres(adres!, instellingenPad)) return;
        if (adres is not null) Application.Run(new ClientTrayContext(adres, instellingenPad));
    }

    internal static string? VraagAdres(string? huidig, string instellingenPad)
    {
        while (true)
        {
            using var dialoog = new Form
            {
                Text = "NZBstreamer-server",
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterScreen,
                MinimizeBox = false,
                MaximizeBox = false,
                Width = 440,
                Height = 150
            };
            var uitleg = new Label { Text = "Vul het adres van de NZBstreamer-server in:", Left = 12, Top = 12, Width = 400 };
            var invoer = new TextBox { Left = 12, Top = 38, Width = 400, Text = huidig ?? "http://" };
            var opslaan = new Button { Text = "Opslaan", Left = 250, Top = 72, Width = 78, DialogResult = DialogResult.OK };
            var annuleren = new Button { Text = "Annuleren", Left = 334, Top = 72, Width = 78, DialogResult = DialogResult.Cancel };
            dialoog.Controls.AddRange([uitleg, invoer, opslaan, annuleren]);
            dialoog.AcceptButton = opslaan;
            dialoog.CancelButton = annuleren;
            if (dialoog.ShowDialog() != DialogResult.OK) return null;
            huidig = invoer.Text.Trim();
            if (!ClientServerAdres.IsGeldig(huidig))
            {
                MessageBox.Show("Vul een geldig http- of https-serveradres in.", "NZBstreamer-server", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                huidig = null;
                continue;
            }
            if (BewaarAdres(huidig, instellingenPad)) return huidig;
        }
    }

    private static bool BewaarAdres(string adres, string instellingenPad)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(instellingenPad)!);
            File.WriteAllText(instellingenPad, JsonSerializer.Serialize(new ClientInstellingen(adres)));
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show($"Het serveradres kon niet worden opgeslagen: {e.Message}", "NZBstreamer-server", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    private static string? LeesAdres(string pad)
    {
        try { return JsonSerializer.Deserialize<ClientInstellingen>(File.ReadAllText(pad))?.ServerAdres; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }
}

internal sealed class ClientTrayContext : ApplicationContext
{
    private readonly NotifyIcon icoon;
    private readonly string instellingenPad;
    private string adres;

    public ClientTrayContext(string adres, string instellingenPad)
    {
        this.adres = adres;
        this.instellingenPad = instellingenPad;
        var menu = new ContextMenuStrip();
        menu.Items.Add(new ToolStripMenuItem("Openen", null, (_, _) => Openen()) { Font = new Font(SystemFonts.MenuFont ?? Control.DefaultFont, FontStyle.Bold) });
        menu.Items.Add(new ToolStripMenuItem("Serveradres instellen", null, (_, _) => WijzigAdres()));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Sluiten", null, (_, _) => ExitThread()));
        icoon = new NotifyIcon
        {
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application,
            Text = "NZBstreamer-client",
            ContextMenuStrip = menu,
            Visible = true
        };
        icoon.DoubleClick += (_, _) => Openen();
        Openen();
    }

    private void Openen()
    {
        try { Process.Start(new ProcessStartInfo(adres) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception e)
        { MessageBox.Show($"De serverpagina kon niet worden geopend: {e.Message}", "NZBstreamer-server", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private void WijzigAdres()
    {
        var bijgewerkt = ClientModus.VraagAdres(adres, instellingenPad);
        if (bijgewerkt is not null) adres = bijgewerkt;
    }

    protected override void ExitThreadCore()
    {
        icoon.Visible = false;
        icoon.Dispose();
        base.ExitThreadCore();
    }
}

internal sealed class ServiceTrayContext : ApplicationContext
{
    private const string ServiceNaam = "NZBstreamer";
    private const string ServerAdres = "http://127.0.0.1:8100";
    private readonly string dataMap = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "NZBstreamer", "data");
    private readonly NotifyIcon icoon;
    private readonly ToolStripMenuItem status;
    private readonly ToolStripMenuItem starten;
    private readonly ToolStripMenuItem stoppen;
    private readonly ToolStripMenuItem herstarten;
    private readonly System.Windows.Forms.Timer timer;
    private ServiceLogboekVenster? terminal;
    private bool statusLezen;
    private bool sluiten;
    private string? gebruikersModus;

    public ServiceTrayContext()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add(new ToolStripMenuItem("Openen", null, (_, _) => Openen()) { Font = new Font(SystemFonts.MenuFont ?? Control.DefaultFont, FontStyle.Bold) });
        menu.Items.Add(new ToolStripMenuItem("Terminal", null, (_, _) => OpenTerminal()));
        menu.Items.Add(new ToolStripSeparator());
        status = new ToolStripMenuItem("Serverstatus: controleren…") { Enabled = false };
        menu.Items.Add(status);
        starten = new ToolStripMenuItem("Server starten", null, async (_, _) => await BedienServiceAsync("start"));
        stoppen = new ToolStripMenuItem("Server stoppen", null, async (_, _) => await BedienServiceAsync("stop"));
        herstarten = new ToolStripMenuItem("Server herstarten", null, async (_, _) => await HerstartServiceAsync());
        menu.Items.Add(starten); menu.Items.Add(stoppen); menu.Items.Add(herstarten);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Sluiten", null, (_, _) => ExitThread()));
        icoon = new NotifyIcon
        {
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application,
            Text = "NZBstreamer-service",
            ContextMenuStrip = menu,
            Visible = true
        };
        icoon.DoubleClick += (_, _) => Openen();
        gebruikersModus = LeesGebruikersmodus();
        timer = new System.Windows.Forms.Timer { Interval = 3000 };
        timer.Tick += async (_, _) =>
        {
            await ControleerGebruikersmodusAsync();
            await VernieuwStatusAsync();
        };
        timer.Start();
        _ = VernieuwStatusAsync();
        Openen();
    }

    private void Openen()
    {
        try { Process.Start(new ProcessStartInfo(ServerAdres) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception e)
        { MessageBox.Show($"De serverpagina kon niet worden geopend: {e.Message}", "NZBstreamer", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private void OpenTerminal()
    {
        if (terminal is null || terminal.IsDisposed) terminal = new ServiceLogboekVenster(Path.Combine(dataMap, "verbruik.db"));
        terminal.Show(); terminal.WindowState = FormWindowState.Normal; terminal.BringToFront(); terminal.Activate();
    }

    private async Task BedienServiceAsync(string actie)
    {
        try
        {
            var (code, uitvoer) = await VoerScUitAsync(actie);
            if (code != 0 && !(actie == "stop" && uitvoer.Contains("1062", StringComparison.Ordinal)))
                MessageBox.Show($"De serveractie is mislukt: {uitvoer.Trim()}", "NZBstreamer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            await VernieuwStatusAsync();
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or TimeoutException or System.ComponentModel.Win32Exception)
        { MessageBox.Show($"De server kon niet worden bediend: {e.Message}", "NZBstreamer", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    private async Task VernieuwStatusAsync()
    {
        if (statusLezen || sluiten) return;
        statusLezen = true;
        try
        {
            var (code, uitvoer) = await VoerScUitAsync("query");
            var draait = code == 0 && Regex.IsMatch(uitvoer, @"STATE\s*:\s*4(?:\s|$)", RegexOptions.IgnoreCase);
            status.Text = draait ? "Serverstatus: draait" : "Serverstatus: gestopt";
            icoon.Text = draait ? "NZBstreamer-service draait" : "NZBstreamer-service gestopt";
            starten.Enabled = !draait;
            stoppen.Enabled = draait;
            herstarten.Enabled = draait;
        }
        catch { status.Text = "Serverstatus: onbekend"; icoon.Text = "NZBstreamer-service"; }
        finally { statusLezen = false; }
    }

    private async Task ControleerGebruikersmodusAsync()
    {
        var modus = LeesGebruikersmodus();
        if (modus is null || gebruikersModus is null || string.Equals(modus, gebruikersModus, StringComparison.OrdinalIgnoreCase)) return;
        gebruikersModus = modus;
        icoon.BalloonTipTitle = "NZBstreamer wordt herstart";
        icoon.BalloonTipText = "De gebruikersmodus is gewijzigd; de server wordt opnieuw gestart om de netwerktoegang bij te werken.";
        icoon.ShowBalloonTip(7000);
        await HerstartServiceAsync();
    }

    private async Task HerstartServiceAsync()
    {
        await BedienServiceAsync("stop");
        for (var poging = 0; poging < 20; poging++)
        {
            var (_, statusText) = await VoerScUitAsync("query");
            if (Regex.IsMatch(statusText, @"STATE\s*:\s*1(?:\s|$)", RegexOptions.IgnoreCase)) break;
            await Task.Delay(500);
        }
        await BedienServiceAsync("start");
    }

    private string? LeesGebruikersmodus()
    {
        try { return File.ReadAllText(Path.Combine(dataMap, "gebruikers-modus.txt")).Trim(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    private static async Task<(int ExitCode, string Output)> VoerScUitAsync(string actie)
    {
        var resultaat = await Task.Run(() =>
        {
            using var proces = new Process
            {
                StartInfo = new ProcessStartInfo("sc.exe", $"{actie} {ServiceNaam}")
                {
                    UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true
                }
            };
            proces.Start();
            var uitvoer = proces.StandardOutput.ReadToEnd() + proces.StandardError.ReadToEnd();
            if (!proces.WaitForExit(5000)) { proces.Kill(entireProcessTree: true); throw new TimeoutException("Windows heeft niet op de serviceopdracht geantwoord."); }
            return (proces.ExitCode, uitvoer);
        });
        return resultaat;
    }

    protected override void ExitThreadCore()
    {
        sluiten = true;
        timer.Stop(); timer.Dispose();
        terminal?.Dispose();
        icoon.Visible = false; icoon.Dispose();
        base.ExitThreadCore();
    }
}

internal sealed class ServiceLogboekVenster : Form
{
    private readonly string databasePad;
    private readonly TextBox inhoud = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font(FontFamily.GenericMonospace, 9) };

    public ServiceLogboekVenster(string databasePad)
    {
        this.databasePad = databasePad;
        Text = "NZBstreamer - Terminal"; Width = 900; Height = 560; StartPosition = FormStartPosition.CenterScreen;
        var verversen = new Button { Text = "Verversen", Dock = DockStyle.Top, Height = 32 };
        verversen.Click += (_, _) => LaadLogboek();
        Controls.Add(inhoud); Controls.Add(verversen);
        LaadLogboek();
    }

    private void LaadLogboek()
    {
        try
        {
            using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = databasePad, Mode = SqliteOpenMode.ReadOnly }.ToString());
            db.Open(); using var query = db.CreateCommand();
            query.CommandText = "SELECT datetime(tijd / 1000, 'unixepoch', 'localtime'), niveau, bron, tekst FROM log ORDER BY id DESC LIMIT 300";
            using var reader = query.ExecuteReader(); var regels = new List<string>();
            while (reader.Read()) regels.Add($"{reader.GetString(0)} [{reader.GetString(1)}] {reader.GetString(2)}: {reader.GetString(3)}");
            regels.Reverse(); inhoud.Text = regels.Count == 0 ? "Er staan nog geen logregels." : string.Join(Environment.NewLine, regels);
        }
        catch (Exception e) when (e is SqliteException or IOException or UnauthorizedAccessException)
        { inhoud.Text = $"Het logboek is nog niet beschikbaar: {e.Message}"; }
    }
}

internal sealed class TrayContext : ApplicationContext
{
    private readonly NotifyIcon icoon;
    private readonly Logboek logboek = new();
    private readonly ToolStripMenuItem openen;
    private readonly Process? server;
    private TerminalVenster? terminal;
    private Uri? adres;
    private bool sluiten;
    private bool opstartWijzigt;
    private string? tijdelijkeBundel;
    private readonly string dataMap;

    public TrayContext(string dataMap)
    {
        this.dataMap = dataMap;
        Directory.CreateDirectory(dataMap);
        Program.InitialiseerGebruikersmodus(dataMap);
        var menu = new ContextMenuStrip();
        openen = new ToolStripMenuItem("Openen", null, (_, _) => OpenBrowser()) { Font = new Font(SystemFonts.MenuFont ?? Control.DefaultFont, FontStyle.Bold) };
        menu.Items.Add(openen);
        menu.Items.Add(new ToolStripMenuItem("Openen in browser", null, (_, _) => OpenBrowser()));
        menu.Items.Add(new ToolStripMenuItem("Terminal", null, (_, _) => OpenTerminal()));
        var automatisch = new ToolStripMenuItem("Automatisch starten bij aanmelden") { CheckOnClick = true, Checked = HeeftAutomatischStarten() };
        automatisch.CheckedChanged += (_, _) => ZetAutomatischStarten(automatisch);
        menu.Items.Add(automatisch);
        menu.Items.Add(new ToolStripMenuItem("Snelkoppelingen maken", null, (_, _) => MaakSnelkoppelingen()));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Sluiten", null, (_, _) => ExitThread()));

        icoon = new NotifyIcon
        {
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application,
            Text = "NZBstreamer start op…",
            ContextMenuStrip = menu,
            Visible = true
        };
        icoon.DoubleClick += (_, _) => OpenBrowser();

        var serverPad = Path.Combine(AppContext.BaseDirectory, "nzbstreamer-server.exe");
        if (!File.Exists(serverPad)) serverPad = PakBundelUit();
        if (!File.Exists(serverPad))
        {
            logboek.VoegToe($"Serverbestand ontbreekt: {Path.GetFileName(serverPad)}");
            icoon.BalloonTipTitle = "NZBstreamer kan niet starten";
            icoon.BalloonTipText = "Het serverbestand ontbreekt. Pak de volledige ZIP uit.";
            icoon.ShowBalloonTip(10000);
            return;
        }

        var info = new ProcessStartInfo
        {
            FileName = serverPad,
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        info.ArgumentList.Add("--urls");
        var poort = KiesPoort();
        File.WriteAllText(Path.Combine(dataMap, "desktop-port.txt"), poort.ToString(System.Globalization.CultureInfo.InvariantCulture));
        var browserAdres = $"http://127.0.0.1:{poort}";
        var bindAdres = File.Exists(Path.Combine(dataMap, "gebruikers-modus.txt"))
            && File.ReadAllText(Path.Combine(dataMap, "gebruikers-modus.txt")).Trim().Equals("meerdere", StringComparison.OrdinalIgnoreCase)
            ? $"http://0.0.0.0:{poort}" : browserAdres;
        info.ArgumentList.Add(bindAdres);
        info.ArgumentList.Add("--Data");
        info.ArgumentList.Add(dataMap);
        info.ArgumentList.Add("--Logging:LogLevel:Microsoft.AspNetCore");
        info.ArgumentList.Add("Warning");

        server = new Process { StartInfo = info, EnableRaisingEvents = true };
        server.OutputDataReceived += (_, e) => { if (e.Data is not null) logboek.VoegToe(e.Data); };
        server.ErrorDataReceived += (_, e) => { if (e.Data is not null) logboek.VoegToe("FOUT: " + e.Data); };
        server.Exited += (_, _) =>
        {
            logboek.VoegToe("De server is gestopt.");
            if (!sluiten) icoon.BalloonTipText = "De server is gestopt. Kies Terminal om de melding te bekijken.";
        };

        try
        {
            server.Start();
            server.BeginOutputReadLine();
            server.BeginErrorReadLine();
            logboek.VoegToe("Server gestart zonder consolevenster.");
            _ = WachtOpServerAsync(browserAdres);
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            logboek.VoegToe("Server starten is mislukt: " + e.Message);
            icoon.BalloonTipTitle = "NZBstreamer kan niet starten";
            icoon.BalloonTipText = "Kies Terminal om de melding te bekijken.";
            icoon.ShowBalloonTip(10000);
        }
    }

    private async Task WachtOpServerAsync(string url)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        for (var poging = 0; poging < 120 && !sluiten; poging++)
        {
            try
            {
                using var antwoord = await http.GetAsync(url + "/api/health");
                if (antwoord.IsSuccessStatusCode)
                {
                    adres = new Uri(url);
                    icoon.Text = "NZBstreamer";
                    logboek.VoegToe("Server is gereed: " + url);
                    OpenBrowser();
                    return;
                }
            }
            catch (HttpRequestException) { }
            catch (TaskCanceledException) { }
            await Task.Delay(500);
        }
        if (!sluiten)
        {
            logboek.VoegToe("De server antwoordt niet op de gezondheidstest.");
            icoon.BalloonTipTitle = "NZBstreamer start nog niet";
            icoon.BalloonTipText = "Kies Terminal om de servermeldingen te bekijken.";
            icoon.ShowBalloonTip(10000);
        }
    }

    private void OpenBrowser()
    {
        if (adres is null)
        {
            icoon.BalloonTipTitle = "NZBstreamer start nog";
            icoon.BalloonTipText = "Kies Terminal om de servermeldingen te bekijken.";
            icoon.ShowBalloonTip(5000);
            return;
        }
        try { Process.Start(new ProcessStartInfo(adres.ToString()) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception e) { logboek.VoegToe("Browser openen is mislukt: " + e.Message); OpenTerminal(); }
    }

    private void OpenTerminal()
    {
        if (terminal is null || terminal.IsDisposed) terminal = new TerminalVenster(logboek);
        terminal.Show();
        terminal.WindowState = FormWindowState.Normal;
        terminal.BringToFront();
        terminal.Activate();
    }

    private void ZetAutomatischStarten(ToolStripMenuItem item)
    {
        if (opstartWijzigt) return;
        try
        {
            using var sleutel = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", writable: true)
                ?? throw new InvalidOperationException("De Windows-opstartinstelling is niet bereikbaar.");
            if (item.Checked) sleutel.SetValue("NZBstreamer", WindowsOpstartCommando.Maak(Application.ExecutablePath, dataMap), RegistryValueKind.String);
            else sleutel.DeleteValue("NZBstreamer", throwOnMissingValue: false);
        }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException or InvalidOperationException)
        {
            opstartWijzigt = true;
            item.Checked = !item.Checked;
            opstartWijzigt = false;
            MessageBox.Show($"De opstartinstelling kon niet worden gewijzigd: {e.Message}", "NZBstreamer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private static bool HeeftAutomatischStarten()
    {
        try { using var sleutel = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"); return sleutel?.GetValue("NZBstreamer") is string; }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException) { return false; }
    }

    private void MaakSnelkoppelingen()
    {
        var exe = Application.ExecutablePath;
        var argumenten = WindowsOpstartCommando.Argumenten(dataMap);
        var bureaublad = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "NZBstreamer.lnk");
        var startmenuMap = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs", "NZBstreamer");
        try
        {
            Directory.CreateDirectory(startmenuMap);
            MaakSnelkoppeling(bureaublad, exe, argumenten);
            MaakSnelkoppeling(Path.Combine(startmenuMap, "NZBstreamer.lnk"), exe, argumenten);
            MessageBox.Show("Snelkoppelingen staan op het bureaublad en in Start → Programma's → NZBstreamer.", "NZBstreamer", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or COMException)
        { MessageBox.Show($"De snelkoppelingen konden niet worden gemaakt: {e.Message}", "NZBstreamer", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    private static void MaakSnelkoppeling(string pad, string exe, string argumenten)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell") ?? throw new InvalidOperationException("Windows Script Host is niet beschikbaar.");
        var shell = Activator.CreateInstance(shellType) ?? throw new InvalidOperationException("Windows Script Host kon niet worden gestart.");
        try
        {
            var link = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, [pad]) ?? throw new InvalidOperationException("Snelkoppeling kon niet worden gemaakt.");
            var type = link.GetType();
            type.InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, [exe]);
            type.InvokeMember("Arguments", BindingFlags.SetProperty, null, link, [argumenten]);
            type.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, link, [Path.GetDirectoryName(exe) ?? AppContext.BaseDirectory]);
            type.InvokeMember("Description", BindingFlags.SetProperty, null, link, ["NZBstreamer starten"]);
            type.InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
            if (Marshal.IsComObject(link)) Marshal.ReleaseComObject(link);
        }
        finally { if (Marshal.IsComObject(shell)) Marshal.ReleaseComObject(shell); }
    }

    protected override void ExitThreadCore()
    {
        sluiten = true;
        icoon.Visible = false;
        icoon.Dispose();
        terminal?.Dispose();
        if (server is not null && !server.HasExited)
        {
            try { server.Kill(entireProcessTree: true); server.WaitForExit(5000); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }
        server?.Dispose();
        if (tijdelijkeBundel is not null)
        {
            try { Directory.Delete(tijdelijkeBundel, recursive: true); }
            catch (IOException e) { logboek.VoegToe("Tijdelijke bundel kon niet worden verwijderd: " + e.Message); }
            catch (UnauthorizedAccessException e) { logboek.VoegToe("Tijdelijke bundel kon niet worden verwijderd: " + e.Message); }
        }
        base.ExitThreadCore();
    }

    private string PakBundelUit()
    {
        var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("NZBstreamer.bundle.zip");
        if (resource is null) return string.Empty;
        tijdelijkeBundel = Path.Combine(Path.GetTempPath(), $"NZBstreamer-{Environment.ProcessId}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tijdelijkeBundel);
        try
        {
            using (resource)
            using (var archief = new ZipArchive(resource, ZipArchiveMode.Read))
            {
                var basis = Path.GetFullPath(tijdelijkeBundel) + Path.DirectorySeparatorChar;
                foreach (var ingang in archief.Entries)
                {
                    var doel = Path.GetFullPath(Path.Combine(tijdelijkeBundel, ingang.FullName));
                    if (!doel.StartsWith(basis, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("De ingebedde serverbundel bevat een ongeldig pad.");
                }
                archief.ExtractToDirectory(tijdelijkeBundel, overwriteFiles: true);
            }
            var serverPad = Path.Combine(tijdelijkeBundel, "nzbstreamer.exe");
            if (!File.Exists(serverPad) || !File.Exists(Path.Combine(tijdelijkeBundel, "wwwroot", "index.html")))
                throw new InvalidDataException("De ingebedde serverbundel is onvolledig.");
            logboek.VoegToe("Serverbestanden veilig naar een tijdelijke map uitgepakt.");
            return serverPad;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            logboek.VoegToe("Uitpakken van de ingebedde server is mislukt: " + e.Message);
            return string.Empty;
        }
    }
    private static int KiesPoort()
    {
        try
        {
            using var vast = new TcpListener(IPAddress.Loopback, 5000);
            vast.Start();
            return 5000;
        }
        catch (SocketException)
        {
            using var vrij = new TcpListener(IPAddress.Loopback, 0);
            vrij.Start();
            return ((IPEndPoint)vrij.LocalEndpoint).Port;
        }
    }
}

internal sealed class Logboek
{
    private const int MaxRegels = 2000;
    private readonly object slot = new();
    private readonly Queue<string> regels = new();

    public void VoegToe(string tekst)
    {
        tekst = Regex.Replace(tekst, @"([?&](?:sleutel|token|api[_-]?key|key|password|wachtwoord)=)[^&#\s]+", "$1[verborgen]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        lock (slot)
        {
            regels.Enqueue($"{DateTime.Now:HH:mm:ss}  {tekst}");
            while (regels.Count > MaxRegels) regels.Dequeue();
        }
    }

    public string Lees()
    {
        lock (slot) return string.Join(Environment.NewLine, regels);
    }
}

internal sealed class TerminalVenster : Form
{
    private readonly Logboek logboek;
    private readonly TextBox tekst;
    private readonly System.Windows.Forms.Timer timer;

    public TerminalVenster(Logboek logboek)
    {
        this.logboek = logboek;
        Text = "NZBstreamer — Terminal";
        Width = 900;
        Height = 520;
        StartPosition = FormStartPosition.CenterScreen;
        tekst = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            WordWrap = false,
            ScrollBars = ScrollBars.Both,
            Font = new System.Drawing.Font("Consolas", 10),
            BackColor = System.Drawing.Color.FromArgb(24, 27, 32),
            ForeColor = System.Drawing.Color.Gainsboro
        };
        Controls.Add(tekst);
        timer = new System.Windows.Forms.Timer { Interval = 500 };
        timer.Tick += (_, _) => Ververs();
        timer.Start();
        FormClosing += (_, e) => { if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); } };
        FormClosed += (_, _) => timer.Dispose();
    }

    private void Ververs()
    {
        var nieuw = logboek.Lees();
        if (tekst.Text == nieuw) return;
        tekst.Text = nieuw;
        tekst.SelectionStart = tekst.TextLength;
        tekst.ScrollToCaret();
    }
}
