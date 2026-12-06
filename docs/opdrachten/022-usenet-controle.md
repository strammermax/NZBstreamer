# Opdracht 022 — Webclient: Usenet-controle (PvA 5.8)

## Doel
Zien of opgeslagen NZB's nog compleet op Usenet staan, met de hand laten controleren, en bij gaten de beste andere
versie van dezelfde film aanbieden. De server controleert ook zelf 's nachts.

## Werkwijze
- Na 021. Eerst `(bezig: codex 022)` bij 5.8 in het PvA en lokaal committen. **Alleen `web/`**, lokaal committen, niet pushen.
- Klaar = `pwsh build.ps1 -Snel` groen; melden. Geen nieuwe npm-pakketten. Typen in `typen.ts` (Claude):
  `Uitslag`, `Beschikbaarheid`, `ControleInstellingen`.

## Server-API (bestaat)
- `GET /api/beschikbaarheid` → `Uitslag[]`, slechtste eerst.
- `GET /api/nzb/{id}/beschikbaarheid` → `Beschikbaarheid`; 404 = nog nooit gecontroleerd.
- `POST /api/nzb/{id}/beschikbaarheid` → controleert nu (steekproef met STAT, enkele seconden) → `Beschikbaarheid`;
  404 (NZB onbekend), 502 (newsserver), 503 (geen newsserver).
- `GET/PUT /api/instellingen/controle` `{ aan, uur, dagen }` → 204; 400 `{ fouten }` (uur 0–23, dagen 1–365).

## Wat bouwen
1. **Instellingen → Usenet-controle**: aan/uit, uur (0–23), elke N dagen; uitleg "steekproef van 2% (20–200 stukjes),
   er wordt niets gedownload".
2. **Bij een NZB** (NZB-/downloadscherm en spotdetail na het ophalen van de NZB): status-chip
   *compleet* / *x% aanwezig* / *nooit gecontroleerd*, plus knop **Nu controleren** (met laad-indicator).
3. **Gaten + `alternatief`**: melding "Er ontbreken stukken (PAR2 kan een deel herstellen)" met knop
   **"Neem <titel>"**, zelfde flow als bij te weinig ruimte (019): NZB van die spot ophalen en openen.
4. **Overzicht**: klein blok op het statusscherm met de slechtste uitslagen (`GET /api/beschikbaarheid`, eerste 10).

## Tests (Vitest)
- Chip toont de drie toestanden; knop roept POST aan en toont de nieuwe uitslag.
- Alternatief-knop alleen als `alternatief` er is.
- Instellingen valideren en tonen serverfouten per veld.

## Niet doen
- Geen wijzigingen buiten `web/`; `typen.ts` alleen lezen.
