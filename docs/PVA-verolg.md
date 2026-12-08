# Plan van aanpak — NZBstreamer

Doel: NZB's live streamen via een headless server met losse clients (web, desktop, Jellyfin, Kodi, Plex).
GitHub gaat openbaar zodra er een werkende versie is. Geen code van Start (Loek) overnemen; alleen als inspiratie.

Wie: **C** = Claude (ontwerp, kern, review) · **X** = Codex (opdrachten in `docs/opdrachten/`) ·
**A** = Aider/Ollama (kleine klussen: extra tests, documentatie) · **E** = eigenaar (keuzes, testen, publiceren)

## Stand 8 december 2026
| Onderdeel | Stand |
|---|---|
| Fase 1 streamen | Gebouwd, inclusief RAR4-wachtwoord en doorspoelen. Open: echte release van begin tot eind afspelen (1.10) door de eigenaar |
| Fase 2 spots | ✔ |
| Fase 3 clients en plugins | Serverplugins voor Jellyfin/Emby/Kodi/Plex en desktop-tray zijn gebouwd; echte mediaservers en Plex/FUSE zijn nog niet getest. |
| Fase 4 openbaar | Lokale release `2026.12.08.7` gebouwd en rookgetest; tag/release niet gemaakt. Eigenaar koos AGPL-3.0; LICENSE, compatibiliteitscontrole, bijdragegids, opruimen en openbaar zetten staan open. |
| Fase 8 must-haves | ✔ |
| Fase 9 opmaak | ✔ |
| Plugins (5.x) | Trailerplugin en webweergave (5.3) klaar; CBR-lezerplugin en webscherm (5.10) gedeeltelijk; PlexStreamer (5.14) gebouwd, hosttest open. Spot publiceren (5.11) valt buiten opdracht; updater (5.13) en Jellyfin-plugin (5.15) hebben voorstellen met open keuzes. Ondertitels zijn deels gebouwd; ingebedde sporen, Bazarr/login, volgende aflevering en VobSub-OCR staan open. |

**Eerst doen:** 1.10 (eigenaar). Dat is het doel van het project en is nog niet bevestigd.
Nog niet met echte diensten getest: SABnzbd, online ondertitels met eigen sleutel, TMDB/KinoCheck-trailers, Jellyfin, Emby, Kodi en Plex. Centrale blacklist is niet gebouwd.
Vóór openbaar maken: zie `docs/OVERDRACHT.md`, onderdeel 5.

## Voortgang opdracht 058 en vergeten punten — 8 december 2026

- 051, 057 en 056 zijn gebouwd en getest; 051-afleveringen, upgrades, automatisch downloaden en Telegram/e-mail zijn ook gebouwd.
- 053 trailerplugin en webspeler zijn klaar. Ingebedde/uitgepakte ondertitels en Bazarr/login blijven open. 055 levert tracks en audio; artiest-/duur-tags wachten op een gekozen metadatareader. 054 leest CBR; PDF/EPUB/CBZ blijven via de webclient.
- 059, 060 en 063 zijn grotendeels gebouwd. De opdrachten 059/063-verslagen noemen de nog ontbrekende MSI-installatiemodi en de Linux/LXC/Docker-praktijktests; er wordt niets op de Proxmox van de eigenaar geïnstalleerd.
- Lokale release `2026.12.08.7` is gebouwd vanaf `28ca8d1`: 10 plugin-ZIP's, Windows-zip, MSI, losse exe en Linux x64/arm64 tarballs. Lint (0 fouten), 29 webtests, webbuild, 464 servertests, uitgepakte zip, losse exe en browserrooktest slaagden. Geen tag of push.
- Overige blokkers: eigenaar kiest plugin-catalogusbron/handtekening en OCR-/metadata-afhankelijkheden; externe accounts/hosts zijn niet beschikbaar voor praktijktests. Steam heeft geen gekozen echte gegevensbron. De actieve schermen in `web/src/schermen` vragen een migratieplan voordat oude bestanden verwijderd kunnen worden.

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
| 2.4 | ✔ Webclient op de echte API (rest: oud nepdetailscherm `Detail.tsx` en `api/nep.ts` opruimen) | X | 2.3 |
| 2.5 | ✔ Posters en filminfo via TMDB; scherm klaar (Codex 021) | C/X | 2.3 |
| 2.6 | ✔ Blacklist + geblokkeerde afzenders, .exe verbergen (server ✔: `GET/POST /api/spots/geblokkeerd`, `DELETE …/{spotterId}`; NZB met .exe → 422 + verborgen; scherm ✔ Codex 015; centrale blacklist ✔ Codex 036) | X | 2.3 |
| 2.7 | ✔ Documentatie API en installatie (`docs/installatie.md`, `docs/api-spots.md`) | C | 2.3 |
| 2.8 | ✔ (server + scherm; terug-ophalen bij grotere periode ✔) Achtergrond: periode (dagen / alles = retentie), vooraf laden van afbeeldingen, beschrijvingen en reactieteksten (aan/uit), sync-interval — zoals Start "Pre-cache & Geschiedenis" | C/X | 2.1 |
| 2.9 | ✔ Wachtwoorden uit beschrijving + reacties ("Password: x") als kandidaat bij RAR-wachtwoord (5.7); NZB onthoudt zijn spot | C | 2.3, 1.11 |

