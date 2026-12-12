# Wat nog moet gebeuren (stand 8 december 2026)

- [x] 074 punt 1: vergeten wijzigingen uit `D:\Project\nzbs-check` zijn al opgenomen in `main` (`c407189` en `f039ae9`); de werkmap zelf is ongemoeid gelaten. Zie `opdrachten/074-verslag.md`.

Samengesteld uit `PVA-verolg.md` en `funct-verschillend.md`. Die tweede loopt achter: onder meer SABnzbd, watchlist,
sorteren, zoekveldkeuze, centrale blacklist, export en trailerknop staan daar nog als ontbrekend, maar zijn gebouwd.

## MVP

Zie `mvp.md`: pakketten, platforms en wanneer de repo openbaar gaat.

## Eigenaar

- [ ] Een echte release van begin tot eind afspelen (PvA 1.10).
- [ ] Praktijktest: RAR4 met wachtwoord, SABnzbd, online ondertitels, TMDB, Plex, Jellyfin, Kodi.
- [ ] TMDB- en MDBList-sleutel invullen.
- [x] LICENSE met AGPL-3.0 toegevoegd voor oorspronkelijke servercode; SmartAdmin-uitzondering vermeld. TagLibSharp 2.3.0 (LGPL-2.1-only) goedgekeurd door de eigenaar (9 december) — geen bezwaar tegen AGPL-3.0. Openbaar maken blijft open.
- [x] 060: eerste-startimport ondersteunt test.json en versleutelde export met preview en pluginselectie. De releasemetadata/catalogus en ZIP-controlegetallen worden gebouwd; het GitHub-project is nu niet toegankelijk vanuit de wizard, en catalogushandtekening blijft leeg tot de eigenaar een sleutel kiest. Zie `opdrachten/060-verslag.md` en 072-verslag.

## Codex (server en plugins) — zie `opdrachten/058-nachtlijst.md`

- [x] 051 API-contract hersteld; wensenlijst, afleveringvolgen, upgrade, automatisch downloaden en Telegram/e-mail gebouwd.
- [x] 057 film- en seriepagina met cijfers.
- [x] 053 meer ondertitels; ingebouwde tekstsporen en ondertitels uit uitgepakte archieven zijn beschikbaar. Bazarr is nu een optionele pluginbron op basis van Bazarrs eigen movie/series/episode-API en de `/api/subtitles/contents`-route; er is geen gedeelde mediamap nodig.
- [x] 066: TagLibSharp 2.3.0 leest titel, artiest, album, jaar en duur met HTTP-bereikaanvragen; onleesbare bestanden vallen terug op de bestandsnaam. Getest en Windows AOT-gepubliceerd.
- [x] 054 CBR-plugin en scherm zijn aanwezig; serverdownload `alles=true` levert EPUB, CBZ en M4B als downloadbare bestanden met Range-ondersteuning. Routegedrag staat onder `Alles_BiedtEpubCbzEnAudioboekAlsBestandenMetRangeAan`.
- [x] 056 API-beschrijving (Swagger), AOT-routes gecontroleerd.
- [x] Voorstellen voor plugin-updater (5.13) en zoeken op acteur staan in docs; uitvoering wacht op open keuzes.

## Claude (webclient, controle, uitrol)

- [x] RAR4 met wachtwoord streamen (412 tests groen).
- [x] 051 en 057 API's gecontroleerd met tests; server en schermen bijgewerkt.
- [x] Schermen bij 053, 054 en 055: trailers, CBR-lezer en muziektracks zijn aanwezig; ondertitelbronnen (053, incl. Bazarr) en muziekmetadata (066, TagLibSharp) zijn inmiddels ook gebouwd, zie regels hierboven.
- [x] Browsermelding bij een gevonden wens (browserpolling zolang de webclient open is).
- [x] `PVA-verolg.md` en `funct-verschillend.md` bijgewerkt op 8 december.

