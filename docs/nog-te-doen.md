# Wat nog moet gebeuren (stand 8 december 2026)

Samengesteld uit `PVA-verolg.md` en `funct-verschillend.md`. Die tweede loopt achter: onder meer SABnzbd, watchlist,
sorteren, zoekveldkeuze, centrale blacklist, export en trailerknop staan daar nog als ontbrekend, maar zijn gebouwd.

## MVP

Zie `mvp.md`: pakketten, platforms en wanneer de repo openbaar gaat.

## Eigenaar

- [ ] Een echte release van begin tot eind afspelen (PvA 1.10).
- [ ] Praktijktest: RAR4 met wachtwoord, SABnzbd, online ondertitels, TMDB, Plex, Jellyfin, Kodi.
- [ ] TMDB- en MDBList-sleutel invullen.
- [ ] Licentie: AGPL-3.0 gekozen door de eigenaar (8 december). LICENSE toevoegen bij het openbaar maken, met een uitzondering voor de meegeleverde webclient (SmartAdmin) en een controle of alle gebruikte onderdelen met AGPL samengaan; daarna de repo openbaar zetten.
- [ ] 060: eerste-start `test.json`-import met settings/secrets, downloadmap, SABnzbd en plugin-ZIP-instellingen is gebouwd. Catalogus uit releases van `strammermax/NZBstreamer`, versleutelde export in de eerste wizardstap en plugin-doelenkeuze ontbreken; ondertekeningssleutel blijft een eigenaarskeuze. Zie `opdrachten/060-verslag.md`.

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
- [ ] Schermen bij 053, 054 en 055: trailers, CBR-lezer en muziektracks zijn aanwezig; ontbrekende ondertitelbronnen en muziekmetadata staan hierboven.
- [x] Browsermelding bij een gevonden wens (browserpolling zolang de webclient open is).
- [x] `PVA-verolg.md` en `funct-verschillend.md` bijgewerkt op 8 december.

- [x] Wizard bij de eerste keer, als webversie en consoleversie (LXC-script): `opdrachten/060-eerste-keer-wizard.md`. Providerkeuzelijst en catalogusbron/ondertekening blijven open.
- [x] Schakelaars "Nieuwe spots"/"Gevonden wensen" werken: uitzetten slaat direct op; inschakelen vraagt toestemming rechtstreeks vanuit de klik-handler.
- [ ] Titelpagina "Cast en regie" (`CastEnMeer.tsx`?): layout/plaatsing klopt niet, zie screenshot van de eigenaar (8 december) — nader te bekijken wat er precies mis is.
- [ ] Detailpagina: de poster bovenin moet versleepbaar zijn zoals de andere panelen (eigenaar, 8 december).
- [ ] Detailpagina: geen witruimte tussen het posterpaneel en "Reacties"-paneel eronder; vermoedelijk de footer van het poster-paneel (eigenaar, 8 december).
- [ ] Alle panelen op de hele site versleepbaar maken, niet alleen op specifieke schermen (eigenaar, 8 december).
- [ ] Versleepte panelposities worden per scherm bewaard (eigenaar, 8 december).
- [ ] Bug (lijkt incidenteel): detailpagina van een Boeken-spot toonde bij tabblad "Boeken" soms de melding "De NZB kon niet worden opgehaald.", bij een volgende keer werkte het gewoon (zelfde spot "Computer Idee - 2026 alle HQ-versies", 8 december) — uitzoeken waarom het soms faalt.
- [ ] Extra icoon in de bovenbalk (naast instellingen/helderheid/schermvullend/bel/help, screenshot 8 december) om spots geforceerd opnieuw op te halen ("force get spots"); elders (taakbalk-knop) bestaat al zoiets als "Verversen & Nieuwe spots ophalen", zie tweede screenshot — daar qua naam/gedrag bij aansluiten.
- [ ] "Compleet · 100% / Nu controleren" op de detailpagina (screenshot 8 december): er een instelling (aan/uit) van maken, standaard uit.
- [ ] Panelen (de ⊖/▢-knoppen rechtsboven, screenshot 8 december): schermvullend-knop (▢) standaard niet beschikbaar, instelbaar aan/uit (standaard uit). Minimaliseer-knop (⊖) standaard wél aan, ook instelbaar aan/uit.
- [ ] "Wordt voorbereid…"-laadscherm van de speler (screenshot 8 december, Mufasa-voorbeeld): achtergrond half-transparant maken, met de mate van transparantie instelbaar in de instellingen.
- [ ] Melding "Stel eerst de bibliotheekmap en het serveradres in. Naar Instellingen → Bibliotheek" (knoppenbalk detailpagina, screenshot 8 december) staat er lelijk bij — moet een echte popover worden (zweeft boven de knop), zoals SmartAdmin's "Dismissible popover" (zie https://getwebora.com/smartadmin/html/ui-popovers.html en het tweede screenshot).
- [ ] Thema's/kleuren uitbreiden en verbeteren (eigenaar, 8 december, screenshots: huidig themapalet "Default/Nebula/Olive/Solar/Lunar/Night/Aurora/Earth/Flare/Storm" kan beter). Kijken of de kleuren van https://smartadmin-react.firebaseapp.com/#/dashboard/analytics (de officiële SmartAdmin-stylesheet/Layout Options → SmartAdmin Skins) te matchen zijn.
- [ ] Veld "Map op de server" (bibliotheek/downloadmap-instellingen, screenshot 8 december): moet **beide** kunnen, niet het een in plaats van het ander — zelf typen (bijv. een netwerkpad zoals `\\nas\...`) én een map kiezen via een folder-picker. Qua stijl in de buurt van SmartAdmin's "File Browser"-veld (knop "Browse..." + padveld, zie tweede screenshot).
- [ ] "Centrale blacklist"-instelling (screenshot 8 december): standaardadres `https://spotlist.store/spotnet/blacklist.xml` invullen/instellen, en automatisch verversen bij elke serverstart (naast de bestaande handmatige "Nu bijwerken"-knop).
- [ ] Omschrijving van de film/serie tonen in de spots-lijstweergave (zoals titel, screenshot). Vraag van de eigenaar: kost dit per spot een aparte TMDB-aanroep (en dus veel API-requests), of kan dit mee met de bestaande `/api/spots/info`-aanroep (al gebruikt voor cijfers)? Eerst uitzoeken of de server de TMDB-respons al lokaal cachet (zodat je niet telkens opnieuw bij TMDB hoeft aan te kloppen), dan pas bouwen.
- [ ] Logo "NZBstreamer" (icoon + tekst, bijv. wizard-header): meer ruimte/lucht tussen het icoon en de tekst (screenshot 8 december).
- [ ] Eerste-keer-wizard (060) ziet er nog niet uit. Eigenaar wil 'm opnieuw opzetten op basis van SmartAdmin's landingspagina https://getwebora.com/smartadmin/html/landing.html#contact (incl. de "cool" bewegende achtergrondanimatie, screenshot "SmartAdmin v5 built with AI" 8 december) — niet de hele pagina overnemen, de wizardstappen zelf blijven, alleen de look (achtergrondanimatie, stijl) overnemen.
- [ ] Vraag van de eigenaar (8 december): kunnen Claude/Codex ook een volledige demo/doorloop doen, van wizard tot filmafspelen, als aanvulling op de regel hierboven onder "Eigenaar" (die een échte newsserver nodig heeft en dus alleen de eigenaar zelf kan doen)? Lijkt haalbaar als geautomatiseerde smoke-test op de bestaande test-/nepdata (`InrichtingTestBestand.cs`, `web/src/api/nep.ts`) i.p.v. een echte Usenet-account: wizard doorlopen, instellingen zetten, zoeken, en een nep-/testrelease "afspelen" tot aan de speler. Nader uit te werken.

