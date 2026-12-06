# Opdracht 005 — Webclient: NZB openen en echt afspelen (PvA 1.9, tweede helft)

## Doel
Een gebruiker kan in de webclient een **NZB-bestand kiezen**, ziet wat erin zit, en speelt de film af via de
**echte stream** van de server. Tot er een spotindex is (fase 2) is dit de manier om te kijken.

## Werkwijze (zie "Werkafspraak" in `docs/pva.md`)
- Eerst `(bezig)` achter 1.9 zetten in het PvA en lokaal committen.
- **Alleen in `web/`.** Lokaal committen op `main`, **niet pushen**. Klaar = `pwsh build.ps1 -Snel` groen; melden.
- Geen nieuwe npm-pakketten. Sober, zoals de bestaande schermen. Geen code van Start (Loek).

## Server-API (bestaat al, zie `src/NZBstreamer.Server/Program.cs`)
```ts
// POST /api/nzb   body = de NZB-bytes (Content-Type application/x-nzb), max 32 MB
//   → 200 NzbInfo | 400 { fouten: { nzb: string } } | 413 te groot
interface NzbInfo { id: string; bestanden: { naam: string; grootte: number; segmenten: number; ontbrekend: number }[]; video: string | null }
// GET /api/nzb/{id} → 200 NzbInfo | 404
// GET /api/stream/{id}[?bestand=naam] → video met HTTP Range
//   fouten als JSON { melding: string }: 409 (geen video / RAR gecomprimeerd of versleuteld),
//   503 (geen newsserver ingesteld), 502 (newsserver/archief-fout), 404
```
`video` is null bij een RAR-release: de server zoekt dan zelf de film in het archief (gewoon `/api/stream/{id}` openen).

## Wat bouwen
1. **NZB openen**: knop "📂 NZB openen" in de bovenbalk + **slepen en neerzetten** van een `.nzb` op het venster.
   Uploaden naar `POST /api/nzb`; daarna naar `#/nzb/<id>`.
2. **Scherm `#/nzb/<id>`** (haalt `GET /api/nzb/{id}`): lijst bestanden (naam, grootte, segmenten,
   ⚠ bij `ontbrekend > 0`), groot **▶ Afspelen**. Bij `video === null` en RAR-bestanden: uitleg
   "Film zit in een RAR-archief; de server pakt hem tijdens het kijken uit".
3. **Speler op de echte stream** (`#/afspelen/<id>`): `<video src="/api/stream/<id>" controls autoPlay>`.
   - Het nep-wachtscherm (`streamStatus`) weghalen voor echte streams; wel een "Laden…" tot `canplay`.
   - Fout bij laden: haal de melding op met `fetch` (Range `bytes=0-0`) en toon de `melding` uit de JSON
     (bijv. "Dit RAR-bestand is gecomprimeerd. Download het eerst." of "Stel eerst een newsserver in." met
     link naar `#/instellingen`).
   - Knop **"Open in VLC"**: toont/kopieert de volledige stream-URL (`location.origin + /api/stream/<id>`).
   - Browsers spelen MKV met bepaalde codecs (bijv. DTS, HEVC) soms niet af: dan de melding
     "Je browser kan dit formaat niet afspelen — gebruik Open in VLC".
4. **Recent geopend**: laatste 10 NZB-id's met naam in `localStorage`, als lijstje onder de NZB-knop.
5. De detailpagina (nepdata) blijft zoals hij is; die komt in fase 2 aan de echte spots.

## Tests (Vitest)
- Upload stuurt de bytes naar `/api/nzb` en navigeert naar `#/nzb/<id>`; 400 toont de melding.
- NZB-scherm toont bestanden, ⚠ bij ontbrekend, en RAR-uitleg bij `video: null`.
- Speler toont de servermelding bij een 409/503 (fetch gemockt).
- "Open in VLC" geeft de volledige URL.
