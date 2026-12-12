using System.Text.Json;
using System.Text.Json.Serialization;

namespace NZBstreamer.Core.Instellingen;

/// <summary>Newsserver-instellingen zonder geheimen (staat in settings.json).</summary>
public sealed record VerbindingInstellingen(
    string Host = "",
    int Poort = 563,
    bool Ssl = true,
    string? Gebruiker = null,
    int MaxVerbindingen = 8,
    int SyncVerbindingen = 2,
    int? RetentieJaren = null)
{
    public int StreamVerbindingen => Math.Max(0, MaxVerbindingen - SyncVerbindingen);
}

/// <summary>Spots op de achtergrond (zoals Start "Pre-cache & Geschiedenis").</summary>
/// <param name="PeriodeDagen">Hoe ver terug bij de eerste keer; null = alles wat de newsserver nog heeft (retentie).</param>
/// <param name="Afbeeldingen">Posters vooraf ophalen (verkleind).</param>
/// <param name="Beschrijvingen">Volledige spot (beschrijving, NZB-verwijzing) vooraf ophalen.</param>
/// <param name="Reacties">Reactieteksten vooraf ophalen (de koppen en tellers komen altijd mee).</param>
/// <param name="SyncMinuten">Elke hoeveel minuten nieuwe spots ophalen; 0 = alleen met de hand.</param>
public sealed record AchtergrondInstellingen(int? PeriodeDagen = 30, bool Afbeeldingen = false, bool Beschrijvingen = false, bool Reacties = false, int SyncMinuten = 5);

/// <summary>Voorkeuren voor automatisch kiezen tussen versies van dezelfde film (5.1).</summary>
/// <param name="MaxResolutie">Hoogste resolutie die je wilt (720, 1080 of 2160): hogere versies vallen af.</param>
/// <param name="Codec">Voorkeurscodec ("H.265", "H.264", "AV1") of null = maakt niet uit.</param>
/// <param name="MaxGrootteGb">Grotere versies vallen af; null = geen grens.</param>
public sealed record ReleaseVoorkeur(int MaxResolutie = 2160, string? Codec = null, int? MaxGrootteGb = null);

/// <summary>Wachtwoordboek (5.7): onthouden en automatisch proberen; hoeveel kandidaten maximaal.</summary>
public sealed record WachtwoordInstellingen(bool Aan = true, int MaxKandidaten = 10);

/// <summary>Posters en filminfo van TMDB (2.5) met de eigen API-sleutel van de gebruiker (sleutel in secrets.json).</summary>
public sealed record MetadataInstellingen(bool Aan = true, string Taal = "nl-NL");

/// <summary>Nachtelijke Usenet-controle (5.8): om <c>Uur</c> (lokale tijd) elke opgeslagen NZB die <c>Dagen</c> niet gecontroleerd is.</summary>
public sealed record ControleInstellingen(bool Aan = true, int Uur = 4, int Dagen = 7, int DagGelijktijdigeControles = 4, int NachtGelijktijdigeControles = 2)
{
    public int MaxGelijktijdigeControles(DateTime lokaleTijd) => Math.Clamp(lokaleTijd.Hour is >= 1 and < 7 ? NachtGelijktijdigeControles : DagGelijktijdigeControles, 1, 16);
}

/// <summary>Streamingbibliotheek (5.4): map voor .strm-bestanden en het adres waarop Jellyfin/Kodi deze server bereiken.</summary>
/// <param name="Automatisch">Nieuwe films/afleveringen van de laatste <c>TerugkijkDagen</c> zelf toevoegen (beste versie volgens de releasevoorkeur).</param>
/// <param name="TerugkijkDagen">Hoe ver terug automatisch toevoegen; automatisch toegevoegde items ouder dan dit verdwijnen weer.</param>
public sealed record BibliotheekInstellingen(string? Map = null, string? BasisUrl = null, bool Automatisch = false, int TerugkijkDagen = 14, int MaxPerRonde = 10)
{
    [JsonIgnore] public bool Ingesteld => !string.IsNullOrWhiteSpace(Map) && !string.IsNullOrWhiteSpace(BasisUrl);
}

/// <summary>Adres van de SABnzbd-server; de API-sleutel staat apart in secrets.json.</summary>
public sealed record SabnzbdInstellingen(string Url = "", bool Aan = true)
{
    [JsonIgnore] public bool Ingesteld => Uri.TryCreate(Url, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps) && string.IsNullOrEmpty(u.UserInfo) && string.IsNullOrEmpty(u.Query) && string.IsNullOrEmpty(u.Fragment);
}

public sealed record WensMeldingenInstellingen(bool EmailAan = false, string Host = "", int Poort = 587, string? Gebruiker = null, string? Afzender = null, string? Geadresseerde = null, bool Tls = true, bool TelegramAan = false);

/// <summary>Updates komen uit de GitHub-release van NZBstreamer; automatisch toepassen staat standaard uit.</summary>
public sealed record ServerUpdateInstellingen(bool Automatisch = false);

/// <summary>Optionele Meilisearch-zoeklaag; de API-sleutel wordt apart in secrets.json bewaard.</summary>
public sealed record MeilisearchInstellingen(bool Aan = false, string Url = "", string IndexNaam = "nzbstreamer");

