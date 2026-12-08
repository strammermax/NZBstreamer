using NZBstreamer.PluginSdk;
using NZBstreamer.Streamer;
using NZBstreamer.Plugins.PlexStreamer;

var app = Plugin.Bouwer(args).Build().MetHealth();
var kern = app.Services.GetRequiredService<Kern>();
var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
var raw = await kern.InstellingenAsync();
var instellingen = new StreamerInstellingen(raw.ToDictionary(x => x.Key, x => x.Value.ValueKind == System.Text.Json.JsonValueKind.String ? x.Value.GetString() ?? "" : x.Value.ToString(), StringComparer.Ordinal));
var opslag = new StreamerOpslag(kern.DataMap);
var map = new PlexVirtueleMap(http, string.IsNullOrWhiteSpace(instellingen.Map) ? kern.DataMap : instellingen.Map);
var mountStatus = 0;
var speler = new PlexSpeler(http, opslag, map, () => Volatile.Read(ref mountStatus) == 1);
await StreamerApp.StartAsync(app, kern, speler);
var mountMap = instellingen.Lees("plexKoppelpunt");
app.Lifetime.ApplicationStarted.Register(() => _ = Task.Run(async () =>
{
    var ct = app.Lifetime.ApplicationStopping;
    try
    {
        await map.VernieuwAsync(opslag.Lijst(), instellingen.Map, instellingen.ServerAdres, ct);
        if (!string.IsNullOrWhiteSpace(mountMap))
        {
            if (!Path.IsPathFullyQualified(mountMap)) throw new InvalidOperationException("Het Plex-koppelpunt moet een volledig pad zijn.");
            var gemount = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _ = Task.Run(async () =>
            {
                try { await PlexMount.DraaiAsync(map, mountMap, gemount, ct); }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
                catch (Exception e) { gemount.TrySetException(e); app.Logger.LogError(e, "Plex virtuele map kon niet starten"); }
                finally { Volatile.Write(ref mountStatus, 0); }
            }, ct);
            try { await gemount.Task.WaitAsync(TimeSpan.FromSeconds(45), ct); Volatile.Write(ref mountStatus, 1); }
            catch (Exception e) when (e is TimeoutException or InvalidOperationException or IOException or DllNotFoundException)
            { app.Logger.LogError(e, "Plex virtuele map kwam niet beschikbaar; de Plex-bibliotheek is nog niet ververst"); }
        }
        await speler.VernieuwAsync(instellingen, ct);
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(30));
        while (await timer.WaitForNextTickAsync(ct))
        {
            try
            {
                var fresh = await kern.InstellingenAsync(ct);
                var current = new StreamerInstellingen(fresh.ToDictionary(x => x.Key, x => x.Value.ValueKind == System.Text.Json.JsonValueKind.String ? x.Value.GetString() ?? "" : x.Value.ToString(), StringComparer.Ordinal));
                await speler.VernieuwAsync(current, ct);
            }
            catch (Exception e) when ((e is HttpRequestException or InvalidOperationException or IOException or TaskCanceledException) && !ct.IsCancellationRequested)
            { app.Logger.LogError(e, "Vernieuwen van Plex-catalogus mislukt"); }
        }
    }
    catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
    catch (Exception e) { app.Logger.LogError(e, "Plex virtuele map kon niet starten"); }
}));
app.Run();
