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
- [ ] 053 meer ondertitels; ingebouwde tekstsporen en ondertitels uit uitgepakte archieven zijn gebouwd en via de speler beschikbaar. Bazarr is nog open: diens API werkt met Radarr-/Sonarr-items en gedeelde/pad-gemapte mediabestanden; NZBstreamer heeft daarvoor nog geen betrouwbare koppeling.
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

## Vergeten (gevonden bij het nalopen van `funct-verschillend.md`)

Gecontroleerd door in de code te zoeken, niet door te klikken; controleer eerst of het echt ontbreekt.

- [x] Favoriete spotters: markeren en filteren op sleutel-id; voorkeur staat lokaal in de browser.
- [x] 065: Steam Web API/AppID-matching, Storefront-score en screenshots; sleutel geheim opgeslagen, resultaten per AppID gecachet en handmatige AppID-correctie beschikbaar.
- [ ] 065 vervolg: Steam-sleutel staat nu globaal in `secrets.json` en is alleen via beheerdersinstellingen in te stellen; de opdracht vraagt een sleutel per gebruiker. Maak die sleutel gebruikersgebonden voordat 065 volledig is afgevinkt.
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
- [ ] Eigen plugin in Jellyfin (zoeken, trailers; PvA 5.15), desktop-client (3.5).
- [x] Voorstel voor VobSub-OCR staat in `docs/voorstel-vobsub-en-jellyfinplugin.md`; bouwen wacht op OCR-engine, talen en licentie-keuzes.
- [x] Spot publiceren en reacties plaatsen — besloten: nee, buiten scope (8 december). Niet bouwen.

## Release-pijplijn

Bestaat al in `.github/workflows/release.yml` (nog nooit met een versietag geprobeerd): pakket met server en webclient
voor Linux x64/arm64 en Windows (zip), de plugins als losse ZIP's, en een Docker-image met server en webclient.

- [x] Docker: server + client lokaal als Linux/amd64-image gebouwd en gestart; `/api/health`, webclient en hulpprogramma's gecontroleerd. De localhost-poortbinding met `TrustLoopbackProxy=true` werkt; een vreemde Host-header blijft 403.
- [x] Docker: serverimage lokaal als Linux/amd64-image gebouwd en gestart; `/api/health` en hulpprogramma's gecontroleerd, vreemde Host-header blijft 403.
- [ ] LXC: server + client, met (optioneel) installatiescript (script zit in pakketten; echte LXC-test nodig). Geen LXC-runtime op deze Windows-werkplek.
- [ ] Per plugin (losse ZIP's zitten in workflowartefacten/release; eigen versies en releases blijven open).
- [ ] Linux: server (x64/arm64 workflow aanwezig; echte tagrun en hosttest nodig). Alleen Docker Linux/amd64 getest; geen aparte Linux-host of arm64.
- [ ] Linux: alleen de webclient, op een andere machine dan de server (archive bestaat; reverse-proxyconfiguratie naar instelbaar serveradres en Range/aanmelden nog afmaken en testen).
- [ ] 068: eigen SVG/ICO en favicon gebouwd, icoon aan desktop, server en MSI-snelkoppeling gekoppeld; WiX compileert. MSI-wizard blijft open (installatietype, gebruikersmodus, plugins en opstartkeuzes). Zie `opdrachten/068-msi-wizard-en-icoon.md`.

- [x] Webtests aanwezig en automatisch uitgevoerd: 30 tests; CI en `release.yml` draaiden ze al, en `release.ps1` is hierop bijgewerkt.
- [x] `release.yml` draait tests en webbuild vóór het uitbrengen; handmatige artefacten verlopen na één dag en tagruns ruimen interne artefacten op. Doelomgeving en echte tagrun blijven te controleren (opdracht 061).

## Vóór openbaar maken

- [ ] Licentie, bijdragegids, opruimen.
- [ ] Privé-e-mailadres uit de commitgeschiedenis.
- [ ] Release-pijplijn proberen met een versietag.
