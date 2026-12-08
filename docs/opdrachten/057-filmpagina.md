# Opdracht 057 — Gegevens voor de film- en seriepagina (Codex, na 051)

Klikt de gebruiker op een TMDB-zoekresultaat, dan opent een pagina met poster, gegevens, cast, de knop
"Op wensenlijst" en de spots die er al zijn. Claude maakt het scherm (`web/`), Codex de server en de plugin.

## Route (plugin `wensenlijst`, ook voor gewone gebruikers)

`GET /api/plugin/wensenlijst/titel/{soort}/{tmdbId}` (`soort` = `film`|`serie`) →

```
{ tmdbId, soort, titel, jaar: number|null, poster: string|null, achtergrond: string|null, omschrijving: string,
  releaseDatum: string|null, duur: number|null (minuten), genres: string[], regie: string[] (serie: makers),
  leeftijd: string|null, cijfer: number|null (TMDB, 0-10), imdbId: string|null, trailer: string|null (https-adres),
  cast: [{ naam, rol: string|null, foto: string|null }] (hooguit 20),
  wensId: number|null, spots: [{ messageId, titel, grootte: number, datum: ISO-8601 }] (nieuwste eerst, hooguit 20) }
```

- Afbeeldingen zijn volledige https-adressen. De TMDB-sleutel blijft op de server.
- Taal uit de instelling Posters (TMDB); is de omschrijving in die taal leeg, neem dan de Engelse.
- Zonder sleutel: 409 `{ melding }`. Onbekende titel: 404 `{ melding }`. TMDB onbereikbaar: 502 `{ melding }`.
- `spots` gebruikt dezelfde vergelijking als de wensen (`WensMatch`).

## Cijfers van IMDb en Rotten Tomatoes

Het antwoord krijgt ook `cijfers: { imdb: number|null (0-10), critici: number|null (0-100), publiek: number|null (0-100) }`
(het TMDB-cijfer blijft `cijfer`). Bron: MDBList met een eigen sleutel van de beheerder. Controleer eerst in de officiële
documentatie welke velden die dienst echt levert, wat de limiet is en of de voorwaarden dit gebruik toestaan; meld dat.
Bewaar de cijfers een dag. Zonder sleutel of bij een fout: de velden `null`, de pagina blijft werken.

De sleutel hoort bij `/api/instellingen/metadata`: GET geeft `cijferSleutelIngesteld: boolean`; PUT accepteert
`cijferSleutel` (weglaten/null = houden, "" = wissen). De sleutel wordt nooit teruggegeven of gelogd.

## Klaar wanneer

Tests met een nagebootste TMDB voor film, serie, ontbrekende velden en de foutgevallen. Niet in `web/` werken.
