# Opdracht 010 — Webclient: snelheidstest bij Verbindingen (PvA 5.9, clientdeel)

## Doel
De gebruiker ziet hoeveel MB/s de newsserver levert per aantal verbindingen, en kiest daarmee een goed maximum.

## Werkwijze (zie "Werkafspraak" in `docs/pva.md`)
- Eerst `(bezig: codex 010)` achter 5.9 in het PvA en lokaal committen. **Alleen `web/`**, lokaal committen, niet pushen.
- Klaar = `pwsh build.ps1 -Snel` groen; melden. Geen nieuwe npm-pakketten (geen grafiekbibliotheek).

## Server-API (bestaat)
```ts
// POST /api/instellingen/verbindingen/snelheidstest/{nzbId}[?stappen=1,4,8]
//   → 200 SnelheidMeting[]  (duurt ~5 s per stap; standaard 1,2,4,… tot het ingestelde maximum)
//   → 404 onbekende NZB, 503 { melding } geen newsserver
interface SnelheidMeting { verbindingen: number; mBps: number; segmenten: number; fout: string | null }
```
Let op de veldnaam `mBps` (camelCase van MBps).

## Wat bouwen
1. Instellingen → Verbindingen: blok **Snelheidstest** met uitleg "Gebruikt een NZB om echte stukken op te halen".
   Keuze uit de **recent geopende NZB's** (lijst bestaat al uit 005) of eerst een NZB openen.
2. Knop **Meten** → POST, tijdens het meten "Bezig… (± N × 5 s)" en de knop uitgeschakeld.
3. Uitslag als tabel + eenvoudige balken in CSS: verbindingen, MB/s, segmenten; fout per rij tonen.
   Markeer de snelste rij; tekst "Advies: N verbindingen" (kleinste aantal binnen 5% van de snelste).
4. Knop "Gebruik N" vult het veld Max. verbindingen (nog niet opslaan; de gebruiker slaat zelf op).
5. Tests (vitest): meting tonen, advies berekenen, knop vult het veld, foutmelding bij 503.