- [x] Wizard bij de eerste keer, als webversie en consoleversie (LXC-script): `opdrachten/060-eerste-keer-wizard.md`. Providerkeuzelijst en catalogusbron/ondertekening blijven open.
- [x] Schakelaars "Nieuwe spots"/"Gevonden wensen" werken: uitzetten slaat direct op; inschakelen vraagt toestemming rechtstreeks vanuit de klik-handler.
- [ ] Titelpagina "Cast en regie" (`CastEnMeer.tsx`?): layout/plaatsing klopt niet, zie screenshot van de eigenaar (8 december) — nader te bekijken wat er precies mis is.
- [x] Detailpagina-poster versleepbaar; alle ComponentCard-panelen versleepbaar en per scherm onthouden.
- [x] Detailpagina: lege posterfooter verborgen zodat poster en Reacties aansluiten.
- [ ] Uitzoeken waarom `ComponentCard()` in de kennisgraaf (graphify, 12 december) zoveel ongerelateerde delen van het systeem verbindt (Aider-start, CI-pipeline, RAR-stream, opdracht 071/072) — hoge betweenness-centraliteit (0,193), mogelijk een te generieke/overbelaste component die opsplitsing verdient.


- [ ] Bug (lijkt incidenteel): detailpagina van een Boeken-spot toonde bij tabblad "Boeken" soms de melding "De NZB kon niet worden opgehaald.", bij een volgende keer werkte het gewoon (zelfde spot "Computer Idee - 2026 alle HQ-versies", 8 december) — uitzoeken waarom het soms faalt.
- [x] Bovenbalkicoon forceert "Verversen & Nieuwe spots ophalen".
- [x] Usenet-volledigheidsregel op de detailpagina is instelbaar en standaard uit.
- [x] Paneelknoppen zijn instelbaar: minimaliseren standaard aan, schermvullend standaard uit.
- [x] Transparantie van het spelerlaadscherm is instelbaar.
- [x] Ontbrekende-bibliotheekmelding is een sluitbare popover naast de actieknoppen.
- [x] Zeven project-eigen thema-varianten toegevoegd; bestaande thema's en lichte/donkere modus behouden.
- [x] Servermap kan vrij worden ingevoerd of via de servermapkiezer worden gekozen.
- [x] Centrale blacklist heeft het gevraagde standaardadres en ververst bij serverstart en dagelijks.
- [x] Film-/serieomschrijving staat in de spotlijst zonder extra TMDB-aanroep per spot.
- [x] Logo heeft meer ruimte tussen afspeelicoon en tekst.
- [x] Eerste-keer-wizard heeft een eigen restyling en subtiele achtergrondanimatie.
- [x] Browserrooktest doorloopt de eerste-startwizard en bereikt een testspot in de speler; echte videostream blijft praktijktest.

## Vergeten (gevonden bij het nalopen van `funct-verschillend.md`)

Gecontroleerd door in de code te zoeken, niet door te klikken; controleer eerst of het echt ontbreekt.

- [ ] 074 punt 2: optioneel `.exe`-bijlagenfilter voor de spotlijst; betrouwbare classificatie vraagt het ophalen van elke NZB en het filterontwerp moet daarom nog worden bepaald. Zie `opdrachten/074-verslag.md`.
- [x] 074 punt 3: muzieknummer heeft een eigen voorbeeldfragment van 30 seconden; stopt automatisch. Zie `opdrachten/074-verslag.md`.

- [x] Favoriete spotters: markeren en filteren op sleutel-id; voorkeur staat lokaal in de browser.
- [x] 065: Steam Web API/AppID-matching, Storefront-score en screenshots; sleutel per account opgeslagen en alleen de eigenaar kan de ingestelde status zien; resultaten per AppID gecachet en handmatige AppID-correctie beschikbaar.
- [x] Filteren op minimale score (bestond al) en op beginletter (spotlijst en API).
- [x] Bladeren door spots met Page Up/Down.
- [x] Browsermeldingen voor nieuwe spots en gevonden wensen, met toestemmingsschakelaars en testknop (meldingen lopen zolang de webclient open is).
- [x] Instellen welke downloadknoppen zichtbaar zijn (DDL, SABnzbd, NZB; bestond al in Weergave).
- [x] Posterzoom bij aanwijzen en label “Nieuw” voor spots van het afgelopen etmaal.
- [x] Vensterformaat van speler en lezer instelbaar in Instellingen → Speler (50–100%).
- [x] Usenet-controle: instelbaar aantal gelijktijdige steekproefcontroles overdag en 's nachts (01:00–07:00).
- [x] Windows-tray: optie voor automatisch starten bij aanmelden en snelkoppelingen op bureaublad en Start-menu (standaard uit).
- [x] Oude schermen uit `web/src/schermen` zijn naar passende `views`-mappen verplaatst; de ongebruikte Posters-pagina is verwijderd. `views/oud` houdt tijdelijk bestaande routes in stand. Migratieverslag: `docs/web-schermen-migratieplan.md`.

