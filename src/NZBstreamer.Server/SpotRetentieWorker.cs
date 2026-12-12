using NZBstreamer.Core.Instellingen;
using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Server;

/// <summary>Houdt de lokale spots en de gekoppelde zoekindex binnen de ingestelde providerretentie.</summary>
public sealed class SpotRetentieWorker(SpotIndex index, InstellingenOpslag instellingen, ILogger<SpotRetentieWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var jaren = instellingen.LeesInstellingen().Verbindingen.RetentieJaren;
                if (jaren is > 0) await index.VerwijderOuderDanAsync(DateTimeOffset.UtcNow.AddYears(-jaren.Value), stoppingToken).ConfigureAwait(false);
                await Task.Delay(TimeSpan.FromHours(6), stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception e) when (e is IOException or InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
            {
                logger.LogWarning("Retentie-opruiming wordt later opnieuw geprobeerd ({Fout})", e.GetType().Name);
                await Task.Delay(TimeSpan.FromMinutes(10), stoppingToken).ConfigureAwait(false);
            }
        }
    }
}
