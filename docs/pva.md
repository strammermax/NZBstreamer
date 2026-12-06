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
| 1.8 | ✔ Extra tests (randgevallen parser, Range, pool) | C | 1.2, 1.7 |
| 1.9 | Webclient: Instellingen-scherm + NZB openen, bestanden tonen en speler op echte stream ✔ | X | 1.4, 1.7 |
| 1.10 | Testen met echte newsserver en NZB (bezig: verbinding, parser en RAR-headers werken met echte data; 73 volumes in 3,4 s; nog een streambare release afspelen) | E | 1.7 |
| 1.11 | ✔ (RAR5; RAR4-wachtwoord nog niet: eerst testarchieven met rar.exe 6.x nodig, tot dan via downloaden) RAR met wachtwoord streamen: RAR5 AES-256-CBC (sleutel via PBKDF2) en RAR4 AES-128, ontsleutelen tijdens lezen met doorspoelen (IV = vorig blok); wachtwoord uit NZB-metadata, spot of gebruiker | C | 1.6, 5.7 |
| 1.12 | ✔ Eerst downloaden, dan afspelen (gecomprimeerde RAR): downloaden + PAR2-controle/herstel + uitpakken naar tijdelijke map, voortgang via API, daarna afspelen; opruimen na kijken | C/X | 1.7 |

## Fase 2 — Spots zoeken
| # | Taak | Wie | Hangt af van |
|---|---|---|---|
| 2.1 | ✔ (koppen, handtekening, DISPOSE; spot-XML/reacties/reports volgen bij detail) Spotnet-sync (headers/XOVER, spot-XML, RSA-handtekening controleren, categorieën, reacties, reports). Spotweb (BSD-3) als referentie: `Services_Format_Parsing/Util`, `Services_Signing`, `SpotCategories`, `Services_Retriever_*` — logica nieuw in C# schrijven, bron noemen in THIRD-PARTY.md | C | 1.4 |
| 2.2 | ✔ SQLite + FTS5 zoeken (snel, weinig geheugen) | C | 2.1 |
| 2.3 | ✔ API: lijst, zoeken, filters, detail, reacties | C | 2.2 |
| 2.4 | Webclient: nepdata vervangen door echte API | X (bezig: codex 016) | 2.3 |
| 2.5 | ✔ Posters en filminfo via TMDB; scherm klaar (Codex 021) | C/X | 2.3 |
| 2.6 | Blacklist + geblokkeerde afzenders, .exe verbergen (server ✔: `GET/POST /api/spots/geblokkeerd`, `DELETE …/{spotterId}`; NZB met .exe → 422 + verborgen; scherm: bezig: Codex 015) | X | 2.3 |
| 2.7 | ✔ Documentatie API en installatie (`docs/installatie.md`, `docs/api-spots.md`) | C | 2.3 |
| 2.8 | ✔ (server + scherm; terug-ophalen bij grotere periode ✔) Achtergrond: periode (dagen / alles = retentie), vooraf laden van afbeeldingen, beschrijvingen en reactieteksten (aan/uit), sync-interval — zoals Start "Pre-cache & Geschiedenis" | C/X | 2.1 |
| 2.9 | ✔ Wachtwoorden uit beschrijving + reacties ("Password: x") als kandidaat bij RAR-wachtwoord (5.7); NZB onthoudt zijn spot | C | 2.3, 1.11 |

## Fase 3 — Clients en plugins
| # | Taak | Wie | Hangt af van |
|---|---|---|---|
| 3.1 | Plugin-SDK + `dotnet new`-sjabloon, instellingen via schema (server ✔: schema + opslag, pluginbeheer (los proces, herstart, token), `/api/plugin/<id>/…`, SDK + voorbeeldplugin; sjabloon volgt; scherm klaar: Codex 024) | C | 1.3 |
| 3.2 | Jellyfin-plugin (praat met de server-API) | C/X | 2.3 |
| 3.3 | Kodi-plugin | X | 2.3 |
| 3.4 | Plex (serverkant) | C | 2.3 |
| 3.5 | Desktop-client (optioneel ingebouwde server) | X | 2.4 |
| 3.6 | SABnzbd-koppeling en downloaden | A/X | 2.3 |
| 3.7 | Weergave-instellingen (categorieën, subfilters ✔ Codex 026) | X | 2.4 |
| 3.8 | **Mooimaken (to do, pas als alles werkt):** webclient op SmartAdmin-layout (Control Center-dashboard, kaartweergave zoals usercontact). Betaalde template: `HTML-template/` nooit in git, repo blijft privé tot licentiecheck (zie 4.2) | X | 2.4, werkende schermen |

