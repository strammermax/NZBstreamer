# Plan van aanpak — NZBstreamer

Doel: NZB's live streamen via een headless server met losse clients (web, desktop, Jellyfin, Kodi, Plex).
GitHub gaat openbaar zodra er een werkende versie is. Geen code van Start (Loek) overnemen; alleen als inspiratie.

Wie: **C** = Claude (ontwerp, kern, review) · **X** = Codex (opdrachten in `docs/opdrachten/`) ·
**A** = Aider/Ollama (kleine klussen: extra tests, documentatie) · **E** = eigenaar (keuzes, testen, publiceren)

## Klaar
- [x] Opzet: .NET 10 Native AOT, NUnit, CI (Linux x64/arm64, Windows, Docker), lokale `build.ps1`
- [x] yEnc-decoder met CRC32, NNTP-verbinding + pool (SSL, inloggen, herstel), nep-newsserver voor tests
- [x] Pluginmanifest (`plugin.json`) en `/api/plugins`, `/api/health`
- [x] Docker-image en LXC-installatie (systemd)
- [x] Webclient (React): posters → detail → speler met nepdata; detailpagina zoals Start (sober)
- [x] Eisen instellingen: `docs/instellingen.md`

## Fase 1 — Werkende stream (eerste openbare versie)
| # | Taak | Wie | Hangt af van |
|---|---|---|---|
| 1.1 | ✔ NZB-parser (XML → bestanden/segmenten) | X | — (branch `codex/nzb-parser`) |
| 1.2 | ✔ Review en samenvoegen NZB-parser | C | 1.1 |
| 1.3 | ✔ Instellingen-opslag: `settings.json` + `secrets.json` (rechten 600) | C | — |
| 1.4 | ✔ Verbindingen: `GET/PUT /api/instellingen/verbindingen` + testknop-endpoint; aparte sync- en streampool | C | 1.3 |
| 1.5 | ✔ NzbStream: lezen met Range (seek) over segmenten, vooruit-lezen, cache | C | 1.2 |
| 1.6 | ✔ RAR-opslag (store, meerdelig) als stream uitpakken | Codex | 1.5 |
| 1.7 | ✔ `/api/stream/{id}` met HTTP Range | C | 1.5 |
| 1.8 | Extra tests (randgevallen parser, Range, pool) (bezig: aider/001) | A | 1.2, 1.7 |
| 1.9 | Webclient: Instellingen-scherm + NZB openen, bestanden tonen en speler op echte stream (bezig; opdracht 005) | X | 1.4, 1.7 |
| 1.10 | Testen met echte newsserver en NZB (bezig: verbinding, parser en RAR-headers werken met echte data; 73 volumes in 3,4 s; nog een streambare release afspelen) | E | 1.7 |
| 1.11 | ✔ (RAR5; RAR4-wachtwoord nog niet) RAR met wachtwoord streamen: RAR5 AES-256-CBC (sleutel via PBKDF2) en RAR4 AES-128, ontsleutelen tijdens lezen met doorspoelen (IV = vorig blok); wachtwoord uit NZB-metadata, spot of gebruiker | C | 1.6, 5.7 |
| 1.12 | Eerst downloaden, dan afspelen (gecomprimeerde RAR): downloaden + PAR2-controle/herstel + uitpakken naar tijdelijke map, voortgang via API, daarna afspelen; opruimen na kijken | C/X | 1.7 |

## Fase 2 — Spots zoeken
| # | Taak | Wie | Hangt af van |
|---|---|---|---|
| 2.1 | Spotnet-sync (headers/XOVER, spot-XML) | C | 1.4 |
| 2.2 | SQLite + FTS5 zoeken (snel, weinig geheugen) | C | 2.1 |
| 2.3 | API: lijst, zoeken, filters, detail, reacties | C | 2.2 |
| 2.4 | Webclient: nepdata vervangen door echte API | X | 2.3 |
| 2.5 | Posters/IMDb-gegevens ophalen (eigen API-sleutel gebruiker) | X | 2.3 |
| 2.6 | Blacklist + geblokkeerde afzenders, .exe verbergen | X | 2.3 |
| 2.7 | Documentatie API en installatie | A | 2.3 |

## Fase 3 — Clients en plugins
| # | Taak | Wie | Hangt af van |
|---|---|---|---|
| 3.1 | Plugin-SDK + `dotnet new`-sjabloon, instellingen via schema | C | 1.3 |
| 3.2 | Jellyfin-plugin (praat met de server-API) | C/X | 2.3 |
| 3.3 | Kodi-plugin | X | 2.3 |
| 3.4 | Plex (serverkant) | C | 2.3 |
| 3.5 | Desktop-client (optioneel ingebouwde server) | X | 2.4 |
| 3.6 | SABnzbd-koppeling en downloaden | A/X | 2.3 |
| 3.7 | Weergave-instellingen (categorieën, subfilters) | X | 2.4 |

## Fase 4 — Openbaar
| # | Taak | Wie |
|---|---|---|
| 4.1 | Licentie kiezen, README, bijdragegids | E/C |
| 4.2 | Controle: geen code/teksten van Start, geen geheimen in geschiedenis | C |
| 4.3 | Release-pipeline (AOT-binaries + Docker-image) | C |
| 4.4 | Repo openbaar zetten | E |

