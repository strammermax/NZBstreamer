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

## Klaar wanneer

Tests met een nagebootste TMDB voor film, serie, ontbrekende velden en de foutgevallen. Niet in `web/` werken.
