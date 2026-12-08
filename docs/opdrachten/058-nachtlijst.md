# Opdracht 058 — Nachtlijst voor Codex

Werk de lijst van boven naar beneden af zonder op antwoord te wachten. Kom je niet verder (keuze van de eigenaar,
ontbrekende sleutel of dienst), noteer dat in het verslag en ga door met het volgende punt.

## Regels

- Alleen `src/`, `tests/`, `docs/` en `plugins.ps1`. **Niet** `web/`.
- Van Claude en nog niet gecommit, dus niet wijzigen of committen: `src/NZBstreamer.Core/Rar/*`,
  `src/NZBstreamer.Core/Streamen/StreamSessies.cs`, `.gitignore`, `tests/NZBstreamer.Tests/RarWachtwoordTests.cs`,
  `tests/NZBstreamer.Tests/testdata/rar/r4-wachtwoord-*`.
- Geen `git add -A`, `stash`, `clean`, `reset` of `checkout --`. Per opdracht eigen bestanden bij naam committen,
  lokaal; niet pushen. Eerst `dotnet test tests/NZBstreamer.Tests` groen.
- Test op een eigen tijdelijke server en datamap; de server van de eigenaar (poort 8100) niet stoppen of wijzigen.
- Niets publiceren of posten. Geen geheimen lezen of loggen. Niets uit Start (Loek) overnemen.
- Native AOT: alle DTO's registreren en de routes echt aanroepen.

## Volgorde

1. **051 herstellen** volgens `051-api-vormen.md`: `/zoeken` geeft `{ treffers }` met `releaseDatum`, `wensId`, `spot`;
   zonder TMDB-sleutel 409 `{ melding }`; `Wens` (ook bij POST) met `status`, `spot`, `toegevoegd`, `minResolutie`;
   `PUT /api/meldingen/gelezen` respecteert `gelezen`. Tests die de JSON-veldnamen controleren. Staan er losse
   bouwbestanden van jou in de hoofdmap (`*.dll`, `*.pdb`, `wensenlijst.*`, `plugin.json`, `runtimes/`), ruim die op.
2. **057** film- en seriepagina met cijfers.
3. **053** ondertitels en trailer tijdens het wachten.
4. **055** muziek (kijk eerst wat de webclient al doet).
5. **054** lezer, beperkt tot CBR (PDF, EPUB en CBZ leest de webclient al zelf).
6. **056** API-beschrijving.
7. Alleen een voorstel, niet bouwen: `docs/voorstel-plugin-updater.md` (ondertekende updates) en
   `docs/voorstel-zoeken-op-acteur.md`.

## Verslag

Houd `docs/opdrachten/058-verslag.md` bij: per punt klaar of niet, commit, aantal tests, wat Claude aan het scherm moet
doen (met veldnamen) en welke vragen er voor de eigenaar zijn.