## Fase 3 — Clients en plugins
| # | Taak | Wie | Hangt af van |
|---|---|---|---|
| 3.1 | ✔ Plugin-SDK + `dotnet new`-sjabloon, instellingen via schema (server ✔: schema + opslag, pluginbeheer (los proces, herstart, token), `/api/plugin/<id>/…`, SDK + voorbeeldplugin; sjabloon ✔ `templates/plugin`; scherm ✔ Codex 024) | C | 1.3 |
| 3.2 | Jellyfin-plugin (praat met de server-API) | C/X | 2.3 |
| 3.3 | Kodi-plugin | X | 2.3 |
| 3.4 | Plex (serverkant) | C | 2.3 |
| 3.5 | Desktop-client (optioneel ingebouwde server) | X | 2.4 |
| 3.6 | ✔ SABnzbd-koppeling en downloaden (fase 8) | X | 2.3 |
| 3.7 | ✔ Weergave-instellingen (categorieën, subfilters ✔ Codex 026) | X | 2.4 |
| 3.8 | ✔ (fase 9) **Mooimaken:** webclient op SmartAdmin-layout (Control Center-dashboard, kaartweergave zoals usercontact). Betaalde template: `HTML-template/` nooit in git, repo blijft privé tot licentiecheck (zie 4.2) | X | 2.4, werkende schermen |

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
| 5.1 | Streamen + releasekeuze (MovieSeriesStreamer) (server ✔: `GET/PUT /api/instellingen/release`, `GET /api/spots/beste?groep=`) | Kern: stream met Range, RAR, releasekeuze op max. resolutie, codec, grootte | Instellingen voor de voorkeuren ✔ (Codex 017) | C | 1 |
| 5.2 | Webspeler (MovieSeriesWebSpeler) | Kern: FFmpeg-omzetting naar MP4 (video kopiëren, geluid AAC) als de browser het niet kan | Speler in pagina/pop-up/venster/tabblad, VLC/PotPlayer; client klaar (Codex 020) | C/X | 1 |
| 5.3 | Bioscooptrailers tijdens voorbereiden | Plugin `trailer`: TMDB/KinoCheck, genre-/taalvoorkeur, cache en max. drie trailers | Webspeler toont trailer vanaf twee minuten resterende wachttijd en laat hem afmaken vóór de film | C/X ✔ | 3 |
| 5.4 | Streamingbibliotheek (server ✔: `.strm` in Films/Series, `/api/bibliotheek`, `/api/instellingen/bibliotheek`; automatische ronde en terugkijkperiode ✔) | Plugin "bibliotheek": automatisch toevoegen, terugkijkperiode, `.strm` voor Jellyfin/Kodi/Emby | Bibliotheekscherm, automatische opties en filter ✔ (Codex 023/025) | C/X | 3 |
| 5.5 | Ontdubbelaar (server ✔: `/api/spots?gegroepeerd=true`, `?groep=`) | Kern (zoekindex): releases van dezelfde film groeperen (titel+jaar) | Eén poster per film, versie kiezen (resolutie, grootte, afzender) ✔ (Codex 017) | C/X | 2 |
| 5.6 | Ondertitels | Losse .srt/.vtt en online plugin aanwezig. Nog open: MKV/MP4-tekstsporen, ondertitels na uitpakken, uitgebreide dienstvolgorde/login/Bazarr, volgende aflevering en VobSub-OCR | Speler kan losse en online ondertitels kiezen; samenvoegen van alle bronnen is nog open | X (+C contract) | 3 |
| 5.7 | Wachtwoorden (PasswordGrabber) (server ✔: wachtwoordboek, `/api/wachtwoorden`, `/api/instellingen/wachtwoorden`) | Kern: kandidaten in volgorde NZB → spottekst → zelfde afzender+soort → zelfde afzender → eigen lijst → vaakst gezien (max. instelbaar); tabel met tellingen; streamen probeert de hele lijst | Wachtwoordvraag als niets past; tabel bekijken; instellingen (aan/uit, aantal) ✔ (Codex 018) | C/X | 1 (NZB+tekst ✔), 2 (tabel) |
| 5.8 | ✔ Usenet-beschikbaarheid (server ✔: STAT-steekproef, nachtelijke controle, uitslagen/API; scherm klaar: Codex 022) | Kern (taak): steekproef op compleetheid, kapotte vervangen, 's nachts | Status, handmatige controle en alternatief | C/X | 2 |
| 5.9 | UsenetTurbo | Kern: snelle yEnc ✔; snelheidstest per aantal verbindingen | Knop "snelheidstest" bij Verbindingen | C/X ✔ (Codex 010) | 2 |
| 5.10 | Lezer PDF/CBR/CBZ (PdfCbrLezer) | Plugin `boekenlezer` inventariseert downloads en levert CBR-pagina's | Bestaande webclient leest PDF/EPUB/CBZ; CBR-pluginroute en leesscherm aanwezig | A/X gedeeltelijk | 3 |
| 5.11 | Spot publiceren (SpotToevoegen) | Niet gebouwd: publiceren naar Spotnet is buiten scope en vereist een uitdrukkelijk besluit van de eigenaar | Geen publicatiescherm | C/X — bewust niet | 3 |
| 5.12 | Pluginbeheer | Kern: ZIP installeren/up-/downgraden ✔, verwijderen met behoud van instellingen ✔, versleuteld export/import ✔ | Pluginscherm status/schema, installeren, verwijderen en export/import ✔ (Codex 024/027) | C/X | 3 |
| 5.13 | Plugin-updater | Alleen voorstel; ondertekening/rotatie en installatieplan beschreven; uitvoering wacht op open keuzes | Geen updater-scherm | C/X — voorstel | 3 |
| 5.14 | Plex (StartPlexStreamer) | `PlexStreamer` gebouwd; gebruikt FUSE op Linux en wordt apart getest op de doelhost | Status/instellingen aanwezig; geen echte Plex-hosttest | C/X gedeeltelijk | 3 |
| 5.15 | Jellyfin (StartJellyfinStreamer) | Alleen voorstel; serverplugin uit de 048-reeks bestaat voor Jellyfin-streaming, maar eigen Jellyfin-plugin met zoeken/trailers/intro/opslaan niet | Geen eigen Jellyfin-plugin-scherm | C/X — voorstel | 3 |
| 5.16 | Te weinig schijfruimte (server ✔: download → 507 met beste versie die past) | Kern: andere release van dezelfde film proberen | Melding met alternatief; client klaar (Codex 019) | C/X | 2 |
| 5.17 | Series herkennen/samenvoegen (server ✔: SxxEyy in groep) | Kern (zoekindex) | Serieweergave ✔ (Codex 017) | C/X | 2 |
| 5.18 | Pluginvoorbeeld + uitlegpagina's (_voorbeeld, uitleg.html) | Voorbeeldplugin + `plugin.json`-documentatie | Uitleg per instelling in de client | A | 3 |

