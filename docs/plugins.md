# Plugins schrijven

Een plugin is een **los programma** dat de NZBstreamer-server start en in leven houdt. Crasht een plugin, dan draait de
server gewoon door en herstart hem (wachttijd loopt op tot 60 s). Plugins mogen elke taal gebruiken; met .NET is het
het makkelijkst via de Plugin-SDK.

## Snel beginnen (.NET)
```sh
dotnet new install ./templates/plugin          # één keer
cd src/Plugins
dotnet new nzbstreamer-plugin -n Ondertitels   # maakt src/Plugins/Ondertitels
dotnet publish Ondertitels -c Release -r linux-x64 -o <data>/plugins/ondertitels
```
Herstart de server: hij leest `data/plugins/*/plugin.json` en start elke geldige plugin.
Kijk naar `src/Plugins/Voorbeeld` voor het kleinste werkende voorbeeld.

## plugin.json
```jsonc
{
  "id": "ondertitels",              // = mapnaam; kleine letters, cijfers en -
  "naam": "Ondertitels",
  "versie": "1.0.0",
  "programma": "ondertitels",       // binnen de pluginmap; op Windows mag .exe weg
  "omschrijving": "…",
  "instellingen": [                 // de webclient maakt hier zelf het formulier van
    { "sleutel": "taal", "soort": "keuze", "label": "Taal", "standaard": "nl", "keuzes": ["nl", "en"] },
    { "sleutel": "max", "soort": "getal", "label": "Maximaal", "standaard": 3, "min": 1, "max": 10 },
    { "sleutel": "aan", "soort": "aan", "label": "Aan", "standaard": true },
    { "sleutel": "map", "soort": "tekst", "label": "Map", "uitleg": "Hulptekst onder het veld." },
    { "sleutel": "apiSleutel", "soort": "geheim", "label": "API-sleutel" }
  ]
}
```
Soorten: `tekst`, `getal` (met `min`/`max`), `aan` (ja/nee), `keuze` (uit `keuzes`), `geheim`.
Een **geheim** gaat nooit terug naar de webclient (die ziet alleen "ingevuld") en heeft geen standaard;
alleen de plugin zelf krijgt de waarde. Waarden staan in `data/plugin-instellingen/` (geheimen apart, rechten 600).

## Wat de plugin meekrijgt
| Omgevingsvariabele | Betekenis |
|---|---|
| `NZBSTREAMER_POORT` | Luister op **127.0.0.1** op deze poort |
| `NZBSTREAMER_URL` | Adres van de server (kern-API) |
| `NZBSTREAMER_TOKEN` | Eigen token: stuur mee als kop `X-Plugin-Token` naar de kern-API |
| `NZBSTREAMER_DATA` | Eigen gegevensmap (`data/plugin-data/<id>`); de uitvoer van de plugin staat in `plugin.log` |
| `NZBSTREAMER_PLUGIN` | Het id |

De plugin moet `GET /health` beantwoorden met 200; de server wacht daar maximaal 15 s op.

## Verkeer
- **Client → plugin:** alles onder `/api/plugin/<id>/…` stuurt de server door naar `http://127.0.0.1:<poort>/…`
  (methode, body, query, `Accept`, `Range`; antwoord met `Content-Type`, `Content-Length`, `Content-Range`).
  Draait de plugin niet: 503.
- **Plugin → kern:** `GET /api/kern/instellingen` met `X-Plugin-Token` geeft de instellingen, ook geheimen.
  Zonder geldig token: 401.
- Alle `/api/kern/`-routes vereisen het eigen `X-Plugin-Token`, ook als accounts aan staan: `GET /api/kern/spots`
  (filters `categorie`, `groep`, `sinds`, `pagina`, `perPagina`), `/spots/beste?groep=`, `/spots/{messageId}`,
  `POST /spots/{messageId}/nzb`, `GET /nzb/{id}/bestand` en `POST /nzb/{id}/streamadres` (`{ url }`).