public sealed record Instellingen(VerbindingInstellingen Verbindingen, AchtergrondInstellingen? Achtergrond = null, ReleaseVoorkeur? Release = null, WachtwoordInstellingen? Wachtwoorden = null, MetadataInstellingen? Metadata = null, ControleInstellingen? Controle = null, BibliotheekInstellingen? Bibliotheek = null, SabnzbdInstellingen? Sabnzbd = null, string Bijnaam = "Anoniem", string BlacklistUrl = "https://spotlist.store/spotnet/blacklist.xml", WensMeldingenInstellingen? WensMeldingen = null, string? DownloadMap = null, ServerUpdateInstellingen? ServerUpdates = null, MeilisearchInstellingen? Meilisearch = null)
{
    public static Instellingen Standaard { get; } = new(new VerbindingInstellingen());

    /// <summary>Nooit null (oude settings.json zonder dit blok krijgt de standaard).</summary>
    [JsonIgnore] public AchtergrondInstellingen AchtergrondOfStandaard => Achtergrond ?? new();
    [JsonIgnore] public ReleaseVoorkeur ReleaseOfStandaard => Release ?? new();
    [JsonIgnore] public WachtwoordInstellingen WachtwoordenOfStandaard => Wachtwoorden ?? new();
    [JsonIgnore] public MetadataInstellingen MetadataOfStandaard => Metadata ?? new();
    [JsonIgnore] public ControleInstellingen ControleOfStandaard => Controle ?? new();
    [JsonIgnore] public BibliotheekInstellingen BibliotheekOfStandaard => Bibliotheek ?? new();
    [JsonIgnore] public SabnzbdInstellingen SabnzbdOfStandaard => Sabnzbd ?? new();
    [JsonIgnore] public WensMeldingenInstellingen WensMeldingenOfStandaard => WensMeldingen ?? new();
    [JsonIgnore] public ServerUpdateInstellingen ServerUpdatesOfStandaard => ServerUpdates ?? new();
    [JsonIgnore] public MeilisearchInstellingen MeilisearchOfStandaard => Meilisearch ?? new();
}

/// <summary>Geheimen apart (secrets.json, op Linux rechten 600). Nooit in API-antwoorden of logs.</summary>
public sealed record Geheimen(string? NewsWachtwoord = null, string? TmdbSleutel = null, string? SabnzbdApiSleutel = null, string? CijferSleutel = null, string? SmtpWachtwoord = null, string? TelegramBotToken = null, string? TelegramChatId = null, string? SteamSleutel = null, string? MeilisearchApiSleutel = null)
{
    public override string ToString() => "Geheimen { *** }";
}

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, WriteIndented = true)]
[JsonSerializable(typeof(Instellingen))]
[JsonSerializable(typeof(Geheimen))]
[JsonSerializable(typeof(WensMeldingenInstellingen))]
[JsonSerializable(typeof(ServerUpdateInstellingen))]
[JsonSerializable(typeof(ExportInhoud))]
internal sealed partial class InstellingenJson : JsonSerializerContext;

/// <summary>Leest en schrijft settings.json en secrets.json in de datamap. Schrijven is atomair (tijdelijk bestand + verplaatsen).</summary>
public sealed class InstellingenOpslag(string map)
{
    private readonly Lock slot = new();
    private string Instellingenpad => Path.Combine(map, "settings.json");
    private string Geheimenpad => Path.Combine(map, "secrets.json");

    public bool HeeftBestaandeInstellingen => File.Exists(Instellingenpad) || File.Exists(Geheimenpad);

    public Instellingen LeesInstellingen()
    {
        lock (slot) return Lees(Instellingenpad, InstellingenJson.Default.Instellingen) ?? Instellingen.Standaard;
    }

    public Geheimen LeesGeheimen()
    {
        lock (slot) return Lees(Geheimenpad, InstellingenJson.Default.Geheimen) ?? new Geheimen();
    }

    public void Bewaar(Instellingen instellingen, Geheimen geheimen)
    {
        lock (slot)
        {
            Directory.CreateDirectory(map);
            Schrijf(Geheimenpad, JsonSerializer.SerializeToUtf8Bytes(geheimen, InstellingenJson.Default.Geheimen), geheim: true);
            Schrijf(Instellingenpad, JsonSerializer.SerializeToUtf8Bytes(instellingen, InstellingenJson.Default.Instellingen), geheim: false);
        }
    }

    private static T? Lees<T>(string pad, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type)
    {
        if (!File.Exists(pad)) return default;
        try { return JsonSerializer.Deserialize(File.ReadAllBytes(pad), type); }
        catch (JsonException e) { throw new InvalidDataException($"{Path.GetFileName(pad)} is beschadigd: {e.Message}", e); }
    }

    private static void Schrijf(string pad, byte[] inhoud, bool geheim)
    {
        var tijdelijk = pad + ".nieuw";
        var opties = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };
        if (geheim && !OperatingSystem.IsWindows()) opties.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        using (var f = new FileStream(tijdelijk, opties)) { f.Write(inhoud); f.Flush(flushToDisk: true); }
        File.Move(tijdelijk, pad, overwrite: true);
    }
}
