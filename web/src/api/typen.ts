export type Categorie = 'beeld' | 'series' | 'boeken' | 'muziek' | 'spellen' | 'applicaties' | 'erotiek'

export interface FilmKaart {
  id: string
  titel: string
  jaar?: number
  poster?: string
  categorie: Categorie
  kwaliteit?: string        // bijv. HD, x264, 2160p
  grootte: number           // bytes
  beschikbaar: boolean      // compleet op Usenet (groen vinkje)
  datum: string             // ISO, voor sorteren op leeftijd
  afzender: string
}

export interface Release { id: string; naam: string; grootte: number; kwaliteit?: string }

export interface Reactie { id: string; afzender: string; tekst: string; datum: string; jij?: boolean }
export interface Nummer { nr: number; titel: string; duurSec: number; fragment?: string }

export interface NzbBestand { naam: string; grootte: number }
export interface NzbBestandInfo { naam: string; grootte: number; segmenten: number; ontbrekend: number }
export interface NzbInfo { id: string; bestanden: NzbBestandInfo[]; video: string | null; wachtwoord: boolean }
export interface TestUitslag { ok: boolean; code: number | null; melding: string; ms: number }
export interface SabnzbdInstellingen { url: string; sleutelIngesteld: boolean; aan: boolean }
export interface SabnzbdItem { id: string; naam: string; status: string; procent: number; grootte: string; resterend: string; categorie: string }
export interface SabnzbdWachtrij { status: string; snelheid: string; totaal: string; resterend: string; items: SabnzbdItem[] }
export interface SabnzbdToevoeging { id: string; naam: string }
export interface StreamMelding { melding: string; wachtwoordNodig?: boolean }
export type DownloadFase = 'wachten' | 'downloaden' | 'herstellen' | 'uitpakken' | 'klaar' | 'fout'
export interface DownloadStatus { fase: DownloadFase; procent: number; melding: string | null; wachtwoordNodig: boolean; video: string | null; grootte: number; gedaan?: number; totaal?: number; ontbrekend?: number; snelheid?: number; restSeconden?: number | null }
export interface PluginManifest { id: string; naam: string; versie: string; programma: string; gebeurtenissen?: string[] | null; omschrijving?: string | null; instellingen?: PluginInstelling[] | null }
export interface PluginGebruikersVoorkeuren { id: string; naam: string; instellingen: PluginInstelling[]; waarden: Record<string, unknown> }
// 3.1 Instellingenschema uit plugin.json. GET /api/plugins/{id}/instellingen → PluginWaarden;
// PUT dezelfde route met { sleutel: waarde } → 204 | 400 { fouten } | 404. Weglaten = houden, null = standaard, geheim "" = wissen.
export type PluginSoort = "tekst" | "getal" | "aan" | "keuze" | "geheim"
export interface PluginInstelling { sleutel: string; soort: PluginSoort; label: string; standaard?: unknown; keuzes?: string[] | null; uitleg?: string | null; min?: number | null; max?: number | null }
export interface PluginWaarden { waarden: Record<string, unknown>; geheimen: Record<string, boolean> }
export interface Spot { messageId: string; titel: string; tag: string; poster: string; categorie: number; subCats: string[]; grootte: number; datum: string; spotterId: string | null; reacties?: number; waardering?: number | null; groep?: string | null; versies?: number }
export interface SpotLijst { totaal: number; spots: Spot[] }
export interface SpotVraag { q?: string; categorie?: number; sub?: string; poster?: string; pagina?: number; perPagina?: number; gegroepeerd?: boolean; groep?: string; veld?: 'titel' | 'spotter' | 'acteur'; jaar?: string; bewaard?: boolean; minimumCijfer?: number; sorteer?: 'datum' | 'titel' | 'grootte' | 'afzender' | 'score'; oplopend?: boolean }
export interface SpotSyncStatus { bezig: boolean; laatste: number; hoogste: number; spots: number; nieuwLaatsteRonde: number; laatsteRonde: string | null; fout: string | null }
export interface SpotVolledig { messageId: string; titel: string; beschrijving: string; tag: string; poster: string; website: string | null; categorie: number; subCats: string[]; grootte: number; bestandsnaam: string | null; nzb: string[]; afbeelding: string[]; afbeeldingUrl: string | null; afbeeldingBreedte: number | null; afbeeldingHoogte: number | null; geverifieerd: boolean; spotterId: string | null; datum: string }

export interface FilmDetail extends FilmKaart {
  duurMin?: number
  genres: string[]
  imdb?: number
  imdbStemmen?: number
  regisseur?: string
  cast?: string[]
  trailerYoutube?: string   // YouTube-id
  naarSab: boolean          // al naar SABnzbd gestuurd
  reacties: number
  reactieLijst: Reactie[]
  meerZoalsDit: FilmKaart[]
  muziek?: { nummers: Nummer[] }
  spel?: { steamScore: number; steamStemmen: number; afbeeldingen: string[]; steamUrl: string }
  wachtwoord?: string
  beschrijving?: string     // platte tekst uit de spot; links worden klikbaar gemaakt
  nfo?: string
  bestanden: NzbBestand[]
  releases: Release[]       // versies (zelfde film, andere release)
}

