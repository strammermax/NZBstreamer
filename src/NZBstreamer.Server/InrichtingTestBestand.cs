using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using NZBstreamer.Core.Instellingen;
using NZBstreamer.Core.Plugins;

namespace NZBstreamer.Server;

internal sealed record TestInrichting(string Gebruikersmodus = "een", TestBeheerder? Beheerder = null,
    TestNieuwsserver? Nieuwsserver = null, TestMetadata? Metadata = null, string? DownloadMap = null,
    TestSabnzbd? Sabnzbd = null, int DagenSpots = 30, TestPlugin[]? Plugins = null);
internal sealed record TestBeheerder(string Naam, string Wachtwoord);
internal sealed record TestNieuwsserver(string Host = "", int Poort = 563, bool Tls = true, string? Gebruiker = null, string? Wachtwoord = null, int MaxVerbindingen = 8);
internal sealed record TestMetadata(string? TmdbSleutel = null, string? MdbListSleutel = null);
internal sealed record TestSabnzbd(string Url = "", string? ApiSleutel = null);
internal sealed record TestPlugin(string Zip, Dictionary<string, JsonElement>? Instellingen = null);
internal sealed record TestInrichtingVoorbeeld(string Gebruikersmodus, bool Nieuwsserver, bool Metadata, bool DownloadMap, bool Sabnzbd, int PluginZipAantal, List<string> PluginZipNamen);

internal static class InrichtingTestBestand
{
    public static (TestInrichtingVoorbeeld? Voorbeeld, string? Fout) VoorbeeldJson(byte[] json)
    {
        if (json.Length > 1024 * 1024) return (null, "bestand: maximaal 1 MB");
        try
        {
            var input = JsonSerializer.Deserialize(json, InrichtingJson.Default.TestInrichting);
            if (input is null) return (null, "bestand: leeg of ongeldig");
            var meerdere = input.Gebruikersmodus.Equals("meerdere", StringComparison.OrdinalIgnoreCase);
            if (!meerdere && !input.Gebruikersmodus.Equals("een", StringComparison.OrdinalIgnoreCase)) return (null, "gebruikersmodus: kies een of meerdere");
            if (meerdere && (input.Beheerder is null || !GebruikersOpslag.NaamGeldig(input.Beheerder.Naam) || !GebruikersOpslag.WachtwoordGeldig(input.Beheerder.Wachtwoord))) return (null, "beheerder: naam of wachtwoord ongeldig");
            var news = input.Nieuwsserver ?? new();
            if (news.Poort is < 1 or > 65535 || news.MaxVerbindingen is < 2 or > 100) return (null, "nieuwsserver: poort of maximaal aantal verbindingen ongeldig");
            if (input.DagenSpots is < 1 or > 3650) return (null, "dagenSpots: kies 1 tot en met 3650");
            if (!string.IsNullOrWhiteSpace(news.Host) && (string.IsNullOrWhiteSpace(news.Gebruiker) != string.IsNullOrWhiteSpace(news.Wachtwoord))) return (null, "nieuwsserver: gebruikersnaam en wachtwoord moeten samen zijn ingevuld");
            var sab = input.Sabnzbd ?? new();
            if (!string.IsNullOrWhiteSpace(sab.Url) && (!Uri.TryCreate(sab.Url, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(u.UserInfo) || !string.IsNullOrEmpty(u.Query))) return (null, "sabnzbd.url: gebruik een http(s)-adres zonder sleutel in de URL");
            var zipNamen = (input.Plugins ?? []).Select(p => NaamPluginZip(p.Zip)).ToList();
            if (zipNamen.Any(string.IsNullOrWhiteSpace)) return (null, "plugins.zip: pad ontbreekt");
            return (new TestInrichtingVoorbeeld(input.Gebruikersmodus, !string.IsNullOrWhiteSpace(news.Host), input.Metadata is not null, !string.IsNullOrWhiteSpace(input.DownloadMap), !string.IsNullOrWhiteSpace(sab.Url), zipNamen.Count, zipNamen), null);
        }
        catch (JsonException) { return (null, "bestand: JSON ongeldig"); }
    }

    public static async Task<(bool Gelukt, string? Fout)> ImporteerJsonAsync(string dataMap, byte[] json, IReadOnlyDictionary<string, byte[]>? pluginZips = null)
    {
        var (voorbeeld, fout) = VoorbeeldJson(json);
        if (voorbeeld is null) return (false, fout);
        try
        {
            var root = JsonNode.Parse(json)!.AsObject();
            var plugins = root["plugins"] as JsonArray ?? [];
            var tijdelijk = Path.Combine(Path.GetTempPath(), "nzbstreamer-test-import-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tijdelijk);
            try
            {
                foreach (var plugin in plugins)
                {
                    if (plugin is not JsonObject objectPlugin || objectPlugin["zip"]?.GetValue<string>() is not { } origineel) return (false, "plugins.zip: pad ontbreekt");
                    var naam = NaamPluginZip(origineel);
                    if (string.IsNullOrWhiteSpace(naam) || pluginZips is null || !pluginZips.TryGetValue(naam, out var inhoud)) return (false, $"plugins.zip: upload ontbreekt voor {naam}");
                    await File.WriteAllBytesAsync(Path.Combine(tijdelijk, naam), inhoud);
                    objectPlugin["zip"] = naam;
                }
                var validatieMap = Path.Combine(tijdelijk, "validatie");
                var testInstellingen = new PluginInstellingen(validatieMap);
                foreach (var plugin in JsonSerializer.Deserialize(root.ToJsonString(), InrichtingJson.Default.TestInrichting)?.Plugins ?? [])
                {
                    var zipPad = Path.Combine(tijdelijk, NaamPluginZip(plugin.Zip));
                    await using var zip = File.OpenRead(zipPad);
                    var (uitpakMap, manifest) = await PluginPakket.UitpakkenAsync(zip, validatieMap);
                    try
                    {
                        if (plugin.Instellingen is { Count: > 0 } waarden && testInstellingen.Bewaar(manifest, waarden).Count > 0)
                            return (false, "plugins.instellingen: een of meer waarden zijn ongeldig");
                    }
                    finally { try { Directory.Delete(uitpakMap, true); } catch (IOException) { } }
                }
                root["plugins"] = plugins;
                if (root["downloadMap"]?.GetValue<string>() is { Length: > 0 } map && !Path.IsPathRooted(map))
                    root["downloadMap"] = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, map));
                var jsonPad = Path.Combine(tijdelijk, "test.json");
                await File.WriteAllTextAsync(jsonPad, root.ToJsonString());
                return await ImporteerAsync(dataMap, jsonPad);
            }
            finally { try { Directory.Delete(tijdelijk, true); } catch (IOException) { } }
        }
        catch (JsonException) { return (false, "bestand: JSON ongeldig"); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or PluginPakketFout) { return (false, "invoer: bestand, map of plugin kon niet worden verwerkt"); }
    }