## Fase 4 — Openbaar
| # | Taak | Wie |
|---|---|---|
| 4.1 | Licentie kiezen, README, bijdragegids | E/C |
| 4.2 | Controle: geen code/teksten van Start, geen geheimen in geschiedenis (2026-12-06 ✔: geen geheimen, IP's, Python of Start-code in de geschiedenis; Spotweb-attributie aanwezig. Vóór 4.4 nog: commit-auteur toont een privé-e-mailadres → noreply-adres of herschrijven, en SmartAdmin-licentie) | C |
| 4.3 | Release-pipeline (AOT-binaries + Docker-image) (✔ server levert webclient mee; Docker met 7z/par2/ffmpeg; `release.yml` op tag v*: pakketten per platform + GHCR-image) | C |
| 4.4 | Repo openbaar zetten | E |

## Bewust niet
- Slaapstand op de server
- Bovenbalk-indeling/"Studio", bewegende effecten (sober houden)

## Functies uit onze eigen Start-plugins
Alle Start-plugins komen terug in NZBstreamer. Per functie: wat de **server** doet (Kern = in de server zelf,
Plugin = los proces met `plugin.json`) en wat de **client** doet (webclient; Jellyfin/Plex zijn zelf de client).
Regel: rekenwerk, Usenet, opslag en geheimen op de server; tonen en kiezen in de client. Nieuw geschreven, niet gekopieerd.

| # | Functie (Start-plugin) | Server | Client | Wie | Fase |
|---|---|---|---|---|---|
| 5.1 | Streamen + releasekeuze (MovieSeriesStreamer) (server ✔: `GET/PUT /api/instellingen/release`, `GET /api/spots/beste?groep=`) | Kern: stream met Range, RAR, releasekeuze op max. resolutie, codec, grootte | Instellingen voor de voorkeuren (bezig: Codex 017) | C | 1 |
| 5.2 | Webspeler (MovieSeriesWebSpeler) | Kern: FFmpeg-omzetting naar MP4 (video kopiëren, geluid AAC) als de browser het niet kan | Speler in pagina/pop-up/venster/tabblad, VLC/PotPlayer; client klaar (Codex 020) | C/X | 1 |
| 5.3 | Bioscooptrailers tijdens voorbereiden | Kern: trailer-cache | Trailer tonen, uitfaden naar de film | C/X | 3 |
| 5.4 | Streamingbibliotheek (server ✔: `.strm` in Films/Series, `/api/bibliotheek`, `/api/instellingen/bibliotheek`; automatische ronde en terugkijkperiode ✔) | Plugin "bibliotheek": automatisch toevoegen, terugkijkperiode, `.strm` voor Jellyfin/Kodi/Emby | Bibliotheekscherm, automatische opties en filter ✔ (Codex 023/025) | C/X | 3 |
| 5.5 | Ontdubbelaar (server ✔: `/api/spots?gegroepeerd=true`, `?groep=`) | Kern (zoekindex): releases van dezelfde film groeperen (titel+jaar) | Eén poster per film, versie kiezen (resolutie, grootte, afzender; bezig: Codex 017) | C/X | 2 |
| 5.6 | Ondertitels | Kern: losse .srt/.vtt uit de release als WebVTT ✔. Plugin "ondertitels": OpenSubtitles, Subdl en SubSource; Bazarr niet passend bij streamen; cache + "niets gevonden" 12 u, volgende aflevering vooraf, VobSub → SRT (OCR); API-sleutels alleen hier | Ondertitels uit release ✔ (Codex 028); online zoeken ✔ (Codex 029); diensten aan/uit en prioriteit volgen | X (+C contract) | 3 |
| 5.7 | Wachtwoorden (PasswordGrabber) (server ✔: wachtwoordboek, `/api/wachtwoorden`, `/api/instellingen/wachtwoorden`) | Kern: kandidaten in volgorde NZB → spottekst → zelfde afzender+soort → zelfde afzender → eigen lijst → vaakst gezien (max. instelbaar); tabel met tellingen; streamen probeert de hele lijst | Wachtwoordvraag als niets past; tabel bekijken; instellingen (aan/uit, aantal; bezig: Codex 018) | C/X | 1 (NZB+tekst ✔), 2 (tabel) |
| 5.8 | ✔ Usenet-beschikbaarheid (server ✔: STAT-steekproef, nachtelijke controle, uitslagen/API; scherm klaar: Codex 022) | Kern (taak): steekproef op compleetheid, kapotte vervangen, 's nachts | Status, handmatige controle en alternatief | C/X | 2 |
| 5.9 | UsenetTurbo | Kern: snelle yEnc ✔; snelheidstest per aantal verbindingen | Knop "snelheidstest" bij Verbindingen | C/X (bezig: codex 010) | 2 |
| 5.10 | Lezer PDF/CBR/CBZ (PdfCbrLezer) | Plugin "lezer": pagina's als afbeelding leveren | Lezerscherm | A/X | 3 |
| 5.11 | Spot publiceren (SpotToevoegen) | Plugin "publiceren": RAR/7z, PAR2, posten via eigen postserver; geheimen alleen hier | Formulier (NZB of bestanden, categorie, afbeelding) | C/X | 3 |
| 5.12 | Pluginbeheer | Kern: ZIP installeren/up-/downgraden ✔, verwijderen met behoud van instellingen ✔, versleuteld export/import ✔ | Pluginscherm status/schema, installeren, verwijderen en export/import ✔ (Codex 024/027) | C/X | 3 |
| 5.13 | Plugin-updater | Kern: ondertekende releases controleren en installeren | Melding + knop "bijwerken", auto aan/uit | C/X | 3 |
| 5.14 | Plex (StartPlexStreamer) | Plugin "plex": virtuele map (FUSE/WinFsp), exacte grootte meten | Status + instellingen; Plex is de speler | C | 3 |
| 5.15 | Jellyfin (StartJellyfinStreamer) | Plugin "jellyfin" (server-API) | Jellyfin-plugin (C#): zoeken, trailers, intro, opslaan | C | 3 |
| 5.16 | Te weinig schijfruimte (server ✔: download → 507 met beste versie die past) | Kern: andere release van dezelfde film proberen | Melding met alternatief; client klaar (Codex 019) | C/X | 2 |
| 5.17 | Series herkennen/samenvoegen (server ✔: SxxEyy in groep) | Kern (zoekindex) | Serieweergave (bezig: Codex 017) | C/X | 2 |
| 5.18 | Pluginvoorbeeld + uitlegpagina's (_voorbeeld, uitleg.html) | Voorbeeldplugin + `plugin.json`-documentatie | Uitleg per instelling in de client | A | 3 |

## Nu bezig
| Opdracht | Wie | Werk |
|---|---|---|
| 032 | Codex (bezig) | PWA-manifest, serviceworker en mobiele lijst-/posterweergave |

## Recent afgerond
| Opdracht | Wie | Resultaat | Commit | Verificatie |
|---|---|---|---|---|
| 031 | Codex | Dashboard met vijf onafhankelijke statuskaarten en synchronisatieknop | `41ecb21` | `pwsh build.ps1 -Snel`: 335 server- en 125 webtests groen; lint en productiebuild groen |
| 030 | Codex | Speler- en posterlijst-sneltoetsen, hulpscherm, focusbeheer voor dialogen en zichtbare focusrand | `9299d1e` | `pwsh build.ps1 -Snel`: 335 server- en 122 webtests groen; lint en productiebuild groen |
| 029 | Codex | Online ondertitels zoeken met film-/seriecontext en moviehash; resultaten/badges, selectie en foutmeldingen | `34af69f` | `pwsh build.ps1 -Snel`: 335 server- en 116 webtests groen; lint en productiebuild groen |
| 028 | Codex | Release-ondertitels, selectie in de speler en onthouden van taalvoorkeur | `abed9bc` | `pwsh build.ps1 -Snel`: 331 server- en 109 webtests groen |
| 027 | Codex | Plugin installeren/upgraden/terugzetten, verwijderen met bevestiging, versleutelde export/import | `5277597` | `pwsh build.ps1 -Snel`: 331 server- en 104 webtests groen |
| 026 | Codex | Weergavevoorkeuren, categorie- en subcategoriefilters, lijst/kaarten, paging en kaartvelden | `05adb12` | `pwsh build.ps1 -Snel`: 331 server- en 98 webtests groen |
| 025 | Codex | Automatische bibliotheekinstellingen en filter voor automatisch/zelf toegevoegd | `2eab7f2` | `pwsh build.ps1 -Snel`: 315 server- en 91 webtests groen |
| 024 | Codex | Pluginstatus en schemaformulier met veilige geheime velden | `69c7860` | `pwsh build.ps1 -Snel`: 314 server- en 88 webtests groen |
| 023 | Codex | Streamingbibliotheek: instellingen, toevoegen/verwijderen vanaf spot en NZB, overzichtsscherm | `f4d0a39` | `pwsh build.ps1 -Snel`: 310 server- en 86 webtests groen |
| 019 | Codex | Ruimtegebrek met kleinere versie, alternatief starten | `a8b2408` | 258 server- en 62 webtests groen |
| 020 | Codex | Spelerweergave en externe spelers | `bd904cd` | `pwsh build.ps1 -Snel`: 279 server- en 67 webtests groen |
| 021 | Codex | TMDB-instellingen, posters en detailmetadata/IMDb | `57937ee` | `pwsh build.ps1 -Snel`: 295 server- en 75 webtests groen |
| 022 | Codex | Beschikbaarheidschip, nu controleren, alternatief, instellingen en overzicht | `2ee6313` | `pwsh build.ps1 -Snel`: 306 server- en 81 webtests groen |

## Werkafspraak (niet in elkaars vaarwater)
1. **Eén pusher: Claude.** Codex commit alleen lokaal op `main` en pusht niet. Claude bekijkt de
   commits, draait `pwsh build.ps1 -Snel` en pusht. Geen branches of PR's.
2. **Claimen vóór beginnen:** zet je naam in de kolom *Wie* en `(bezig)` achter de taak in dit PvA, en commit dat.
   Een taak met `(bezig)` van een ander laat je liggen.
3. **Eigen mappen per taak.** Een opdracht noemt de bestanden/mappen die erbij horen; daarbuiten alleen na overleg.
   Vaste verdeling: Claude = `src/` (server, Core), `tests/`, `docs/` + review; Codex = `web/` en opdrachten uit `docs/opdrachten/`.
   Aider (de PC) doet sinds 6 dec 2026 niet meer mee; de opdrachten in `docs/opdrachten/aider/` zijn vervallen (Claude doet ze).
4. **Gedeelde contracten** (API-vormen, `typen.ts`, `plugin.json`) wijzigt alleen Claude, en eerst in de opdracht.
5. **Klein en vaak committen**, met een duidelijke boodschap. Vóór je begint: `git status` moet schoon zijn.
6. **Klaar = melden** ("opdracht 00X klaar, N tests groen"); Claude pusht en zet de taak in het PvA op klaar.
7. **Server en build parallel:** een tweede server kan op een andere poort draaien (bijv. `8101`), maar een andere poort voorkomt geen DLL-vergrendeling door een draaiende server. Voor `pwsh build.ps1 -Snel` moet die server stoppen, of moet de build aparte uitvoermappen gebruiken.
