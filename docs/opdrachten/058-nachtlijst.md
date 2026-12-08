# Opdracht 058 — Nachtlijst voor Codex

Werk de lijst van boven naar beneden af zonder op antwoord te wachten. Kom je niet verder (keuze van de eigenaar,
ontbrekende sleutel of dienst), noteer dat in het verslag en ga door met het volgende punt.

## Besluit eigenaar: Codex maakt alles

Claude werkt vannacht niet mee. Codex maakt daarom **ook de schermen in `web/`** en alles wat in deze lijst en in
`docs/nog-te-doen.md` openstaat. Dit gaat boven elke "niet in `web/`" in deze en eerdere opdrachten, en het
voorbehoud op Claudes bestanden hieronder is vervallen (die zijn gecommit). Volg bij schermen de bestaande opbouw en
controleer met `npx tsc -b`, `npm run lint` en `npm run build` in `web/`. `HTML-template/` nooit in git.
Voorstellen (punt 7 en 13) mag je daarna ook bouwen; leg je keuzes vast in het verslag.

Niet zelf doen: pushen, taggen, publiceren, spots of reacties plaatsen, licentie kiezen, installeren op deze machine.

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

**Na elke opdracht (elk genummerd punt) direct een eigen commit**, ook voor voorstellen en documentatie, met het
bijgewerkte verslag erbij. Begin pas aan het volgende punt als dat is gedaan. Is een punt maar half klaar, commit dan
alleen wat bouwt en getest is en beschrijf de rest in het verslag.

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

## Daarna (als 1 t/m 7 klaar of vastgelopen zijn)

8. Release-pijplijnen uit het kopje "Release-pijplijn" in `docs/nog-te-doen.md`. De Linux-client is alleen de webclient
   op een andere machine dan de server. `web/dist` bouwen en inpakken mag; niets in `web/` wijzigen. Geen tag.
9. `059-msi-en-tray.md` (niets installeren op deze machine).
10. PlexStreamer documenteren: licenties van WinFsp/libfuse en Plex op een andere machine.
11. Serverkant van de rest van 051, in deze volgorde: afleveringen volgen, betere versie ophalen, wensen automatisch
    downloaden (standaard uit), meldingen via e-mail en Telegram (standaard uit, sleutels als geheim, niets echt
    versturen in tests).
12. Serverkant voor persoonlijke filterprofielen en voor cache/spotdatabase wissen (alleen beheerder, met bevestiging).
13. VobSub-ondertitels via OCR, en een eigen Jellyfin-plugin (PvA 5.15): eerst een voorstel, bouwen als er geen open
    keuzes zijn.

Leg voor 11 en 12 eerst de API-vormen vast in een nieuw document, zodat Claude de schermen kan maken.

## Als laatste: een lokale releaseversie

Maak na al het andere een releaseversie in `dist/release/<versie>/` (staat buiten git): Windows x64 AOT met server en
webclient als zip, alle plugins als ZIP, SHA256SUMS en `LEESMIJ.txt` op basis van `deploy/windows/LEESMIJ.txt`: geschreven voor gewone gebruikers, zonder techniek; werk de inhoud bij (plugins, installer, beperkingen) maar houd de toon.
Neem de MSI mee als die klaar is. Geen debugbestanden, geheimen, datamap, `HTML-template/` of WinRAR. Pak de zip uit in
een tijdelijke map, start de server daar op een eigen poort en datamap en controleer de webclient en `/api/health`.
**Geen tag, niet pushen, geen GitHub-release.**

## Verslag

Houd `docs/opdrachten/058-verslag.md` bij: per punt klaar of niet, commit, aantal tests, wat Claude aan het scherm moet
doen (met veldnamen) en welke vragen er voor de eigenaar zijn.
