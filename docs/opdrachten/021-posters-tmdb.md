# Opdracht 021 — Webclient: posters en filminfo van TMDB (PvA 2.5)

## Doel
De posterwand toont echte filmposters en de detailpagina filminfo (overzicht, jaar, genres, IMDb-cijfer/-link),
met de eigen TMDB-sleutel van de gebruiker.

## Werkwijze
- Na 020. Eerst `(bezig: codex 021)` bij 2.5 in het PvA en lokaal committen. **Alleen `web/`**, lokaal committen, niet pushen.
- Klaar = `pwsh build.ps1 -Snel` groen; melden. Geen nieuwe npm-pakketten. Typen staan in `typen.ts` (Claude):
  `MetadataInstellingen`, `MetadataWijziging`, `FilmInfo`, `SpotInfo`.

## Server-API (bestaat)
- `GET /api/instellingen/metadata` → `{ aan, taal, sleutelIngesteld }` (de sleutel zelf komt nooit terug).
- `PUT /api/instellingen/metadata` `{ aan, taal, sleutel? }` → 204; 400 `{ fouten }`. `sleutel` weglaten = houden, `""` = wissen.
- `POST /api/instellingen/metadata/test` → 200 `{ melding }`; 400 (geen/foute sleutel); 502 (TMDB onbereikbaar).
- `POST /api/spots/info` `{ ids: [messageId…] }` (max 50) → 200 `SpotInfo[]` (`info: null` = niets gevonden of geen film/serie);
  503 = posters uit of geen sleutel. De server bewaart de uitkomst (30 dagen), dus opnieuw vragen is goedkoop.

## Wat bouwen
1. **Instellingen → Posters (TMDB)**: aan/uit, taal (nl-NL, en-US, …), sleutelveld (type password, leeg laten = houden,
   knop "Sleutel wissen"), knop **Testen**, uitleg + link naar https://www.themoviedb.org/settings/api.
2. **Posterwand**: na het laden van een pagina spots één `POST /api/spots/info` met de ids van die pagina.
   Poster = `info.poster` (`loading="lazy"`); geen info → de huidige spotafbeelding/plaatshouder. 503 → stil terugvallen
   op spotafbeeldingen (niet elke keer opnieuw proberen in dezelfde sessie).
3. **Detailpagina**: titel + jaar van TMDB, overzicht, genres, achtergrond (`info.achtergrond`) gedempt achter de kop,
   cijfer `waardering` met `stemmen`, IMDb-link `https://www.imdb.com/title/{imdbId}/` (rel="noreferrer", nieuw tabblad).
4. Serie: dezelfde info bij elke aflevering (de server zoekt per serie).

## Tests (Vitest)
- Instellingen: sleutel wordt alleen meegestuurd als ingevuld; "wissen" stuurt `""`; nooit in `localStorage` of console.
- Posterwand gebruikt `info.poster` en valt terug bij `null` en bij 503.
- Detail toont IMDb-link alleen als `imdbId` er is.

## Niet doen
- De sleutel nergens tonen, loggen of bewaren in de browser.
- Geen wijzigingen buiten `web/`; `typen.ts` alleen lezen.
