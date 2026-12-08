# Wat nog moet gebeuren (stand 8 december 2026)

Samengesteld uit `PVA-verolg.md` en `funct-verschillend.md`. Die tweede loopt achter: onder meer SABnzbd, watchlist,
sorteren, zoekveldkeuze, centrale blacklist, export en trailerknop staan daar nog als ontbrekend, maar zijn gebouwd.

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

## Vóór openbaar maken

- [ ] Licentie, bijdragegids, opruimen.
- [ ] Privé-e-mailadres uit de commitgeschiedenis.
- [ ] Aankoopvoorwaarden van SmartAdmin nalopen.
- [ ] Release-pijplijn proberen met een versietag.
