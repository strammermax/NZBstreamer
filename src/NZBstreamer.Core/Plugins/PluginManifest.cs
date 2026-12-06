using System.Text.Json;
using System.Text.Json.Serialization;

namespace NZBstreamer.Core.Plugins;

/// <summary>
/// plugin.json van een plugin. Plugins zijn losse programma's (ook AOT) die de kern start; ze praten via een lokale
/// HTTP-API. Zo blijft de kern AOT en haalt een crashende plugin de server niet onderuit.
/// </summary>
public sealed record PluginManifest(
    string Id,
    string Naam,
    string Versie,
    string Programma,
    IReadOnlyList<string>? Gebeurtenissen = null,
    string? Omschrijving = null);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, ReadCommentHandling = JsonCommentHandling.Skip)]
[JsonSerializable(typeof(PluginManifest))]
[JsonSerializable(typeof(List<PluginManifest>))]
public sealed partial class PluginJson : JsonSerializerContext;

/// <summary>Leest plugins/&lt;id&gt;/plugin.json; ongeldige plugins worden overgeslagen met een melding.</summary>
public static class PluginCatalogus
{
    public static (List<PluginManifest> Plugins, List<string> Fouten) Lees(string map)
    {
        var plugins = new List<PluginManifest>();
        var fouten = new List<string>();
        if (!Directory.Exists(map)) return (plugins, fouten);
        foreach (var dir in Directory.EnumerateDirectories(map).Order(StringComparer.Ordinal))
        {
            var pad = Path.Combine(dir, "plugin.json");
            if (!File.Exists(pad)) continue;
            try
            {
                var m = JsonSerializer.Deserialize(File.ReadAllText(pad), PluginJson.Default.PluginManifest);
                if (m is null || string.IsNullOrWhiteSpace(m.Id) || m.Id != Path.GetFileName(dir))
                    fouten.Add($"{Path.GetFileName(dir)}: id ontbreekt of wijkt af van de mapnaam");
                else if (m.Programma.Contains("..") || Path.IsPathRooted(m.Programma))
                    fouten.Add($"{m.Id}: programma moet binnen de pluginmap staan");
                else
                    plugins.Add(m);
            }
            catch (JsonException e)
            {
                fouten.Add($"{Path.GetFileName(dir)}: {e.Message}");
            }
        }
        return (plugins, fouten);
    }
}
