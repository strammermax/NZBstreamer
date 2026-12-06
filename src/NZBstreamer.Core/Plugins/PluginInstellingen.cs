using System.Text.Json;

namespace NZBstreamer.Core.Plugins;

/// <summary>Wat de client van de instellingen van een plugin ziet: waarden zonder geheimen, en per geheim of het is ingevuld.</summary>
public sealed record PluginWaarden(Dictionary<string, JsonElement> Waarden, Dictionary<string, bool> Geheimen);

/// <summary>Inhoud van een versleutelde export: per plugin-id de waarden en de geheimen.</summary>
public sealed record PluginExport(Dictionary<string, Dictionary<string, JsonElement>> Waarden, Dictionary<string, Dictionary<string, JsonElement>> Geheimen);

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

    private static ReadOnlySpan<byte> Kop => "NZBSPI1"u8;
    private const int Rondes = 600_000;

    /// <summary>
    /// Alle plugininstellingen, geheimen inbegrepen, versleuteld met een wachtwoord (5.12): AES-GCM met een sleutel uit
    /// PBKDF2-SHA256 (600 000 rondes). Opbouw: "NZBSPI1" + zout(16) + nonce(12) + tag(16) + versleutelde JSON.
    /// </summary>
    public byte[] Exporteer(string wachtwoord)
    {
        var inhoud = new PluginExport([], []);
        lock (schrijven)
            if (Directory.Exists(Map))
                foreach (var pad in Directory.EnumerateFiles(Map, "*.json"))
                {
                    var naam = Path.GetFileName(pad);
                    var geheim = naam.EndsWith(".geheim.json", StringComparison.Ordinal);
                    var id = naam[..^(geheim ? ".geheim.json".Length : ".json".Length)];
                    if (PluginPakket.GeldigId(id)) (geheim ? inhoud.Geheimen : inhoud.Waarden)[id] = Lees(id, geheim);
                }
        var platte = JsonSerializer.SerializeToUtf8Bytes(inhoud, PluginJson.Default.PluginExport);
        var zout = System.Security.Cryptography.RandomNumberGenerator.GetBytes(16);
        var nonce = System.Security.Cryptography.RandomNumberGenerator.GetBytes(12);
        var uit = new byte[Kop.Length + 16 + 12 + 16 + platte.Length];
        Kop.CopyTo(uit);
        zout.CopyTo(uit, Kop.Length);
        nonce.CopyTo(uit, Kop.Length + 16);
        using var aes = new System.Security.Cryptography.AesGcm(Sleutel(wachtwoord, zout), 16);
        aes.Encrypt(nonce, platte, uit.AsSpan(Kop.Length + 44), uit.AsSpan(Kop.Length + 28, 16));
        System.Security.Cryptography.CryptographicOperations.ZeroMemory(platte);
        return uit;
    }

    /// <summary>Zet een export terug (overschrijft per plugin). Geeft de ids terug. Gooit <see cref="PluginPakketFout"/> bij een fout wachtwoord of bestand.</summary>
    public List<string> Importeer(byte[] bestand, string wachtwoord)
    {
        if (bestand.Length < Kop.Length + 44 || !bestand.AsSpan(0, Kop.Length).SequenceEqual(Kop)) throw new PluginPakketFout("Dit is geen export van NZBstreamer-plugins.");
        var zout = bestand.AsSpan(Kop.Length, 16);
        var platte = new byte[bestand.Length - Kop.Length - 44];
        try
        {
            using var aes = new System.Security.Cryptography.AesGcm(Sleutel(wachtwoord, zout.ToArray()), 16);
            aes.Decrypt(bestand.AsSpan(Kop.Length + 16, 12), bestand.AsSpan(Kop.Length + 44), bestand.AsSpan(Kop.Length + 28, 16), platte);
        }
        catch (System.Security.Cryptography.CryptographicException) { throw new PluginPakketFout("Verkeerd wachtwoord, of het bestand is beschadigd."); }
        PluginExport inhoud;
        try { inhoud = JsonSerializer.Deserialize(platte, PluginJson.Default.PluginExport) ?? throw new JsonException(); }
        catch (JsonException) { throw new PluginPakketFout("De export is onleesbaar."); }
        finally { System.Security.Cryptography.CryptographicOperations.ZeroMemory(platte); }
        var ids = new SortedSet<string>(StringComparer.Ordinal);
        lock (schrijven)
            foreach (var (geheim, lijst) in new[] { (false, inhoud.Waarden), (true, inhoud.Geheimen) })
                foreach (var (id, w) in lijst ?? [])
                    if (PluginPakket.GeldigId(id)) { Schrijf(id, geheim, w); ids.Add(id); }
        return [.. ids];
    }

    private static byte[] Sleutel(string wachtwoord, byte[] zout) =>
        System.Security.Cryptography.Rfc2898DeriveBytes.Pbkdf2(wachtwoord, zout, Rondes, System.Security.Cryptography.HashAlgorithmName.SHA256, 32);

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