## Later

- [x] Rest van 051: meldingen via Telegram of e-mail, wensen automatisch downloaden, betere versie ophalen en afleveringen volgen.
- [x] PlexStreamer: vereiste libfuse/WinFsp en Plex-voorwaarden staan in het verslag; echte host en exacte distributiepakketten moeten nog worden gecontroleerd.
- [x] Belmenu: tabblad "Agenda" vervangen door "Spots" met de nieuwste spots.
- [x] 067: het gedeelde downloadoverzicht is serverzijdig en in de navigatie beperkt tot beheerders; eigen downloadroutes blijven bereikbaar.
- [x] Bibliotheekpagina voor streamerplugins: items tonen, streamadressen herstellen, verbinding testen en items verwijderen.
- [x] Persoonlijke filterprofielen zijn gebouwd. Batch-download, ranglijst, categorievolgorde, thema's en meertaligheid blijven buiten scope.
- [x] Database/cache wissen vanuit de webclient (beheerder, bevestiging).
- [ ] Eigen plugin in Jellyfin (zoeken, trailers; PvA 5.15), desktop-client (3.5). Patroon bestaat al voor Start: losse pluginrepo `strammermax/StartJellyfinStreamer` (private) + distributiemanifest `strammermax/jellyfin-plugins` (public). Voor NZBstreamer komt er een **nieuwe, aparte repo `JellyfinNZBReciever`** (gebaseerd op/omgebouwd uit `StartJellyfinStreamer`, niet die repo zelf hernoemen), met eigen README enz., gekoppeld aan dezelfde of een eigen manifest-repo — niet in de NZBstreamer-monorepo zelf. **Niet API-compatibel**: `StartJellyfinStreamer` praat met Start's eigen Python-API (`/api/video/zoek`, `/api/video/toevoegen`, `/api/video/serie_toevoegen`, `/api/poster`, `/api/video/eigen`) en werkt via `.strm`-bestanden + Jellyfin-bibliotheekscan; NZBstreamer heeft een heel ander model (`/api/spots`, directe RAR/NZB-streaming, geen `.strm`). Het Jellyfin-pluginskelet (SDK-gebruik, instellingenscherm, buildscripts) is herbruikbaar, maar de hele laag die de backend aanspreekt moet herschreven worden tegen NZBstreamer's eigen API. Zodra `JellyfinNZBReciever` werkt, mag `StartJellyfinStreamer` weg (archiveren, zie de regel hieronder over alle Start-repo's).
- [x] Voorstel voor VobSub-OCR staat in `docs/voorstel-vobsub-en-jellyfinplugin.md`; bouwen wacht op OCR-engine, talen en licentie-keuzes.
- [x] Spot publiceren en reacties plaatsen — besloten: nee, buiten scope (8 december). Niet bouwen.

## Release-pijplijn

Bestaat al in `.github/workflows/release.yml` (nog nooit met een versietag geprobeerd): pakket met server en webclient
voor Linux x64/arm64 en Windows (zip), de plugins als losse ZIP's, en een Docker-image met server en webclient.

- [x] Docker: server + client lokaal als Linux/amd64-image gebouwd en gestart; `/api/health`, webclient en hulpprogramma's gecontroleerd. De localhost-poortbinding met `TrustLoopbackProxy=true` werkt; een vreemde Host-header blijft 403.
- [x] Docker: serverimage lokaal als Linux/amd64-image gebouwd en gestart; `/api/health` en hulpprogramma's gecontroleerd, vreemde Host-header blijft 403.
- [x] LXC-hostscript `deploy/lxc/NZBstreamer-lxc.sh` maakt een container en start de installatie vanuit lokale Linux-buildbestanden; keuze voor server, client of allebei is beschikbaar.
- [ ] LXC echt uitproberen op de Proxmox-hosts van de eigenaar (192.168.1.97/.98/.99, alle drie bereikbaar via de webinterface, getest 8 december). `deploy/lxc/install.sh` + `deploy/lxc/nzbstreamer.service` bestaan al (opdracht 063) maar zijn nog nooit op een echte LXC gedraaid. Host-script `deploy/lxc/NZBstreamer-lxc.sh` maakt de container met `pct create`, kopieert de gekozen componenten erin en start de installatie. Eigenaar wil het script later ook indienen bij community-scripts.org/scripts (ProxmoxVE Community Scripts) — dus qua vorm/stijl op hun bestaande scripts aansluiten.
- [ ] Per plugin (losse ZIP's zitten in workflowartefacten/release; eigen versies en releases blijven open).
- [ ] Linux: server (x64/arm64 workflow aanwezig; echte tagrun en hosttest nodig). Alleen Docker Linux/amd64 getest; geen aparte Linux-host of arm64.
- [ ] Linux: alleen de webclient, op een andere machine dan de server (archive bestaat; reverse-proxyconfiguratie naar instelbaar serveradres en Range/aanmelden nog afmaken en testen).
- [x] 068: eigen SVG/ICO en favicon gebouwd, icoon aan desktop, server en MSI-snelkoppeling gekoppeld; WiX compileert. MSI-wizard werkt end-to-end (installatietype, gebruikersmodus, opstartkeuzes); plugins-stap is op verzoek van de eigenaar uit de wizard gehaald (die keuze hoort bij de app's eigen first-run wizard). Zie `opdrachten/068-msi-wizard-en-icoon.md` en de UI-fix van 9 december (commit `8905346`).
- [x] MSI-wizard werkt nu end-to-end (commit `8905346`): 1603/CLR-fix, `UIRef` naar de eigen UI toegevoegd (dialogen werden nooit gelinkt), snelkoppelingen geven `--Data` mee (data-map stond anders in `Program Files`, geen schrijfrechten), ACL van de data-map is modus-afhankelijk, en de Plugins-stap is uit de wizard gehaald (die keuze hoort bij de eigen first-run wizard van de app). Getest met een echte installatie tot en met "NZBstreamer nu openen".
- [ ] NZBstreamer.Desktop opent de webclient nu in de standaardbrowser (`Process.Start` met `UseShellExecute`); eigenaar wil liever een echte exe met ingebouwde WebView2 (één appvenster, geen aparte browsertab).

- [x] Webtests aanwezig en automatisch uitgevoerd: 30 tests; CI en `release.yml` draaiden ze al, en `release.ps1` is hierop bijgewerkt.
- [x] `release.yml` draait tests en webbuild vóór het uitbrengen; handmatige artefacten verlopen na één dag en tagruns ruimen interne artefacten op. Doelomgeving en echte tagrun blijven te controleren (opdracht 061).

## Vóór openbaar maken

- [ ] Openbaarmakingsvoorbereiding: SmartAdmin-/afhankelijkhedenlicenties juridisch nalopen en repository opruimen. LICENSE en CONTRIBUTING.md zijn toegevoegd.
- [ ] Privé-e-mailadres uit de commitgeschiedenis.
- [ ] Release-pijplijn proberen met een versietag.
- [ ] Als allerlaatste: alle Start-repo's (`Start`, `StartJellyfinStreamer`, `start-lxc`, `START-NZB-Private`, en verwante) op GitHub archiveren, zodra NZBstreamer het overneemt en Start niet meer nodig is.
- [x] 060 importoptie in eerste wizardstap: versleutelde export/test.json met preview, selecteerbare plugininstellingen en bijbehorende plugin-ZIP uploads; releasemanifest bevat SHA-256 en lege sleutel-/handtekeningvelden tot eigenaarskeuze.