## Vergeten (gevonden bij het nalopen van `funct-verschillend.md`)

Gecontroleerd door in de code te zoeken, niet door te klikken; controleer eerst of het echt ontbreekt.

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
- [ ] LXC: server + client, met (optioneel) installatiescript (script zit in pakketten; echte LXC-test nodig). Geen LXC-runtime op deze Windows-werkplek.
- [ ] LXC echt uitproberen op de Proxmox-hosts van de eigenaar (192.168.1.97/.98/.99, alle drie bereikbaar via de webinterface, getest 8 december). `deploy/lxc/install.sh` + `deploy/lxc/nzbstreamer.service` bestaan al (opdracht 063) maar zijn nog nooit op een echte LXC gedraaid. Ontbreekt: een host-script zoals `D:\Project\Start-plugin\src\Start\deploy\lxc\maak-lxc.sh` (`pct create` + code naar de container pushen + `install.sh` aanroepen) — dat patroon is 1:1 over te nemen/aan te passen voor NZBstreamer. Eigenaar wil het script later ook indienen bij community-scripts.org/scripts (ProxmoxVE Community Scripts) — dus qua vorm/stijl op hun bestaande scripts aansluiten.
- [ ] Per plugin (losse ZIP's zitten in workflowartefacten/release; eigen versies en releases blijven open).
- [ ] Linux: server (x64/arm64 workflow aanwezig; echte tagrun en hosttest nodig). Alleen Docker Linux/amd64 getest; geen aparte Linux-host of arm64.
- [ ] Linux: alleen de webclient, op een andere machine dan de server (archive bestaat; reverse-proxyconfiguratie naar instelbaar serveradres en Range/aanmelden nog afmaken en testen).
- [ ] 068: eigen SVG/ICO en favicon gebouwd, icoon aan desktop, server en MSI-snelkoppeling gekoppeld; WiX compileert. MSI-wizard blijft open (installatietype, gebruikersmodus, plugins en opstartkeuzes). Zie `opdrachten/068-msi-wizard-en-icoon.md`.
- [x] MSI-wizard werkt nu end-to-end (commit `8905346`): 1603/CLR-fix, `UIRef` naar de eigen UI toegevoegd (dialogen werden nooit gelinkt), snelkoppelingen geven `--Data` mee (data-map stond anders in `Program Files`, geen schrijfrechten), ACL van de data-map is modus-afhankelijk, en de Plugins-stap is uit de wizard gehaald (die keuze hoort bij de eigen first-run wizard van de app). Getest met een echte installatie tot en met "NZBstreamer nu openen".
- [ ] NZBstreamer.Desktop opent de webclient nu in de standaardbrowser (`Process.Start` met `UseShellExecute`); eigenaar wil liever een echte exe met ingebouwde WebView2 (één appvenster, geen aparte browsertab).

- [x] Webtests aanwezig en automatisch uitgevoerd: 30 tests; CI en `release.yml` draaiden ze al, en `release.ps1` is hierop bijgewerkt.
- [x] `release.yml` draait tests en webbuild vóór het uitbrengen; handmatige artefacten verlopen na één dag en tagruns ruimen interne artefacten op. Doelomgeving en echte tagrun blijven te controleren (opdracht 061).

## Vóór openbaar maken

- [ ] Licentie, bijdragegids, opruimen.
- [ ] Privé-e-mailadres uit de commitgeschiedenis.
- [ ] Release-pijplijn proberen met een versietag.
- [ ] Als allerlaatste: alle Start-repo's (`Start`, `StartJellyfinStreamer`, `start-lxc`, `START-NZB-Private`, en verwante) op GitHub archiveren, zodra NZBstreamer het overneemt en Start niet meer nodig is.
