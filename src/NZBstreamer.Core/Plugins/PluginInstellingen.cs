using System.Text.Json;

namespace NZBstreamer.Core.Plugins;

/// <summary>Wat de client van de instellingen van een plugin ziet: waarden zonder geheimen, en per geheim of het is ingevuld.</summary>
public sealed record PluginWaarden(Dictionary<string, JsonElement> Waarden, Dictionary<string, bool> Geheimen);

/// <summary>
/// Bewaart de instellingen van plugins (3.1) volgens het schema in plugin.json: <c>data/plugin-instellingen/&lt;id&gt;.json</c>
/// en geheimen apart in <c>&lt;id&gt;.geheim.json</c> (op Linux rechten 600). Geheimen gaan alleen naar de plugin zelf.
/// </summary>
public sealed class PluginInstellingen(string dataMap)
{
    private readonly Lock schrijven = new();
    private string Map => Path.Combine(dataMap, "plugin-instellingen");

    /// <summary>Voor de client: standaard + opgeslagen waarden, geheimen alleen als "ingevuld ja/nee".</summary>
    public PluginWaarden VoorClient(PluginManifest m)
    {
        var opgeslagen = Lees(m.Id, geheim: false);
        var geheimen = Lees(m.Id, geheim: true);
        var waarden = new Dictionary<string, JsonElement>();
        var ingevuld = new Dictionary<string, bool>();
        foreach (var i in m.Instellingen ?? [])
        {
            if (i.Soort == "geheim") { ingevuld[i.Sleutel] = geheimen.ContainsKey(i.Sleutel); continue; }
            if (opgeslagen.TryGetValue(i.Sleutel, out var w)) waarden[i.Sleutel] = w;
            else if (i.Standaard is { } s) waarden[i.Sleutel] = s;
        }
        return new PluginWaarden(waarden, ingevuld);
    }

    /// <summary>Voor de plugin zelf: alles, ook geheimen.</summary>
    public Dictionary<string, JsonElement> VoorPlugin(PluginManifest m)
    {
        var uit = VoorClient(m).Waarden;
        foreach (var (k, v) in Lees(m.Id, geheim: true)) uit[k] = v;
        return uit;
    }

    /// <summary>
    /// Controleert en bewaart. Ontbrekende sleutels blijven zoals ze waren; een geheim met "" wordt gewist;
    /// <c>null</c> zet een gewone instelling terug op de standaard. Geeft fouten per sleutel (leeg = bewaard).
    /// </summary>
    public Dictionary<string, string> Bewaar(PluginManifest m, Dictionary<string, JsonElement> invoer)
    {
        var schema = (m.Instellingen ?? []).ToDictionary(i => i.Sleutel);
        var fouten = new Dictionary<string, string>();
        foreach (var (k, v) in invoer)
        {
            if (!schema.TryGetValue(k, out var i)) { fouten[k] = "Onbekende instelling."; continue; }
            if (v.ValueKind == JsonValueKind.Null) continue;
            if (Fout(i, v) is { } f) fouten[k] = f;
        }
        if (fouten.Count > 0) return fouten;

        lock (schrijven)
        {
            var gewoon = Lees(m.Id, geheim: false);
            var geheim = Lees(m.Id, geheim: true);
            foreach (var (k, v) in invoer)
            {
                var i = schema[k];
                if (i.Soort == "geheim")
                {
                    if (v.ValueKind == JsonValueKind.Null || v.GetString() is "") geheim.Remove(k);
                    else geheim[k] = v;
                }
                else if (v.ValueKind == JsonValueKind.Null) gewoon.Remove(k);
                else gewoon[k] = v;
            }
            Schrijf(m.Id, false, gewoon);
            Schrijf(m.Id, true, geheim);
        }
        return fouten;
    }

    /// <summary>Haalt alle waarden van een plugin weg (bij verwijderen met "instellingen niet bewaren").</summary>
    public void Wis(string id)
    {
        lock (schrijven)
            foreach (var g in new[] { false, true })
                if (File.Exists(Pad(id, g))) File.Delete(Pad(id, g));
    }

    internal static string? Fout(PluginInstelling i, JsonElement v) => i.Soort switch
    {
        "tekst" or "geheim" when v.ValueKind != JsonValueKind.String => "Verwacht tekst.",
        "tekst" or "geheim" when v.GetString()!.Length > 2000 => "Te lang (max. 2000 tekens).",
        "getal" when v.ValueKind != JsonValueKind.Number => "Verwacht een getal.",
        "getal" when i.Min is { } min && v.GetDouble() < min => $"Minimaal {min}.",
        "getal" when i.Max is { } max && v.GetDouble() > max => $"Maximaal {max}.",
        "aan" when v.ValueKind is not (JsonValueKind.True or JsonValueKind.False) => "Verwacht aan of uit.",
        "keuze" when v.ValueKind != JsonValueKind.String || !(i.Keuzes ?? []).Contains(v.GetString()!) => $"Kies uit: {string.Join(", ", i.Keuzes ?? [])}.",
        _ => null,
    };

    private string Pad(string id, bool geheim) => Path.Combine(Map, id + (geheim ? ".geheim.json" : ".json"));

    private Dictionary<string, JsonElement> Lees(string id, bool geheim)
    {
        var pad = Pad(id, geheim);
        if (!File.Exists(pad)) return [];
        try { return JsonSerializer.Deserialize(File.ReadAllText(pad), PluginJson.Default.DictionaryStringJsonElement) ?? []; }
        catch (JsonException) { return []; }
    }

    private void Schrijf(string id, bool geheim, Dictionary<string, JsonElement> waarden)
    {
        Directory.CreateDirectory(Map);
        var pad = Pad(id, geheim);
        var tijdelijk = pad + ".nieuw";
        File.WriteAllText(tijdelijk, JsonSerializer.Serialize(waarden, PluginJson.Default.DictionaryStringJsonElement));
        if (geheim && !OperatingSystem.IsWindows()) File.SetUnixFileMode(tijdelijk, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        File.Move(tijdelijk, pad, overwrite: true);
    }
}