## Nu bezig
| Opdracht | Wie | Werk |
|---|---|---|
| 042 | Codex | Opmaak aangepast; visuele controle met draaiende server op 1440px en 390px staat nog open |

## Recent afgerond
| Opdracht | Wie | Resultaat | Commit | Verificatie |
|---|---|---|---|---|
| 041 | Codex | Subfilters standaard ingeklapt met onthouden voorkeur, actieve chips, teller, wissen en gegroepeerde opties | `bab526d` | `pwsh build.ps1 -Snel`: 355 NUnit- en 145 webtests groen; productiebuild groen; lint met drie bestaande waarschuwingen |
| 040 | Codex | Trailerknop op spotdetail opent de YouTube-link in een nieuw tabblad; tests met en zonder trailer | lokaal | `pwsh build.ps1 -Snel`: 355 NUnit- en 142 webtests groen; productiebuild groen; lint met drie bestaande waarschuwingen |
| 039 | Codex | Centrale watchlist, ster op spotkaart/lijst/detail, combineerbaar bewaard-filter en lege-/foutstatus | `9526d0a` | `pwsh build.ps1 -Snel`: 355 NUnit- en 140 webtests groen; productiebuild groen; lint met drie bestaande waarschuwingen |
| 037 | Codex | Instellingen exporteren/importeren met wachtwoordbevestiging, overschrijfbevestiging, foutmelding en verversen van instellingenqueries | `26b19f9` | `pwsh build.ps1 -Snel`: 355 NUnit- en 137 webtests groen; productiebuild groen; lint met drie bestaande waarschuwingen |
| 036 | Codex | Centrale blacklist instellen, opslaan, handmatig bijwerken, status en server-/veld-fouten tonen | `ac148ed` | `pwsh build.ps1 -Snel`: 355 NUnit- en 134 webtests groen; productiebuild groen; lint met drie bestaande waarschuwingen |
| 035 | Codex | Zoekveldkeuze (alles/titel/spotter/jaar), sortering op datum/titel/omvang/afzender/cijfer, URL-herstel en paginaterugzetting | `0cb017f` | `pwsh build.ps1 -Snel`: 355 NUnit- en 132 webtests groen; productiebuild groen; lint met drie bestaande waarschuwingen |
| 033 | Codex | Duitse en onbekende ondertitels wijzigen de opgeslagen taalvoorkeur niet; selectie blijft actief voor de huidige weergave | `24e7c16` | Spelerstest: 27 geslaagd; `pwsh build.ps1 -Snel`: 355 NUnit- en 129 webtests groen, productiebuild groen |
| 038 | Codex | Bovenbalkacties desktop op één lijn en met linkermarge; Bibliotheek eigen sprite-icoon; mobiele statusuitslagen compact; spotdetailtitel op mobiel leesbaar afgebroken | `7a8ae85` | Start.cmd met bestaande spots; screenshots `docs/op038-desktop.png` en `docs/op038-mobiel.png`; `pwsh build.ps1 -Snel`: 355 NUnit- en 129 webtests groen, productiebuild groen; lint met drie bestaande waarschuwingen |
| 9.3 | Codex | SmartAdmin React-shell en Seed-stijlen geïntegreerd; routes en bestaande schermfuncties behouden | `300c10e` | `pwsh build.ps1 -Snel`: 353 server- en 128 webtests groen; lint en productiebuild groen |
| 9.1 | Codex | Start-knop-/navigatiemapping en positionering van zoekfilters en spotdetailacties | `8f790b8` | `pwsh build.ps1 -Snel`: 351 server- en 128 webtests groen; lint en productiebuild groen |
| 032 | Codex | Installeerbare PWA, service worker en mobiele navigatie | `ecb2e25` | `pwsh build.ps1 -Snel`: 351 server- en 128 webtests groen; lint en productiebuild groen |
| 034 | Codex | Fase-8 regressies opgelost; volledige build weer groen | `f505921` | `pwsh build.ps1 -Snel`: 335 server- en 125 webtests groen; lint en productiebuild groen |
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

