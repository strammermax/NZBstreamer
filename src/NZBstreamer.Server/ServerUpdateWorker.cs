using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NZBstreamer.Core.Instellingen;

namespace NZBstreamer.Server;

public sealed class ServerUpdateWorker(InstellingenOpslag instellingen, ServerUpdateBeheer updates, ActieveStreams streams,
    IHostApplicationLifetime lifetime, string dataMap, ILogger<ServerUpdateWorker> logger) : BackgroundService
{
    private static readonly TimeSpan ControlePeriode = TimeSpan.FromHours(6);
    private static readonly TimeSpan WachtOpStream = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan Aankondiging = TimeSpan.FromSeconds(20);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken).ConfigureAwait(false);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var status = await updates.ControleerAsync(stoppingToken).ConfigureAwait(false);
                if (status.Fase == "beschikbaar" && instellingen.LeesInstellingen().ServerUpdatesOfStandaard.Automatisch)
                    await WerkBijAsync(status, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception e) { logger.LogError(e, "Automatische serverupdate is mislukt: {Foutsoort}", e.GetType().Name); }
            await Task.Delay(ControlePeriode, stoppingToken).ConfigureAwait(false);
        }
    }

    private async Task WerkBijAsync(ServerUpdateStatus status, CancellationToken ct)
    {
        string bestand;
        try { bestand = await updates.DownloadAsync(ct).ConfigureAwait(false); }
        catch (Exception e) when ((e is HttpRequestException or IOException or InvalidDataException or InvalidOperationException or TaskCanceledException) && !ct.IsCancellationRequested)
        {
            updates.ZetFase("fout", e.Message);
            logger.LogError(e, "De GitHub-release kon niet veilig worden gedownload of geverifieerd.");
            return;
        }

        while (!ct.IsCancellationRequested)
        {
            if (!instellingen.LeesInstellingen().ServerUpdatesOfStandaard.Automatisch) return;
            if (streams.ProbeerUpdateHerstart()) break;
            await Task.Delay(WachtOpStream, ct).ConfigureAwait(false);
        }
        if (ct.IsCancellationRequested) return;

        updates.ZetFase("herstart-binnenkort", $"Versie {status.NieuwsteVersie ?? status.HuidigeVersie} wordt geïnstalleerd zodra de waarschuwing is getoond.");
        await Task.Delay(Aankondiging, ct).ConfigureAwait(false);
        if (!instellingen.LeesInstellingen().ServerUpdatesOfStandaard.Automatisch)
        {
            streams.AnnuleerUpdateHerstart();
            updates.ZetFase("gedownload", "De update is geverifieerd en staat klaar; automatisch installeren is uitgeschakeld.");
            return;
        }
        try
        {
            if (OperatingSystem.IsLinux()) await StartLinuxUpdaterAsync(status.Tag!, bestand, ct).ConfigureAwait(false);
            else if (OperatingSystem.IsWindows()) await StartWindowsUpdaterAsync(status.Tag!, bestand, ct).ConfigureAwait(false);
            else throw new PlatformNotSupportedException("Dit platform heeft geen automatische updater.");
            lifetime.StopApplication();
        }
        catch (Exception e) when (e is InvalidOperationException or IOException or System.ComponentModel.Win32Exception or TaskCanceledException)
        {
            streams.AnnuleerUpdateHerstart();
            updates.ZetFase("fout", "De update is geverifieerd, maar de installatiehelper kon niet worden gestart. Controleer de installatie van de server.");
            logger.LogError(e, "De serverupdate-helper kon niet worden gestart: {Foutsoort}", e.GetType().Name);
        }
    }

    private static async Task StartLinuxUpdaterAsync(string tag, string bestand, CancellationToken ct)
    {
        var start = new ProcessStartInfo("sudo") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add("-n");
        start.ArgumentList.Add("/usr/local/sbin/nzbstreamer-update");
        start.ArgumentList.Add(tag);
        start.ArgumentList.Add(Path.GetFullPath(bestand));
        using var proces = Process.Start(start) ?? throw new InvalidOperationException("sudo kon de Linux-updater niet starten.");
        var stdout = proces.StandardOutput.ReadToEndAsync(ct);
        var stderr = proces.StandardError.ReadToEndAsync(ct);
        await proces.WaitForExitAsync(ct).ConfigureAwait(false);
        var fout = await stderr.ConfigureAwait(false);
        _ = await stdout.ConfigureAwait(false);
        if (proces.ExitCode != 0) throw new InvalidOperationException(string.IsNullOrWhiteSpace(fout) ? "De Linux-updater heeft de taak niet aangenomen." : fout.Trim());
    }

    private async Task StartWindowsUpdaterAsync(string tag, string bestand, CancellationToken ct)
    {
        var map = Path.Combine(dataMap, "updates");
        Directory.CreateDirectory(map);
        var verzoek = Path.Combine(map, "pending-update.json");
        var tijdelijk = verzoek + ".nieuw";
        var inhoud = JsonSerializer.SerializeToUtf8Bytes(new UpdateVerzoek(tag, Path.GetFullPath(bestand)), ServerJson.Default.UpdateVerzoek);
        await File.WriteAllBytesAsync(tijdelijk, inhoud, ct).ConfigureAwait(false);
        File.Move(tijdelijk, verzoek, overwrite: true);

        var start = new ProcessStartInfo("schtasks.exe") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add("/Run");
        start.ArgumentList.Add("/TN");
        start.ArgumentList.Add("\\NZBstreamerUpdater");
        using var proces = Process.Start(start) ?? throw new InvalidOperationException("Taakplanner kon de Windows-updater niet starten.");
        var stdout = proces.StandardOutput.ReadToEndAsync(ct);
        var stderr = proces.StandardError.ReadToEndAsync(ct);
        await proces.WaitForExitAsync(ct).ConfigureAwait(false);
        var fout = await stderr.ConfigureAwait(false);
        _ = await stdout.ConfigureAwait(false);
        if (proces.ExitCode != 0) throw new InvalidOperationException(string.IsNullOrWhiteSpace(fout) ? "De Windows-updater is niet gestart." : fout.Trim());
    }
}