## Bewust niet
- Slaapstand op de server
- Bovenbalk-indeling/"Studio", bewegende effecten (sober houden)

## Functies uit onze eigen Start-plugins
Wat we in Start als plugin hebben gebouwd, komt terug in NZBstreamer. **Kern** = in de server zelf; **Plugin** = los
proces met `plugin.json`. Wie: zie legenda bovenaan. Nieuw geschreven, niet gekopieerd.

| # | Functie (Start-plugin) | NZBstreamer | Wie | Fase |
|---|---|---|---|---|
| 5.1 | Streamen + releasekeuze: max. resolutie, codec-voorkeur, max. grootte (MovieSeriesStreamer) | Kern | C | 1 |
| 5.2 | Webspeler: afspelen in pagina / pop-up / venster / tabblad, VLC of PotPlayer openen, FFmpeg-omzetting voor wat de browser niet kan (MovieSeriesWebSpeler) | Kern (server) + webclient | C/X | 1 |
| 5.3 | Bioscooptrailers tijdens voorbereiden/downloaden, met uitfaden naar de film (webspeler + Jellyfin) | Kern + clients | X | 3 |
| 5.4 | Streamingbibliotheek: films/series automatisch toevoegen, terugkijkperiode, `.strm` voor Jellyfin/Kodi/Emby | Plugin "bibliotheek" | C | 3 |
| 5.5 | Ontdubbelaar: één poster per film, versies kiezen (resolutie, grootte, afzender) | Kern (zoekindex) + webclient | C/X | 2 |
| 5.6 | Ondertitels: meegeleverd eerst, dan OpenSubtitles / Subdl / SubSource / Bazarr met aan/uit en prioriteit; talen; volgende aflevering vooraf; dvd VobSub → SRT (OCR) | Plugin "ondertitels" | X | 3 |
| 5.7 | Wachtwoorden: uit beschrijving halen + lijst vaak geziene wachtwoorden proberen bij uitpakken (PasswordGrabber) | Kern | C | 1 |
| 5.8 | Usenet-beschikbaarheid: steekproef of releases nog compleet zijn, kapotte vervangen, rustig 's nachts (UsenetControle) | Kern (taak) | C | 2 |
| 5.9 | Snelle yEnc (UsenetTurbo) | Kern — zit al in onze decoder | ✔ | – |
| 5.10 | Lezer voor PDF/CBR/CBZ (PdfCbrLezer) | Plugin "lezer" + webclient | A/X | 3 |
| 5.11 | Spot toevoegen/publiceren: NZB of bestanden, RAR/7z inpakken, PAR2, afbeelding, eigen postserver (SpotToevoegen) | Plugin "publiceren" | X | 3 |
| 5.12 | Pluginbeheer: ZIP toevoegen (install/upgrade/downgrade), verwijderen met behoud van instellingen, versleuteld exporteren/importeren | Kern | C | 3 |
| 5.13 | Plugin-updater: ondertekende releases, automatisch installeren optioneel | Kern | C | 3 |
| 5.14 | Plex: virtuele map (FUSE/WinFsp) met gewone videobestanden, exacte grootte meten (StartPlexStreamer) | Plugin "plex" | C | 3 |
| 5.15 | Jellyfin: zoeken vanuit Jellyfin, trailer-cache, dynamische intro, opslaan; later series en zoeken voor gewone gebruikers (StartJellyfinStreamer) | Plugin "jellyfin" | C/X | 3 |
| 5.16 | Te weinig schijfruimte: andere release van dezelfde film proberen | Kern | C | 2 |
| 5.17 | Series herkennen en dubbele series samenvoegen (tools) | Kern (zoekindex) | X | 2 |

## Werkafspraak (niet in elkaars vaarwater)
1. **Eén pusher: Claude.** Codex en Aider committen alleen lokaal op `main`, ze pushen niet. Claude bekijkt de
   commits, draait `pwsh build.ps1 -Snel` en pusht. Geen branches of PR's.
2. **Claimen vóór beginnen:** zet je naam in de kolom *Wie* en `(bezig)` achter de taak in dit PvA, en commit dat.
   Een taak met `(bezig)` van een ander laat je liggen.
3. **Eigen mappen per taak.** Een opdracht noemt de bestanden/mappen die erbij horen; daarbuiten alleen na overleg.
   Vaste verdeling: Claude = `src/` (server, Core) + review; Codex = `web/` en opdrachten uit `docs/opdrachten/`;
   Aider = `tests/` en `docs/` (aanvullingen, geen bestaande tests herschrijven); opdrachten in `docs/opdrachten/aider/`, starten met `pwsh aider.ps1 -Opdracht <bestand>`.
4. **Gedeelde contracten** (API-vormen, `typen.ts`, `plugin.json`) wijzigt alleen Claude, en eerst in de opdracht.
5. **Klein en vaak committen**, met een duidelijke boodschap. Vóór je begint: `git status` moet schoon zijn.
6. **Klaar = melden** ("opdracht 00X klaar, N tests groen"); Claude pusht en zet de taak in het PvA op klaar.