export interface StreamStatus { status: 'bezig' | 'klaar' | 'fout'; procent?: number; fout?: string }

export type Sortering = 'leeftijd' | 'titel' | 'grootte'
export interface Zoekvraag { tekst?: string; veld?: 'titel' | 'afzender' | 'tag'; categorie?: Categorie | 'nieuw' | 'laatste24'; sorteer?: Sortering; aflopend?: boolean; subfilters?: string[] }
export interface AchtergrondInstellingen { periodeDagen: number | null; afbeeldingen: boolean; beschrijvingen: boolean; reacties: boolean; syncMinuten: number }
export interface Blokkade { spotterId: string; poster: string | null; reden: string | null; sinds: string }
export interface SpotReactie { messageId: string; poster: string; datum: string; waardering: number; tekst: string | null; geverifieerd: boolean; spotterId: string | null }
export interface ReleaseVoorkeur { maxResolutie: 480 | 576 | 720 | 1080 | 2160; codec: 'H.264' | 'H.265' | 'AV1' | null; maxGrootteGb: number | null }
export interface BekendWachtwoord { wachtwoord: string; afzender: string | null; categorie: number | null; keren: number; laatst: string; eigen: boolean }
export interface WachtwoordInstellingen { aan: boolean; maxKandidaten: number }
export interface GeenRuimte { melding: string; nodig: number; vrij: number; alternatief: Spot | null }

// 2.5 Posters en filminfo (TMDB, eigen sleutel). GET/PUT /api/instellingen/metadata, POST …/metadata/test,
// POST /api/spots/info { ids: string[] (max 50) } → SpotInfo[] (503 = uit of geen sleutel).
export interface MetadataInstellingen {
  aan: boolean
  taal: string
  sleutelIngesteld: boolean
  cijferSleutelIngesteld?: boolean
  steamSleutelIngesteld?: boolean
}
export interface MetadataWijziging {
  aan: boolean
  taal: string
  sleutel?: string | null   // weglaten/null = houden, "" = wissen
  cijferSleutel?: string | null
  steamSleutel?: string | null
}
export interface SteamSpelInfo { appId: number; naam: string; score: number | null; stemmen: number | null; url: string; screenshots: string[] }
export interface SteamSleutelStatus { ingesteld: boolean }
export interface FilmInfo {
  tmdbId: number
  soort: 'film' | 'serie'
  titel: string
  jaar: number | null
  overzicht: string | null
  poster: string | null       // volledig adres op image.tmdb.org (w342)
  trailer?: string | null     // volledig YouTube-adres, of null
  achtergrond: string | null  // w1280
  imdbId: string | null
  waardering: number | null
  stemmen: number | null
  genres: string[]
}
export interface SpotInfo {
  messageId: string
  info: FilmInfo | null
}

// 5.8 Usenet-beschikbaarheid. GET /api/beschikbaarheid → Uitslag[] (slechtste eerst);
// GET|POST /api/nzb/{id}/beschikbaarheid → Beschikbaarheid (GET 404 = nog nooit; POST = nu controleren, 503/502);
// GET/PUT /api/instellingen/controle → ControleInstellingen (uur 0–23, dagen 1–365).
export interface Uitslag {
  nzbId: string
  getest: number
  ontbrekend: number
  wanneer: string
  compleet: boolean
  percentage: number
}
export interface Beschikbaarheid extends Uitslag {
  alternatief: Spot | null   // alleen bij gaten: beste andere versie van dezelfde film
}
export interface ControleInstellingen {
  aan: boolean
  uur: number
  dagen: number
  dagGelijktijdigeControles: number
  nachtGelijktijdigeControles: number
}

export interface DownloadMapInstellingen { map: string; eigenMap: boolean; standaardMap: string }
export interface ServerUpdateStatus { huidigeVersie: string; nieuwsteVersie: string | null; tag: string | null; releaseUrl: string | null; bestand: string | null; sha256: string | null; fase: string; melding: string | null; gecontroleerd: string | null }
export interface ServerUpdates { automatisch: boolean; status: ServerUpdateStatus }