- Het manifest kan `gebruikersRoutes` bevatten met `{ "methode": "GET", "pad": "/zoeken" }`-regels.
  Alleen die routepatronen (met `{id}` als padsegment) zijn voor gewone gebruikers bereikbaar; andere pluginroutes
  blijven beheerdersroutes. De kern verwijdert meegestuurde identiteit en geeft `X-NZB-Gebruiker-Id` door vanuit de
  sessie (zonder accounts is dit `0`). Een plugin mag via `POST /api/kern/meldingen` een melding plaatsen met
  `{ gebruikerId, soort, titel, tekst, link?, ernst?, poster?, oorzaak? }`. `GET /api/kern/tmdb/zoeken?tekst=&soort=`
  (soort `film` of `serie`) geeft TMDB-treffers zonder de sleutel te tonen. De gebeurtenis `gebruiker-verwijderd`
  bevat `gebruikerId`; ontvang die met `MapGebeurtenisMetGebruiker` uit de SDK.
- Optioneel `gebeurtenissen: ["spots-nieuw"]` in het manifest meldt na een ophaalronde met nieuwe spots
  `POST /gebeurtenis` met `{ soort, aantal }`. De kern wacht maximaal vijf seconden en logt fouten.
- `acties` bevat `{ id, label, icoon, bij, categorieen?, rol? }`; `bij` is `spot` of `nzb`, `rol` is `gebruiker`
  of `beheerder` (standaard). De plugin implementeert `POST /actie/{id}`. De client haalt toegestane acties op via
  `GET /api/plugins/acties` en voert ze uit via `POST /api/plugins/acties/{plugin}/{actie}` met `{ messageId }` of
  `{ nzbId }`; het antwoord is `{ melding }`. Acties zijn alleen zichtbaar als de plugin draait.

## Beheer-API (voor de webclient)
- `GET /api/plugins`: geïnstalleerde plugins met hun schema.
- `GET /api/plugins/status`: per plugin `draait`, `herstarts`, `fout`.
- `GET/PUT /api/plugins/<id>/instellingen`: zie opdracht 024 en `web/src/api/typen.ts`.
- `POST /api/plugins` (body = ZIP, max 200 MB): installeren, of up-/downgraden als het id al bestaat. Antwoord
  `{ plugin, vorigeVersie }`; bij een fout 400 met `{ melding }`. Instellingen en gegevens blijven staan.
- `DELETE /api/plugins/<id>`: stoppen en verwijderen; met `?gegevens=true` ook instellingen en `plugin-data/<id>`.

## Pakket (ZIP)
`plugin.json` in de root van de ZIP, of in één map in de root (zoals `mijnplugin-1.0/plugin.json`), met het programma
ernaast. De kern pakt veilig uit (geen paden buiten de map, max 10 000 bestanden en 1 GB), controleert het manifest
en of het programma erin zit, en maakt het op Linux/macOS uitvoerbaar. Pas daarna wordt de oude versie vervangen.
- `POST /api/plugins/export` met `{ wachtwoord }` (min. 8 tekens): alle plugininstellingen, geheimen inbegrepen, als
  versleuteld bestand (AES-GCM, sleutel via PBKDF2-SHA256, 600 000 rondes).
- `POST /api/plugins/import` met `{ wachtwoord, bestand }` (base64): zet ze terug; antwoord = lijst met plugin-ids.

## Plugin "ondertitels" (5.6)
`src/Plugins/Ondertitels`. Zoekt online als de release zelf geen ondertitel heeft (die levert de kern:
`/api/nzb/{id}/ondertitels`). Bronnen: OpenSubtitles, Subdl (alleen met TMDB- of IMDb-id) en SubSource, zoals in onze
Start-plugin. Bazarr nog niet: dat leest ondertitelbestanden naast een eigen videobestand, en die zijn er bij streamen niet.
- Instellingen: `opensubtitlesSleutel`, `subdlSleutel`, `subsourceSleutel` (geheim), `talen` (standaard `nl,en`),
  `volgorde` (standaard `opensubtitles,subdl,subsource`). Alleen bronnen met een sleutel doen mee; een bron die faalt
  wordt overgeslagen.

