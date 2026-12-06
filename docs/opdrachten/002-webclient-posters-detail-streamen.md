# Opdracht 002 — Webclient: posters → detail → streamen

## Doel
Eenvoudige webclient met de indeling van Start: **posteroverzicht → detailpagina → streamen**. Eerst met nepdata
(de server-API komt later); de schermen gebruiken alleen `src/api/client.ts`, zodat overstappen naar de echte API
één bestand raakt.

## Werkwijze
- Branch `web/posters-detail` vanaf `main`, één PR. Klaar = `pwsh build.ps1 -Snel` groen + CI groen.
- React + TypeScript, CSS modules, TanStack Query (staat al klaar in `web/`). **Geen** nieuwe npm-pakketten zonder
  overleg, behalve eventueel `react-router` voor de drie schermen.
- Geen code of opmaak van Start (Loek) overnemen; alleen de indeling volgen.

## Schermen
1. **Posters** (`/`): raster van posterkaarten (poster, titel, jaar). Zoekveld bovenaan (filtert via de API,
   met 300 ms vertraging). Leeg/laden/fout netjes tonen. Toetsenbord: pijltjes + Enter (tv/afstandsbediening later).
2. **Detail** (`/film/:id`): grote poster, titel, jaar, duur, genres, beschrijving, releases (naam, grootte, kwaliteit).
   Knop **Afspelen** per release. Terug naar posters behoudt de zoekterm en scrollpositie.
3. **Streamen** (`/afspelen/:releaseId`): `<video controls>` op `api.streamUrl(releaseId)`, met wachtscherm
   ("Wordt voorbereid…" + voortgang) zolang `api.streamStatus` niet `klaar` is.

## API-contract (nep-implementatie in `src/api/nep.ts`, zelfde vormen als straks de server)
```ts
interface FilmKaart { id: string; titel: string; jaar?: number; poster?: string }
interface FilmDetail extends FilmKaart { duurMin?: number; genres: string[]; beschrijving?: string; releases: Release[] }
interface Release { id: string; naam: string; grootte: number; kwaliteit?: string }
interface StreamStatus { status: 'bezig' | 'klaar' | 'fout'; procent?: number; fout?: string }

api.films(zoek?: string): Promise<FilmKaart[]>        // GET /api/films?zoek=
api.film(id: string): Promise<FilmDetail>              // GET /api/films/{id}
api.streamStatus(releaseId: string): Promise<StreamStatus> // GET /api/stream/{releaseId}/status
api.streamUrl(releaseId: string): string               // /api/stream/{releaseId}  (Range)
```
Nepdata: ±30 films met placeholder-posters (SVG met de titel, geen afbeeldingen van internet).

## Tests (Vitest + Testing Library)
- Posters: toont kaarten; zoeken filtert; foutmelding bij API-fout.
- Detail: toont gegevens en releases; Afspelen navigeert naar de speler.
- Streamen: wachtscherm bij `bezig`, video bij `klaar`, melding bij `fout`.