// 5.4 Streamingbibliotheek (.strm voor Jellyfin/Kodi/Emby). GET/PUT /api/instellingen/bibliotheek (400 { fouten }: map, basisUrl);
// GET /api/bibliotheek → BibliotheekItem[]; POST /api/bibliotheek { nzbId } → BibliotheekItem (409 niet ingesteld, 404, 500);
// DELETE /api/bibliotheek/{nzbId} → 204 | 404.
export interface BibliotheekInstellingen {
  map: string | null       // volledig pad op de server
  basisUrl: string | null  // adres van deze server zoals Jellyfin het ziet, bijv. http://192.168.1.10:8100
  automatisch?: boolean    // nieuwe films/afleveringen zelf toevoegen (beste versie); 400 fouten.automatisch als map/adres ontbreekt
  terugkijkDagen?: number  // 1–365, standaard 14; automatisch toegevoegde items ouder dan dit gaan er weer uit
  maxPerRonde?: number     // 1–100, standaard 10
}
export interface BibliotheekItem {
  nzbId: string
  titel: string
  pad: string              // relatief, bijv. Films/Titel (2021)/Titel (2021).strm
  toegevoegd: string
  groep?: string | null
  automatisch?: boolean
}
// 3.1 Pluginstatus. GET /api/plugins/status → PluginStatus[]. De webinterface van een plugin zit onder /api/plugin/{id}/…
export interface PluginStatus { id: string; ingeschakeld: boolean; draait: boolean; poort: number | null; herstarts: number; fout: string | null }
// 5.12 Pluginbeheer. POST /api/plugins (body = ZIP, Content-Type application/zip) → PluginInstallatie; 400 → { melding }.
// DELETE /api/plugins/{id}?gegevens=true → 204 (zonder ?gegevens blijven instellingen en gegevens bewaard); 404 = onbekend.
export interface PluginInstallatie { plugin: PluginManifest; vorigeVersie: string | null }
// 5.12 Versleutelde export: POST /api/plugins/export { wachtwoord } (min. 8 tekens) → bestand nzbstreamer-plugins.nzbsp.
// Import: POST /api/plugins/import { wachtwoord, bestand: base64 } → string[] (ids); 400 → { melding } (o.a. verkeerd wachtwoord).
export interface PluginImport { wachtwoord: string; bestand: string; pluginDoelen?: string[] }
export interface ExportImportVoorbeeld { nieuwsserver: boolean; geheimen: boolean; plugins: boolean; accounts: boolean; metadata: boolean; downloadMap: boolean; sabnzbd: boolean; blokkadesAantal: number; bewaardeSpotsAantal: number; pluginIds: string[]; ontbrekendePlugins: string[] }
export interface TestInrichtingVoorbeeld { gebruikersmodus: string; nieuwsserver: boolean; metadata: boolean; downloadMap: boolean; sabnzbd: boolean; pluginZipAantal: number; pluginZipNamen: string[] }

// 5.6 Ondertitels uit de release. GET /api/nzb/{id}/ondertitels → Ondertitel[] (Nederlands eerst);
// GET /api/nzb/{id}/ondertitel?bestand=… → text/vtt (bruikbaar als <track src>); 404 = geen ondertitel, 503 = geen newsserver.
export interface Ondertitel { id: string; bron: 'los' | 'archief' | 'ingebouwd'; bestand: string | null; taal: string | null; label: string; url: string }

// 5.6 Plugin "ondertitels" (via de kern-proxy). GET /api/plugin/ondertitels/zoek?titel=&jaar=&seizoen=&aflevering=&imdb=&tmdb=&tvdb=&release=
// → GevondenOndertitel[] (beste eerst). GET /api/plugin/ondertitels/ondertitel/{id} → text/vtt.
// 503 = plugin draait niet of sleutel ontbreekt; 429 = daglimiet; body dan { detail } (ProblemDetails).
export interface GevondenOndertitel { id: string; taal: string; naam: string; downloads: number; bron: string; hashKlopt: boolean; slechthorend: boolean; score: number }
// GET /api/nzb/{id}/moviehash → MovieHash; geef hash mee als &hash= bij het zoeken. 404/409/502 = gewoon zonder hash zoeken.
export interface MovieHash { hash: string; grootte: number }

// Centrale blacklist. GET/PUT /api/instellingen/blacklist (PUT { url }, leeg = uit) → Blacklist; POST .../bijwerken → Blacklist;
// 400 → Fouten (url), 409 = geen adres, 502 → { melding }.
export interface Blacklist { url: string; aantal: number; bijgewerkt: string | null }

// Alle instellingen. POST /api/instellingen/export { wachtwoord } (min. 8) → bestand nzbstreamer-instellingen.nzbs;
// POST /api/instellingen/import { wachtwoord, bestand: base64 } → 204; 400 → { melding }. Zelfde body als PluginImport.

// Menu en bovenbalk. GET /api/spots/aantallen?uren=24&spotterUren=72
export interface SpotAantallen {
  beeld: number; series: number; boeken: number; erotiek: number; muziek: number; spellen: number; applicaties: number
  spotters: { poster: string; aantal: number }[]   // actiefste eerst, hoogstens 3
}
