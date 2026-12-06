# Opdracht 025 — Webclient: automatische bibliotheek (PvA 5.4)

## Doel
De bibliotheek vult zichzelf: nieuwe films en afleveringen van de laatste N dagen komen er automatisch in (beste versie
volgens de releasevoorkeur), en wat automatisch kwam verdwijnt na die periode weer. Met de hand toegevoegd blijft staan.

## Werkwijze
- Na 024. Eerst `(bezig: codex 025)` bij 5.4 in het PvA en lokaal committen. **Alleen `web/`**, lokaal committen, niet pushen.
- Klaar = `pwsh build.ps1 -Snel` groen; melden. Geen nieuwe npm-pakketten. Typen in `typen.ts` (Claude):
  `BibliotheekInstellingen` (nu met `automatisch`, `terugkijkDagen`, `maxPerRonde`) en `BibliotheekItem` (met `groep`, `automatisch`).

## Server-API (bestaat)
- `GET/PUT /api/instellingen/bibliotheek` `{ map, basisUrl, automatisch, terugkijkDagen, maxPerRonde }` → 204;
  400 `{ fouten: { map?, basisUrl?, terugkijkDagen?, maxPerRonde?, automatisch? } }` (automatisch aan zonder map/adres = fout).
- De server draait de automatische ronde zelf na elke spot-sync; de client hoeft niets te starten.
- `GET /api/bibliotheek` → items met `automatisch: true|false`.

## Wat bouwen
1. **Instellingen → Bibliotheek** uitbreiden: schakelaar *Automatisch toevoegen*, *Terugkijkperiode (dagen)* (1–365),
   *Maximaal per ronde* (1–100), met uitleg: "Na elke spot-ophaalronde zet de server nieuwe films en afleveringen van de
   laatste N dagen in de bibliotheek (beste versie volgens Instellingen → Release). Automatisch toegevoegde items gaan er
   na N dagen weer uit; wat je zelf toevoegt blijft." Velden voor periode en maximum alleen tonen als automatisch aan staat.
2. **Bibliotheekscherm** (uit 023): per regel een label *automatisch* of *zelf toegevoegd*, en een filter
   (alles / automatisch / zelf).
3. Bestaande instellingen (map, adres) bij opslaan meesturen: de PUT vervangt alles.

## Tests (Vitest)
- Schakelaar verbergt/toont de extra velden; opslaan stuurt alle vijf velden.
- Fout `automatisch` uit de server staat bij de schakelaar.
- Label en filter in de lijst.

## Niet doen
- Geen wijzigingen buiten `web/`; `typen.ts` alleen lezen.
