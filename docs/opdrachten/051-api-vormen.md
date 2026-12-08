# Opdracht 051 — veldnamen voor de eerste stap (door Claude vastgelegd; de webclient gebruikt ze zo)

JSON in camelCase. Wijkt iets af omdat het anders niet kan, meld het dan vóór het bouwen.

## Meldingen (kern)

`Melding`: `{ id: number, soort: "download"|"watchlist"|"wens"|"server"|"update",
ernst: "info"|"gelukt"|"waarschuwing"|"fout", titel: string, tekst: string, link: string|null, poster: string|null,
tijd: ISO-8601, gelezen: boolean }`

`link` is een route van de webclient zonder `#`, bijvoorbeeld `/detail/<messageId>`.

- `GET /api/meldingen?pagina=1&perPagina=25&soort=&gelezen=true|false&zoek=` →
  `{ meldingen: Melding[], ongelezen: number, perSoort: { "<soort>": aantalOngelezen }, totaal: number, pagina: number, perPagina: number }`
  (nieuwste eerst; `perPagina` hooguit 100; `ongelezen` en `perSoort` tellen alles, los van de filters).
- `PUT /api/meldingen/gelezen` met `{ ids: number[], gelezen?: boolean }` (standaard `true`) → 204
- `PUT /api/meldingen/gelezen/alles` → 204
- `DELETE /api/meldingen/{id}` en `DELETE /api/meldingen/gelezen` → 204

Een gewone gebruiker ziet en wijzigt alleen eigen meldingen.

## Wensenlijst (plugin `wensenlijst`, onder `/api/plugin/wensenlijst`)

- `GET /zoeken?tekst=&soort=film|serie` (`soort` leeg = beide) → `{ treffers: [{ tmdbId: number, soort: "film"|"serie",
  titel: string, jaar: number|null, poster: string|null, omschrijving: string, releaseDatum: string|null,
  wensId: number|null, spot: string|null }] }`; `poster` is een volledig https-adres, `spot` een message-id.
  Zonder TMDB-sleutel: 409 met `{ melding }`.
- `Wens`: `{ id: number, titel: string, jaar: number|null, soort: "film"|"serie", tmdbId: number|null,
  poster: string|null, minResolutie: number|null, status: "gezocht"|"gevonden", spot: string|null, toegevoegd: ISO-8601 }`
- `GET /wensen` → `Wens[]` (nieuwste eerst)
- `POST /wensen` met `{ titel, soort, jaar?, tmdbId?, poster?, minResolutie? }` → 201 `Wens`; bestaat hij al: 200 met de
  bestaande wens.
- `DELETE /wensen/{id}` → 204
- Gewone gebruikers mogen deze routes aanroepen en zien alleen hun eigen wensen.