## Fase 8 — Must-have-functies uit de Start-vergelijking

De 14 Moscow-M-functies uit `docs/funct-verschillend.md`, op volgorde van de tabel. Beoordeel per taak eerst de bestaande NZBstreamer-code; behoud wat al werkt en vul alleen vastgestelde functionele verschillen aan. Gebruik Start (`D:\Project\Start-plugin\Loek\Start_v26.11.30c`) als gedragsreferentie en schrijf eigen code. De onderdelen uit de detailinventaris blijven leidend voor bediening en fout-/laadstatussen. Community en posten vallen buiten scope; downloaden mag.

| # | Must-have | Wie/status | Bronnen in NZBstreamer | Referentie en acceptatie |
|---|---|---|---|---|
| 8.1 | Spots doorzoeken en bekijken | Codex — klaar (bestaande dekking nagezien) | `web/src/schermen/posters/Posters.tsx`, `web/src/schermen/detail/SpotDetail.tsx`, `web/src/onderdelen/route.ts` | Hoofdscherm, zoeken, openen van detail en routering nalopen. Bestaande zoek-, lijst-/kaart- en detailbediening behouden; alleen repareren als een beschreven stap ontbreekt. |
| 8.2 | Categorieën en subfilters | Codex — klaar | `web/src/schermen/posters/categorieen.ts`, `Zijbalk.tsx`, `Posters.tsx`, `weergaveInstellingen.ts`, `web/src/api/typen.ts`, `src/NZBstreamer.Core/Spotnet/SpotIndex.cs`, `docs/api-spots.md` | Gebaseerd op de categorie-/subcategorie-indeling uit Start en Spotnet-codes: filters voor beeld, series, boeken, erotiek, muziek, games en apps; datum, grootte, reacties en kwaliteit. Normale klik kiest één filter; Ctrl/Command combineert opties uit dezelfde groep (OF) en groepen samen (EN). Server past codefilters toe; niet-serverfilters tonen een benaderd totaal. Weergavevoorkeuren blijven bewaard. Webclient-typecheck en Core-build geslaagd; geen tests uitgevoerd. |
| 8.3 | Spots synchroniseren/verversen | Codex — klaar | `web/src/schermen/posters/Posters.tsx`, `web/src/schermen/status/ServerStatus.tsx`, `src/NZBstreamer.Core/Spotnet/SpotSync.cs` | De synchronisatie toont tijdens ophalen het aantal gevonden spots en de voortgang van het artikelnummer; na afronden wordt de lijst ververst en het resultaat getoond. Dubbele starts zijn geblokkeerd en start-/serverfouten zijn zichtbaar. Webclient-typecheck en Core-build geslaagd; geen tests uitgevoerd. |
| 8.4 | Download via SABnzbd | Codex — klaar | `src/NZBstreamer.Core/Downloaden/SabnzbdApi.cs`, `src/NZBstreamer.Server/Program.cs`, `web/src/schermen/nzb/NzbDetail.tsx`, `web/src/schermen/downloads/` | Echte SABnzbd-API voor NZB toevoegen, wachtrij ophalen/pauzeren/hervatten/verwijderen en een wachtrijpagina. Verbinding veilig configureerbaar; API-sleutel wordt alleen serverzijdig opgeslagen en nooit teruggestuurd. Webclient-typecheck en Server-build geslaagd; geen tests uitgevoerd. |
| 8.5 | NZB importeren en streamen | Codex — klaar | `web/src/schermen/nzb/NzbKnop.tsx`, `NzbDetail.tsx`, `web/src/schermen/speler/Speler.tsx`, `web/src/onderdelen/route.ts`, `web/src/api/client.ts` | Bestaande import, drag-and-drop, recente NZB’s, bestandenlijst, stream, downloadstatus en foutweergave nagekeken. Ontbrekend: per videobestand afspelen; detail biedt nu die keuze en geeft het bestand aan stream/MP4-stream door. Typecheck geslaagd; geen tests uitgevoerd. |
| 8.6 | Newsserver instellen en testen | Codex — klaar (bestaande dekking nagezien) | `web/src/schermen/instellingen/Instellingen.tsx` (`Formulier`, `Snelheidstest`), `web/src/api/verbindingen.ts`, `src/NZBstreamer.Server/Program.cs`, `src/NZBstreamer.Core/Instellingen/InstellingenOpslag.cs` | Host/poort/SSL/inlog, veilig wachtwoord opslaan/wijzigen/wissen, verbindingslimieten en retentie, veldvalidatie, testen met actuele formulierwaarden en resultaat/fout tonen zijn aanwezig. Snelheidstest en advies voor aantal verbindingen blijven behouden. Geen ontbrekend Must-have-gedrag gevonden; geen tests uitgevoerd. |
| 8.7 | Bijnaam en providerinstellingen | Codex — klaar | `web/src/schermen/instellingen/Instellingen.tsx`, `web/src/api/verbindingen.ts`, `src/NZBstreamer.Core/Instellingen/InstellingenOpslag.cs`, `src/NZBstreamer.Server/Program.cs`; inspiratie uit Start `Start.html` (NNTP_PRESETS) | Bijnaam is opgeslagen in `settings.json`, standaard Anoniem; providerkeuze vult host/poort en zet TLS aan. Alle 45 Start-presets zijn overgenomen, met handmatige invoer en bestaande velden behouden. Server valideert bijnaamlengte en oude API-clients behouden de huidige naam als ze het veld weglaten. Typecheck en Server-build geslaagd; geen tests uitgevoerd. |
| 8.8 | SABnzbd-koppeling instellen | Codex — klaar (punt apart gecontroleerd; code in 8.4) | `web/src/schermen/instellingen/Instellingen.tsx`, `src/NZBstreamer.Core/Instellingen/InstellingenOpslag.cs`, `src/NZBstreamer.Server/Program.cs` | SABnzbd-adres en afgeschermde API-sleutel instellen, verbinding testen, opgeslagen status tonen en sleutel wissen. API-sleutel staat in `secrets.json`, wordt niet teruggestuurd en foutmeldingen lekken de sleutel niet. Typecheck en Server-build geslaagd; geen tests uitgevoerd. |
| 8.9 | Spotbeschrijving bekijken | Codex — klaar | `web/src/schermen/detail/SpotDetail.tsx`, `web/src/schermen/detail/Detail.tsx` | Spotbeschrijving is volledig zichtbaar met witruimte en woordafbreking, lege/laad/foutstatus zijn aanwezig. Ontbrekend: veilige http(s)-links in spottekst klikbaar maken; links openen apart en tekst wordt niet als HTML uitgevoerd. Typecheck geslaagd; geen tests uitgevoerd. |
| 8.10 | Downloadmethode kiezen | Codex — klaar | `web/src/schermen/detail/SpotDetail.tsx`, `Detail.module.css`, `web/src/api/client.ts` | Spotdetail-menu biedt NZB-bestanden openen en, alleen als SABnzbd is ingesteld, de spot naar SABnzbd sturen. Bezig-, succes- en foutstatus zichtbaar; afspelen blijft een aparte bestaande actie. Typecheck geslaagd; geen tests uitgevoerd. |
| 8.11 | NZB-bestand downloaden | Codex — klaar | `src/NZBstreamer.Server/Program.cs` (`/api/nzb/{id}/bestand`), `NzbOpslag.LeesBytes`, `web/src/schermen/detail/SpotDetail.tsx`, `web/src/schermen/nzb/NzbDetail.tsx`, `web/src/api/client.ts` | Downloads de ongewijzigde volledige NZB met veilige serverbestandsnaam. Spotdetail haalt de NZB op en start daarna de download; bestaande NZB-detail biedt dezelfde download. Server-build en typecheck geslaagd; geen tests uitgevoerd. |
| 8.12 | Spot naar SABnzbd sturen | Codex — klaar (gebouwd in 8.10) | `web/src/schermen/detail/SpotDetail.tsx`, `/api/spots/{id}/nzb`, `/api/sabnzbd/nzb/{id}` | Spot wordt opgehaald, opgeslagen en echt naar de ingestelde SABnzbd-wachtrij gestuurd. Resultaat, wachtrijlink, foutstatus en niet-ingestelde koppeling zijn afgehandeld. Server-build en typecheck geslaagd; geen tests uitgevoerd. |
| 8.13 | Pluginbeheer (verplicht) | Codex — klaar | `web/src/schermen/plugins/Plugins.tsx`, `web/src/api/client.ts`, `src/NZBstreamer.Core/Plugins/PluginBeheer.cs`, `src/NZBstreamer.Server/Program.cs` | Bestaande veilige ZIP-validatie/installatie/upgrade, status, schema-instellingen, versleutelde export/import en verwijderbevestiging nagekeken. Ontbrekend: plugin aan/uit; nu afzonderlijk bedienbaar en persistent over serverherstarts. Verwijderen behoudt instellingen standaard en biedt expliciet wissen. Typecheck en Server-build geslaagd; geen tests uitgevoerd. |
| 8.14 | Films en series afspelen | Codex — klaar | `web/src/schermen/speler/Speler.tsx`, `spelerWeergave.ts`, NZB-detail en instellingen; inspiratie uit Start `movieserieswebspeler` | Volledige NZB-video afspelen in pagina/pop-up/venster/tabblad; browser-fullscreen en sneltoetsen, ondertitels uit release/online, streamen of eerst downloaden met voortgang/fouten, VLC/PotPlayer en bewaarde speler-/ondertitelvoorkeuren zijn aanwezig. Geselecteerd videobestand wordt ook naar externe spelers/kopieeradres doorgegeven. Start-specifieke bioscooptrailers en Downloaded-mapbeheer vallen buiten de Must-have-omschrijving. Typecheck geslaagd; geen tests uitgevoerd. |

