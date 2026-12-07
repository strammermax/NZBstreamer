# Opdracht 040 — trailerknop op filmdetail

`FilmInfo.trailer` (zie `web/src/api/typen.ts`) is nu een YouTube-adres of null.

Maak in `web/`: op het spotdetail bij de metadata een knop "▶ Trailer", alleen als `trailer` gevuld is. Het is een
gewone link: `target="_blank" rel="noopener noreferrer"`. Niet insluiten (geen iframe), zodat YouTube pas iets laadt
als de gebruiker klikt.

Klaar als: Vitest-test met en zonder trailer, en `pwsh build.ps1 -Snel` groen. Lokaal committen, niet pushen.

**Status: afgerond 2026-12-07.** Trailerlink staat bij de TMDB-filminformatie en opent veilig in een nieuw tabblad. Tests met en zonder trailer; snelle build groen (355 NUnit-tests, 142 webtests, productiebuild).
