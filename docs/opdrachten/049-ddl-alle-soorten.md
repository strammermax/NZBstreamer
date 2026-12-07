# Opdracht 049 — DDL voor alle soorten spots (Codex, na 046)

De eigen downloader werkt alleen voor video: zonder videobestand eindigt hij met "Geen video of archief in deze NZB"
of "Geen videobestand in het archief". Boeken, muziek, spellen en apps moeten ook te downloaden zijn.

## Werkwijze

Zoals in opdracht 046: alleen `src/`, `tests/` en `docs/`, **niet** `web/`; geen `git add -A`, `stash`, `clean` of `reset`;
lokaal committen, niet pushen.

## Server

- `POST /api/download/{id}?alles=true`: ophalen, herstellen en uitpakken zoals nu, maar **elk** resultaat is goed.
  Zonder `alles` blijft het gedrag precies zoals nu (de speler rekent daarop).
- Geen archief in de NZB: de losgehaalde bestanden zijn het resultaat.
- Klaar-status: `video` mag leeg zijn. `GET /api/download/{id}/bestanden` geeft `[{ nr, naam, grootte }]`;
  `GET /api/download/{id}/bestanden/{nr}` levert dat bestand met `Content-Disposition: attachment` en Range.
- De klaar-status overleeft een herstart, ook zonder video.
- `GET /api/download`: alle eigen downloads (id, naam, fase, procent, grootte), zodat de webclient ze op het scherm
  Downloads kan tonen.

## Veiligheid

- Uitvoerbare bestanden worden nu bij het uitpakken geweerd. **Dat blijft zo**, ook met `alles`. Zeg in de status
  hoeveel bestanden zijn overgeslagen, zodat de gebruiker weet waarom bij een app of spel iets ontbreekt.
- Alleen op volgnummer serveren, nooit op een pad uit de vraag. Niets buiten de downloadmap.
- Bestanden nooit als `text/html` of op een andere manier in de browser laten uitvoeren
  (`application/octet-stream`, `X-Content-Type-Options: nosniff`).

## Klaar wanneer

Tests voor: boek zonder archief, archief zonder video, weggelaten uitvoerbaar bestand, herstart, onbekend nummer (404),
en dat een download zonder `alles` zich gedraagt zoals nu.
