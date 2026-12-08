# Opdracht 048 — Streamerplugins: JellyStreamer, EmbyStreamer, KodiStreamer, PlexStreamer (Codex, na 047)

Vervangt het eerdere idee van één plugin `bibliotheek` (046, "Daarna"). Eén **generieke streamer** doet het gewone
werk; elke mediaspeler krijgt een eigen, kleine plugin die daarop voortbouwt en eigen aanpassingen kan hebben.

## Werkwijze

Alleen `src/`, `tests/`, `docs/` en `plugins.ps1`, **niet** `web/`. Geen `git add -A`, `stash`, `clean` of `reset`;
lokaal committen (per stap), niet pushen. Native AOT: alles geregistreerd; server en plugin na elke stap echt starten.
De ingebouwde bibliotheek in de kern **blijft nog staan** tot Claude de schermen heeft omgezet.

## Gedeeld: `src/NZBstreamer.Streamer` (bibliotheek, geen plugin)

- Items beheren (toevoegen, lijst, verwijderen), eigen database in de gegevensmap van de plugin.
- Mappen en namen zoals `StrmBibliotheek` nu (`Films/Titel (Jaar)/…`, `Series/Titel/Season 01/…`); alleen binnen de
  ingestelde map schrijven en verwijderen.
- Automatisch toevoegen bij `spots-nieuw`, met de beste versie volgens de releasevoorkeur, zoals de kern nu doet.
- Streamadres via de kern (`POST /api/kern/nzb/{id}/streamadres`).
- Acties bij spot en NZB, en de routes `GET /items`, `DELETE /items/{id}`, `POST /herstellen`, `POST /test`.
- Per speler uit te breiden op: welke bestanden er bij een item komen, en wat er na een wijziging gebeurt
  (bibliotheek verversen). Geen kopieën van gedeelde code in de plugins.
- Ontbreekt er iets in de kern-API (bijvoorbeeld TMDB- of IMDb-nummer), voeg het daar toe.

Een item verwijderen of de plugin verwijderen maakt de bijbehorende streamsleutel ongeldig.

## De plugins

| Map / id | Naam | Bestanden | Na een wijziging | Instellingen naast map en serveradres |
|---|---|---|---|---|
| `jellystreamer` | JellyStreamer | `.strm` + `.nfo` | Jellyfin-bibliotheek verversen | Jellyfin-adres, API-sleutel (geheim) |
| `embystreamer` | EmbyStreamer | `.strm` + `.nfo` | Emby-bibliotheek verversen | Emby-adres, API-sleutel (geheim) |
| `kodistreamer` | KodiStreamer | `.strm` + `.nfo` | JSON-RPC `VideoLibrary.Scan` | Kodi-adres, gebruikersnaam, wachtwoord (geheim) |
| `plexstreamer` | PlexStreamer | virtuele videobestanden (Plex leest geen `.strm`) | bibliotheekonderdeel verversen | Plex-adres, token (geheim), onderdeel |

Leeg adres = niet verversen. Meerdere plugins naast elkaar moet kunnen; elk met eigen map en lijst.
Sleutels en wachtwoorden nooit in een antwoord, log, foutmelding of URL in een foutmelding.

## Stappen

1. Gedeelde streamer + `jellystreamer`. Bestaande bibliotheek (map, adres, items) eenmalig overnemen.
2. `embystreamer` en `kodistreamer`.
3. `plexstreamer`: Linux (FUSE) **en** Windows (WinFsp), net als onze eigen Start-plugin `startplexstreamer`; duidelijke
   melding als het onderdeel ontbreekt. Posters en ondertitels uit de map gaan mee. Eerst een kort voorstel in het verslag
   (aanpak in .NET met Native AOT, wat er op de machine nodig is) en wachten op akkoord. Uitgangspunt is onze eigen
   werkende proef: virtuele map, bestandsgrootte vooraf opvragen, ingepakte en dode releases overslaan.

## Klaar wanneer

Per plugin tests met een nagebootste mediaserver: toevoegen, verwijderen, verversen, fout adres of sleutel, en niets
schrijven buiten de map. Pakketten via `plugins.ps1` en de release. Vermeld welke webonderdelen Claude moet aanpassen.

## Webclient voor Claude

- Spotkaarten, spotdetail en NZB-details moeten gebruikersacties uit `GET /api/plugins/acties` tonen en de actieknop
  naar `POST /api/plugins/acties/{plugin}/{actie}` sturen. De manifestrol bepaalt of een actie voor gewone gebruikers
  zichtbaar is.
- De Bibliotheekpagina moet de lijst en beheeracties van de gekozen streamerplugin gebruiken via de kernproxy:
  `/api/plugin/{plugin}/items`, `/api/plugin/{plugin}/items/{id}`, `/api/plugin/{plugin}/herstellen` en
  `/api/plugin/{plugin}/test`. De bestaande ingebouwde bibliotheekroutes blijven beschikbaar tot de schermmigratie klaar is.
- De Plugins-instellingen moeten de pluginvelden uit het manifest laten zien; voor Plex hoort daar ook het koppelpunt bij.
  De lijst met plugins kan JellyStreamer, EmbyStreamer, KodiStreamer en later PlexStreamer aanbieden.