## Plugin "sabnzbd" (8.5)
`src/Plugins/Sabnzbd`. De acties **SABnzbd** bij een spot en een bestaande NZB gebruiken de kern-API om de NZB op te halen
en naar SABnzbd te sturen. De plugininstellingen bevatten het adres, de geheime API-sleutel en optioneel een SABnzbd-
categorie. `/api/plugin/sabnzbd/wachtrij` en de pause-, resume-, delete- en test-routes zijn alleen voor beheerders.
Bij de eerste installatie neemt de kern bestaande SABnzbd-instellingen eenmalig over als de plugin nog geen instellingen heeft.
De oude SABnzbd-routes en Instellingen-schermen blijven beschikbaar totdat de webclient is omgezet.
- `GET /api/plugin/ondertitels/zoek?titel=&jaar=&seizoen=&aflevering=&imdb=&tmdb=&release=&hash=` → lijst, beste eerst:
  taal van voorkeur → moviehash klopt → best passende release (gedeelde woorden, +5 voor de releasegroep) → niet voor
  slechthorenden → meest gedownload. "Alleen buitenlandse delen" valt af.
- `GET /api/plugin/ondertitels/ondertitel/{id}` → WebVTT. Zoekresultaten 12 uur in de cache, ondertitels blijvend.

## Installatie-ZIP's maken
`pwsh plugins.ps1` zet van elke plugin een ZIP in `dist/plugins/` voor deze PC (.NET 10 nodig). Kies die bij
Plugins → "Plugin installeren". Bij een release (tag `v*`) staan er per platform AOT-ZIP's bij de GitHub-release.

## Plugin "wensenlijst" (051)
`src/Plugins/Wensenlijst`. De plugin bewaart wensen apart en per gebruiker. `GET /api/plugin/wensenlijst/zoeken?tekst=&soort=`
geeft `{ tmdbBeschikbaar, resultaten: [{ tmdbId, soort, titel, jaar, omschrijving, releasedatum, poster, opWensenlijst, spotIds }] }`.
`GET/POST/DELETE /api/plugin/wensenlijst/wensen` beheert de eigen wensen; toevoegen accepteert ook vrije tekst met jaar,
resolutie en taal zonder TMDB. Een passende bestaande spot bij toevoegen of een nieuwe spot na `spots-nieuw` levert één
`wens`-melding op. Spots moeten exact overeenkomen op titel en (als opgegeven) jaar; vervolgtitels tellen niet mee.

## Meldingen (051, serverkant)
`GET /api/meldingen?pagina=&perPagina=&soort=&gelezen=&zoek=&vanaf=&tot=` geeft
`{ meldingen, ongelezen, perSoort, totaal, pagina, perPagina }`. Gebruik `PUT /api/meldingen/status` met
`{ ids, gelezen }` voor meerdere tegelijk, `PUT /api/meldingen/gelezen/alles` voor alles gelezen, `DELETE
/api/meldingen/{id}` voor één en `DELETE /api/meldingen/gelezen` om gelezen meldingen te wissen. `GET
/api/meldingen/stroom` is een SSE-stroom die bij een wijziging `event: meldingen` met dezelfde paginavorm uitstuurt.
`POST /api/meldingen/test` maakt lokaal een testbericht. De opslag is per gebruiker, ruimt meldingen na 90 dagen op en
verwijdert de wensen en meldingen van verwijderde gebruikers.

## Film- en seriepagina (057)
`GET /api/plugin/wensenlijst/titel/{soort}/{tmdbId}` geeft TMDB-metadata, maximaal 20 castleden, maximaal 20 exacte
spotmatches, `wensId` en `cijfers: { imdb, critici, publiek }`. TMDB-gegevens worden 30 dagen gecachet;
MDBList-cijfers 1 dag. De beheerder stelt de geheime `cijferSleutel` in via `/api/instellingen/metadata`.

MDBList wordt gelezen via `GET https://api.mdblist.com/tmdb/{movie|show}/{id}/` met een API-sleutel. De officiële schema
definieert `ratings` als een lijst objecten, maar documenteert de velden daarbinnen niet. De code leest daarom bekende
`source`/`value`/`score`-velden defensief en laat niet-herkende cijfers leeg. De officiële documentatie vermeldt 1.000
requests per dag op het gratis account (hoger per supporter-tier) en 1.000 read-requests per vijf minuten voor alle
tiers; `429` levert `Retry-After`. MDBList-voorwaarden verbieden misbruik en verwijzen naar toepasselijke wetgeving en
voorwaarden van derden; ze geven geen expliciete licentie voor verdere verspreiding van ratings.
