using NZBstreamer.PluginSdk;

namespace MijnPlugin;

/// <summary>Bereikbaar via de kern op /api/plugin/mijnplugin/…</summary>
public static class MijnPluginProgramma
{
    public static void Main(string[] args)
    {
        var app = Plugin.Bouwer(args).Build().MetHealth();
        app.MapGet("/", async (Kern kern, CancellationToken ct) =>
        {
            var instellingen = await kern.InstellingenAsync(ct);
            return Results.Text($"MijnPlugin draait ({instellingen.Count} instellingen).");
        });
        app.Run();
    }
}
