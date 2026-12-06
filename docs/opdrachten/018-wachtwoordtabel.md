# Opdracht 018 — Webclient: wachtwoordtabel en eigen wachtwoorden (PvA 5.7)

## Doel
Zien welke wachtwoorden de server kent (en hoe vaak ze werkten), eigen wachtwoorden toevoegen en instellen
hoeveel er geprobeerd worden. Eenvoudige opmaak (mooimaken = 3.8).

## Werkwijze
- Na 017. Eerst `(bezig: codex 018)` in het PvA en lokaal committen. **Alleen `web/`**, lokaal committen, niet pushen.
- Klaar = `pwsh build.ps1 -Snel` groen; melden. Geen nieuwe npm-pakketten.
- De server-API wordt **tegelijk door Claude gebouwd**. Staat hij er nog niet als je begint, bouw dan tegen het contract
  hieronder met nep-antwoorden in de tests; meld als iets niet klopt. Types staan al in `typen.ts` (van Claude).

## Server-API (contract)
```ts
// GET    /api/wachtwoorden                     → BekendWachtwoord[]  (vaakst werkend eerst)
// POST   /api/wachtwoorden        body { wachtwoord } → 204 | 400 { melding }   (eigen wachtwoord, max 128 tekens)
// DELETE /api/wachtwoorden?wachtwoord=<w>&afzender=<a?> → 204 | 404
// GET/PUT /api/instellingen/wachtwoorden       → WachtwoordInstellingen | PUT: 204 of 400 { fouten }
interface BekendWachtwoord { wachtwoord: string; afzender: string | null; categorie: number | null; keren: number; laatst: string; eigen: boolean }
interface WachtwoordInstellingen { aan: boolean; maxKandidaten: number /* 1–50 */ }
```
Wachtwoorden zijn gevoelig: **nooit** in de URL-balk/route, console of localStorage. In de tabel standaard
verborgen (••••) met een oogje per rij om te tonen.

## Wat bouwen
1. **Instellingen**: tabblad **Wachtwoorden**:
   - schakelaar "Wachtwoorden onthouden en automatisch proberen" (`aan`) en "Maximaal proberen" (1–50);
   - formulier "Eigen wachtwoord toevoegen";
   - tabel: wachtwoord (verborgen), afzender (of "iedereen"), keren gewerkt, laatst, label "eigen"; per rij **Verwijderen**.
2. Lege tabel: "Nog geen wachtwoorden. Werkt een wachtwoord bij afspelen, dan komt het hier."

## Tests (vitest)
- Tabel toont rijen met verborgen wachtwoord; oogje toont het.
- Toevoegen stuurt POST met `{ wachtwoord }`; verwijderen stuurt DELETE met ge-encode parameters.
- Instellingen opslaan; 400 toont de veldmelding.
