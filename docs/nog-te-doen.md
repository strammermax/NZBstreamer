# Wat nog moet gebeuren (stand 8 december 2026)

Samengesteld uit `PVA-verolg.md` en `funct-verschillend.md`. Die tweede loopt achter: onder meer SABnzbd, watchlist,
sorteren, zoekveldkeuze, centrale blacklist, export en trailerknop staan daar nog als ontbrekend, maar zijn gebouwd.

## MVP: wat de eerste versie oplevert (alles 64-bits)

1. Windows MSI (opdracht 059).
2. Windows: alles in één exe, voor één gebruiker (059).
3. Docker: alleen server (063).
4. Docker: server + webclient (063).
5. Client voor een server elders (voorstel, nog te bevestigen): Windows client-exe (059) en een Docker-image met alleen
   de webclient.

## Eigenaar

- [ ] Een echte release van begin tot eind afspelen (PvA 1.10).
- [ ] Praktijktest: RAR4 met wachtwoord, SABnzbd, online ondertitels, TMDB, Plex, Jellyfin, Kodi.
- [ ] TMDB- en MDBList-sleutel invullen.
- [ ] Licentie kiezen; later de repo openbaar zetten.

## Codex (server en plugins) — zie `opdrachten/058-nachtlijst.md`

- [ ] 051 herstellen volgens `051-api-vormen.md`.
- [ ] 057 film- en seriepagina met cijfers.
- [ ] 053 meer ondertitels (ook in het videobestand) en trailer tijdens het wachten.
- [ ] 055 muziek.
- [ ] 054 lezer: nu vooral CBR (PDF, EPUB en CBZ werken al in de webclient).
- [ ] 056 API-beschrijving (Swagger).
- [ ] Voorstellen: plugin-updater (5.13), zoeken op acteur.

## Claude (webclient, controle, uitrol)

- [x] RAR4 met wachtwoord streamen (412 tests groen).
- [ ] 051 en 057 controleren, testen en de server bijwerken.
- [ ] Schermen bij 053, 054 en 055.
- [ ] Browsermelding bij een gevonden wens.
- [ ] `PVA-verolg.md` en `funct-verschillend.md` bijwerken.

- [ ] Wizard bij de eerste keer, als webversie en als consoleversie (LXC-script): `opdrachten/060-eerste-keer-wizard.md`.

## Vergeten (gevonden bij het nalopen van `funct-verschillend.md`)

Gecontroleerd door in de code te zoeken, niet door te klikken; controleer eerst of het echt ontbreekt.

- [ ] Achtergebleven bij de nieuwe opmaak (stond in de oude schermen): favoriete spotters (markeren en filteren).
- [ ] Steam-score, link en screenshots bij spellen (alleen in de oude schermen; de server lijkt niets van Steam te leveren).
- [ ] Filteren op minimale score en op beginletter.
- [ ] Bladeren door spots met Page Up/Down.
- [ ] Bureaubladmeldingen bij nieuwe spots en gevonden wensen, met testknop.
- [ ] Instellen welke downloadknoppen zichtbaar zijn (DDL, SABnzbd, NZB).
- [ ] Posterweergave bij aanwijzen en markering van nieuwe spots.
- [ ] Vensterformaat van speler en lezer instelbaar.
- [ ] Usenet-controle: aantal gelijktijdige controles, apart voor de nacht.
- [ ] Windows: automatisch starten bij aanmelden en snelkoppelingen (059); browser opent nu bij het starten van de tray-app.
- [ ] Oude map `web/src/schermen` en `views/oud` opruimen zodra alles is overgezet.

## Later

- [ ] Rest van 051: meldingen via Telegram of e-mail, wensen automatisch downloaden, betere versie ophalen, afleveringen volgen.
- [ ] PlexStreamer: licenties van WinFsp/libfuse en Plex op een andere machine beschrijven.
- [ ] Belmenu: tabblad "Agenda" vervangen door "Spots" (nieuwe spots per categorie).
- [ ] Downloadoverzicht alleen voor beheerders als accounts aan staan (nog te besluiten).
- [ ] Bibliotheekpagina voor de streamerplugins.
- [ ] Persoonlijke filterprofielen, batch-download, ranglijst, volgorde van categorieën, thema's, meertaligheid.
- [ ] Database/cache wissen vanuit de webclient.
- [ ] Eigen plugin in Jellyfin (zoeken, trailers; PvA 5.15), desktop-client (3.5).
- [ ] VobSub-ondertitels via OCR.
- [ ] Spot publiceren en reacties plaatsen (alleen na uitdrukkelijk besluit van de eigenaar).

## Release-pijplijn

Bestaat al in `.github/workflows/release.yml` (nog nooit met een versietag geprobeerd): pakket met server en webclient
voor Linux x64/arm64 en Windows (zip), de plugins als losse ZIP's, en een Docker-image met server en webclient.

- [ ] Docker: server + client (bestaat, nog proberen).
- [ ] Docker: alleen server.
- [ ] LXC: server + client, met (optioneel) installatiescript (basis: `deploy/lxc/install.sh`).
- [ ] Per plugin (eigen versie en release; nu gaan ze samen mee).
- [ ] Linux: server.
- [ ] Linux: alleen de webclient, op een andere machine dan de server (webbestanden + webserver die `/api` doorstuurt naar het instelbare serveradres; ook streamen met Range en aanmelden moeten werken).
- [ ] Windows MSI: keuze uit (1) alles in één exe, of (2) server als service met een tray-programma om te starten en stoppen; plus (3) plugins kiezen, of (4) alleen een client-exe voor een server op een andere pc. Zie `opdrachten/059-msi-en-tray.md`.

- [ ] Webtests terugbrengen: sinds de nieuwe opmaak heeft `web/` geen tests meer (eerder ruim 140); daarna in `release.ps1`, CI en `release.yml` meenemen.
- [ ] `release.yml` draait geen tests vóór het uitbrengen (opdracht 061).

## Vóór openbaar maken

- [ ] Licentie, bijdragegids, opruimen.
- [ ] Privé-e-mailadres uit de commitgeschiedenis.
- [ ] Aankoopvoorwaarden van SmartAdmin nalopen.
- [ ] Release-pijplijn proberen met een versietag.