    private static string NaamPluginZip(string? pad) => string.IsNullOrWhiteSpace(pad) ? "" : Path.GetFileName(pad.Replace('\\', '/'));

    public static string Pad(string basis, string? opgegeven)
    {
        var env = Environment.GetEnvironmentVariable("NZBSTREAMER_INRICHTING");
        var waarde = !string.IsNullOrWhiteSpace(opgegeven) ? opgegeven : !string.IsNullOrWhiteSpace(env) ? env : Path.Combine(basis, "test.json");
        return Path.GetFullPath(Path.IsPathRooted(waarde!) ? waarde! : Path.Combine(basis, waarde!));
    }

    public static async Task<(bool Gelukt, string? Fout)> ImporteerAsync(string dataMap, string pad)
    {
        var opslag = new InstellingenOpslag(dataMap);
        if (opslag.HeeftBestaandeInstellingen || new GebruikersOpslag(dataMap).AccountsAan) return (false, "bestaande installatie");
        if (!File.Exists(pad)) return (false, null);
        try
        {
            var info = new FileInfo(pad);
            if (info.Length > 1024 * 1024) return (false, "bestand: maximaal 1 MB");
            var input = JsonSerializer.Deserialize(await File.ReadAllBytesAsync(pad), InrichtingJson.Default.TestInrichting);
            if (input is null) return (false, "bestand: leeg of ongeldig");
            var meerdere = input.Gebruikersmodus.Equals("meerdere", StringComparison.OrdinalIgnoreCase);
            if (!meerdere && !input.Gebruikersmodus.Equals("een", StringComparison.OrdinalIgnoreCase)) return (false, "gebruikersmodus: kies een of meerdere");
            if (meerdere && (input.Beheerder is null || !GebruikersOpslag.NaamGeldig(input.Beheerder.Naam) || !GebruikersOpslag.WachtwoordGeldig(input.Beheerder.Wachtwoord))) return (false, "beheerder: naam of wachtwoord ongeldig");
            var nieuws = input.Nieuwsserver ?? new();
            if (nieuws.Poort is < 1 or > 65535 || nieuws.MaxVerbindingen is < 2 or > 100) return (false, "nieuwsserver: poort of maximaal aantal verbindingen ongeldig");
            if (input.DagenSpots is < 1 or > 3650) return (false, "dagenSpots: kies 1 tot en met 3650");
            if (!string.IsNullOrWhiteSpace(nieuws.Host) && (string.IsNullOrWhiteSpace(nieuws.Gebruiker) != string.IsNullOrWhiteSpace(nieuws.Wachtwoord))) return (false, "nieuwsserver: gebruikersnaam en wachtwoord moeten samen zijn ingevuld");
            var sab = input.Sabnzbd ?? new();
            if (!string.IsNullOrWhiteSpace(sab.Url) && (!Uri.TryCreate(sab.Url, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(u.UserInfo) || !string.IsNullOrEmpty(u.Query))) return (false, "sabnzbd.url: gebruik een http(s)-adres zonder sleutel in de URL");
            var downloadMap = string.IsNullOrWhiteSpace(input.DownloadMap) ? null : Path.GetFullPath(Path.IsPathRooted(input.DownloadMap) ? input.DownloadMap : Path.Combine(Path.GetDirectoryName(pad)!, input.DownloadMap));
            var pluginPaths = new List<(TestPlugin Plugin, string Pad)>();
            foreach (var plugin in input.Plugins ?? [])
            {
                if (string.IsNullOrWhiteSpace(plugin.Zip)) return (false, "plugins.zip: pad ontbreekt");
                var zip = Path.GetFullPath(Path.IsPathRooted(plugin.Zip) ? plugin.Zip : Path.Combine(Path.GetDirectoryName(pad)!, plugin.Zip));
                if (!File.Exists(zip)) return (false, "plugins.zip: bestand niet gevonden");
                pluginPaths.Add((plugin, zip));
            }

            if (downloadMap is not null) Directory.CreateDirectory(downloadMap);
            if (pluginPaths.Count > 0)
            {
                await using var beheer = new PluginBeheer(dataMap, () => "http://127.0.0.1:5000");
                var instellingenPlugins = new PluginInstellingen(dataMap);
                foreach (var (plugin, zip) in pluginPaths)
                {
                    await using var bestand = File.OpenRead(zip);
                    var paket = await beheer.InstalleerAsync(bestand, starten: false);
                    if (plugin.Instellingen is { Count: > 0 } waarden)
                    {
                        var fouten = instellingenPlugins.Bewaar(paket.Plugin, waarden);
                        if (fouten.Count > 0) return (false, "plugins.instellingen: een of meer waarden zijn ongeldig");
                    }
                }
            }
            var instellingen = new Instellingen(new VerbindingInstellingen(nieuws.Host, nieuws.Poort, nieuws.Tls, LeegNaarNull(nieuws.Gebruiker), nieuws.MaxVerbindingen, 2),
                new AchtergrondInstellingen(input.DagenSpots), Sabnzbd: new SabnzbdInstellingen(sab.Url, !string.IsNullOrWhiteSpace(sab.Url)),
                Bijnaam: "Anoniem", DownloadMap: downloadMap);
            opslag.Bewaar(instellingen, new Geheimen(NewsWachtwoord: LeegNaarNull(nieuws.Wachtwoord), TmdbSleutel: LeegNaarNull(input.Metadata?.TmdbSleutel),
                CijferSleutel: LeegNaarNull(input.Metadata?.MdbListSleutel), SabnzbdApiSleutel: LeegNaarNull(sab.ApiSleutel)));
            if (meerdere)
            {
                var gebruiker = new GebruikersOpslag(dataMap).EersteGebruiker(input.Beheerder!.Naam, input.Beheerder.Wachtwoord, System.Net.IPAddress.Loopback, null, [], new ReleaseVoorkeur());
                if (gebruiker.Gebruiker is null) return (false, "beheerder: account kon niet worden aangemaakt");
            }
            return (true, null);
        }
        catch (JsonException) { return (false, "bestand: JSON ongeldig"); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or PluginPakketFout) { return (false, "invoer: bestand, map of plugin kon niet worden verwerkt"); }
    }

    private static string? LeegNaarNull(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(TestInrichting))]
internal sealed partial class InrichtingJson : JsonSerializerContext;
