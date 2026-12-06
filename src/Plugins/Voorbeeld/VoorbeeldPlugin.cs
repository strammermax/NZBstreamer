using System.Text.Json;
using NZBstreamer.PluginSdk;

namespace NZBstreamer.Plugins.Voorbeeld;

/// <summary>Bereikbaar via de kern op <c>/api/plugin/voorbeeld/hallo</c>.</summary>
public static class VoorbeeldPlugin
{
    public static void Main(string[] args)
    {
        var app = Plugin.Bouwer(args).Build().MetHealth();
        app.MapGet("/hallo", async (Kern kern, CancellationToken ct) =>
        {
            var inst = await kern.InstellingenAsync(ct);
            var naam = inst.TryGetValue("naam", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : "wereld";
            var uitroep = inst.TryGetValue("uitroepen", out var u) && u.TryGetInt32(out var x) ? x : 1;
            return Results.Text($"Hallo {naam}{new string('!', Math.Clamp(uitroep, 0, 5))}");
        });
        app.Run();
    }
}