## Fase 9 — Site-opmaak, Start-knopposities en SmartAdmin-onderzoek

Doel: eerst de bestaande NZBstreamer-knoppen en navigatie plaatsen waar gebruikers ze op Start verwachten; daarna een onderbouwd voorstel maken voor SmartAdmin. Dit is een aparte presentatielaagtaak: bestaande functies en API-gedrag blijven behouden. De SmartAdmin-template is door de eigenaar gekocht; controleer de meegeleverde licentievoorwaarden voor projectgebruik en distributie van build-assets.

**Eigenaar 2026-12-07:** fase 9 geldt voor desktop én mobiel; de mobiele eisen in 9.1, 9.3 en 9.4 doen gewoon mee.

| # | Taak | Wie | Afhankelijkheden | Uitvoering, bronnen en acceptatie |
|---|---|---|---|---|
| 9.1 | ✔ Knopposities en navigatie afgestemd op Start | Codex — klaar 2026-12-07 | Fase 8; huidige schermen beschikbaar | Start-referentie opgehaald en gemapt in `docs/opdrachten/091-start-layout-mapping.md`. Globale acties staan in de bovenbalk; categorieën links van de lijst; zoeken, filters en synchronisatiestatus bij de spotlijst; detailacties bij metadata; downloads en terugnavigatie bij de detailbediening. Geen API-gedrag gewijzigd. Desktop- en mobiele weergave gecontroleerd; 390px-menu behoudt aria-expanded en toetsenbordbediening. |
| 9.2 | SmartAdmin React-template analyseren en integratieplan maken | Claude (licentie/build), Codex (React-integratie) | 9.1 mapping | **Vervangen door besluit eigenaar 2026-12-07:** de licentie is gekocht en SmartAdmin-code mag direct gebruikt worden in het privéproject; voer 9.3 uit met benodigde onderdelen uit `HTML-template/React/React/TS/`. Templatebron blijft buiten Git; aankoopvoorwaarden vóór openbaar maken nalopen. |
| 9.3 | ✔ SmartAdmin-shell integreren | Codex — klaar 2026-12-07 | Besluit eigenaar 2026-12-07; 9.1 mapping | SmartAdmin Seed-SCSS, app-shellklassen en iconensprite geïntegreerd in de bestaande React-app. Routes, componenten, NZB-openen, status, speler, PWA en sneltoetshulp behouden; template-demo's en ongebruikte dependencies niet overgenomen. Responsive zijbalk en 44px-acties behouden. `docs/smartadmin-integratie.md`; `pwsh build.ps1 -Snel`: 353 NUnit- en 128 webtests groen, lint en productiebuild groen. |
| 9.4 | ✔ Visuele en interactiecontrole van alle routes | Codex — klaar 2026-12-07 | 9.3 | Alle negen routes gecontroleerd op 1440px en 390px; geen horizontale overflow. Mobiel menu met Enter geopend, aria-expanded gecontroleerd en routekeuze gesloten. Posterscreenshots: `docs/fase9-desktop.png` en `docs/fase9-mobiel.png`; route-uitkomsten en backend-beperking staan in `docs/fase9-controle.md`. Zonder actieve server tonen API-afhankelijke routes hun fout-/laadstatus; inhoudsinteracties op detail/NZB zijn daardoor niet live te bedienen. Webbuild geslaagd; 128 webtests geslaagd; lint geslaagd met drie bestaande waarschuwingen. |

**Besluit eigenaar 2026-12-07:** de licentie is gekocht; de SmartAdmin-code mag direct gebruikt worden. Neem de onderdelen
die nodig zijn uit `HTML-template/React/React/TS/` over naar `web/` (9.3, desktop en mobiel). Dit gaat boven de eerdere
licentievoorbehouden in 9.2 en 9.3. De map `HTML-template/` zelf blijft buiten git (staat in `.gitignore`) en de repo blijft
privé. Vóór openbaar maken (4.4) de aankoopvoorwaarden nog nakijken: in het pakket zit alleen een licentie voor de
lettertypen en pictogrammen, niet voor de template zelf.

De regel 3.8 uit `docs/pva.md` blijft context; fase 9 is de concrete opvolging voor de lokale React-template.

