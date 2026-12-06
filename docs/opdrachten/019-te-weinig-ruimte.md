# Opdracht 019 — Webclient: te weinig schijfruimte → andere versie (PvA 5.16)

## Doel
Past een download niet op de schijf, dan biedt de client meteen de beste kleinere versie van dezelfde film aan.

## Werkwijze
- Na 018. Eerst `(bezig: codex 019)` in het PvA en lokaal committen. **Alleen `web/`**, lokaal committen, niet pushen.
- Klaar = `pwsh build.ps1 -Snel` groen; melden. Geen nieuwe npm-pakketten. Type `GeenRuimte` staat in `typen.ts` (Claude).

## Server-API (bestaat)
```ts
// POST /api/download/{id} → 202 DownloadStatus | 507 GeenRuimte
interface GeenRuimte { melding: string; nodig: number; vrij: number; alternatief: Spot | null }
// alternatief = beste andere versie (zelfde groep) die past, volgens de releasevoorkeur; null = geen.
// Openen = zoals een spot uit de lijst: POST /api/spots/{messageId}/nzb, daarna downloaden.
```

## Wat bouwen
1. Bij 507 in het download-/afspeelscherm: melding met vrij en nodig (in GB, 1 decimaal, nl-NL).
2. Is er een `alternatief`: knop **"Neem <titel> (<grootte>)"**: haalt de NZB van die spot op en start daarvan de download;
   de speler volgt die nieuwe download.
3. Geen alternatief: "Er is geen kleinere versie die past. Maak ruimte vrij of kies een andere film."

## Tests (vitest)
- 507 met alternatief toont de knop; klikken doet POST `/api/spots/<id>/nzb` en daarna POST `/api/download/<nieuwe id>`.
- 507 zonder alternatief toont de tekst.
