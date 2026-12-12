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
    string? Omschrijving = null,
    IReadOnlyList<PluginInstelling>? Instellingen = null,
    IReadOnlyList<PluginActie>? Acties = null,
    IReadOnlyList<PluginGebruikersRoute>? GebruikersRoutes = null,
    IReadOnlyList<PluginInstelling>? GebruikersInstellingen = null);

public sealed record PluginActie(string Id, string Label, string Icoon, string Bij, IReadOnlyList<int>? Categorieen = null, string Rol = "beheerder");
/// <summary>Route uit plugin.json die ook voor aangemelde gewone gebruikers toegankelijk is.</summary>
public sealed record PluginGebruikersRoute(string Methode, string Pad);
public sealed record PluginGebeurtenis(string Soort, int Aantal, long? GebruikerId = null);

/// <summary>
/// Eén instelling uit het schema in plugin.json (3.1). De client bouwt er het formulier mee; de kern bewaart de waarden.
/// Soort: <c>tekst</c>, <c>getal</c>, <c>aan</c> (ja/nee), <c>keuze</c> (uit <see cref="Keuzes"/>) of <c>geheim</c>
/// (API-sleutels: nooit terug naar de client, alleen naar de plugin zelf).
/// </summary>
public sealed record PluginInstelling(
    string Sleutel,
    string Soort,
    string Label,
    JsonElement? Standaard = null,
    IReadOnlyList<string>? Keuzes = null,
    string? Uitleg = null,
    double? Min = null,
    double? Max = null);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, ReadCommentHandling = JsonCommentHandling.Skip)]
[JsonSerializable(typeof(PluginManifest))]
[JsonSerializable(typeof(PluginGebeurtenis))]
[JsonSerializable(typeof(PluginGebruikersRoute))]
[JsonSerializable(typeof(List<PluginManifest>))]
[JsonSerializable(typeof(Dictionary<string, JsonElement>))]
[JsonSerializable(typeof(PluginExport))]
public sealed partial class PluginJson : JsonSerializerContext;

/// <summary>Leest plugins/&lt;id&gt;/plugin.json; ongeldige plugins worden overgeslagen met een melding.</summary>
public static class PluginCatalogus
{
    internal static readonly string[] Soorten = ["tekst", "getal", "aan", "keuze", "geheim"];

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
                if (Fout(m, Path.GetFileName(dir)) is { } f) fouten.Add($"{m?.Id ?? Path.GetFileName(dir)}: {f}");
                else plugins.Add(m!);
            }
            catch (JsonException e)
            {
                fouten.Add($"{Path.GetFileName(dir)}: {e.Message}");
            }
        }
        return (plugins, fouten);
    }

    /// <summary>Wat er mis is met een manifest (null = goed). <paramref name="mapNaam"/> null = niet tegen de map controleren.</summary>
    public static string? Fout(PluginManifest? m, string? mapNaam)
    {
        if (m is null || string.IsNullOrWhiteSpace(m.Id) || (mapNaam is not null && m.Id != mapNaam)) return "id ontbreekt of wijkt af van de mapnaam";
        if (!PluginPakket.GeldigId(m.Id)) return "id mag alleen kleine letters, cijfers en - bevatten";
        if (string.IsNullOrWhiteSpace(m.Naam) || string.IsNullOrWhiteSpace(m.Versie)) return "naam of versie ontbreekt";
        if (string.IsNullOrWhiteSpace(m.Programma) || m.Programma.Contains("..") || Path.IsPathRooted(m.Programma)) return "programma moet binnen de pluginmap staan";
        return SchemaFout(m);
    }

    private static string? SchemaFout(PluginManifest m)
    {
        var gezien = new HashSet<string>(StringComparer.Ordinal);
        foreach (var i in m.Instellingen ?? [])
        {
            if (string.IsNullOrWhiteSpace(i.Sleutel) || !gezien.Add(i.Sleutel)) return $"instelling '{i.Sleutel}' ontbreekt of komt dubbel voor";
            if (!Soorten.Contains(i.Soort)) return $"instelling '{i.Sleutel}' heeft onbekende soort '{i.Soort}'";
            if (i.Soort == "keuze" && i.Keuzes is not { Count: > 0 }) return $"instelling '{i.Sleutel}' (keuze) heeft geen keuzes";
            if (i.Soort == "geheim" && i.Standaard is not null) return $"instelling '{i.Sleutel}' (geheim) mag geen standaard hebben";
        }
        gezien.Clear();
        foreach (var i in m.GebruikersInstellingen ?? [])
        {
            if (string.IsNullOrWhiteSpace(i.Sleutel) || !gezien.Add(i.Sleutel)) return $"gebruikersinstelling '{i.Sleutel}' ontbreekt of komt dubbel voor";
            if (i.Soort == "geheim") return $"gebruikersinstelling '{i.Sleutel}' mag geen geheim zijn";
            if (!Soorten.Contains(i.Soort)) return $"gebruikersinstelling '{i.Sleutel}' heeft onbekende soort '{i.Soort}'";
            if (i.Soort == "keuze" && i.Keuzes is not { Count: > 0 }) return $"gebruikersinstelling '{i.Sleutel}' (keuze) heeft geen keuzes";
        }
        gezien.Clear();
        foreach (var a in m.Acties ?? [])
        {
            if (string.IsNullOrWhiteSpace(a.Id) || !gezien.Add(a.Id)) return $"actie '{a.Id}' ontbreekt of komt dubbel voor";
            if (a.Bij is not ("spot" or "nzb")) return $"actie '{a.Id}' heeft onbekende bij '{a.Bij}'";
            if (a.Rol is not ("gebruiker" or "beheerder")) return $"actie '{a.Id}' heeft onbekende rol '{a.Rol}'";
            if (string.IsNullOrWhiteSpace(a.Label) || string.IsNullOrWhiteSpace(a.Icoon)) return $"actie '{a.Id}' mist label of icoon";
        }
        foreach (var r in m.GebruikersRoutes ?? [])
        {
            if (r.Methode is not ("GET" or "POST" or "PUT" or "PATCH" or "DELETE") ||
                string.IsNullOrEmpty(r.Pad) || r.Pad[0] != '/' || r.Pad.Contains('?') || r.Pad.Contains('#') ||
                r.Pad.Contains('\\') || r.Pad.Split('/').Any(s => s is "." or ".." || s.StartsWith('*')))
                return $"gebruikersroute '{r.Methode} {r.Pad}' is ongeldig";
        }
        return null;
    }
}
