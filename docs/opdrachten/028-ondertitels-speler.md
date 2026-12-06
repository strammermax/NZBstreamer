# Opdracht 028: ondertitels in de speler

**Voor:** Codex (alleen `web/`). **Server:** klaar (5.6, eerste stap), zie `docs/api-spots.md` → Ondertitels.

## Wat
In `web/src/schermen/speler/Speler.tsx`:
1. Haal `GET /api/nzb/{id}/ondertitels` op (type `Ondertitel` in `typen.ts`). Per ondertitel een
   `<track kind="subtitles" src="/api/nzb/{id}/ondertitel?bestand=…" srclang={taal ?? undefined} label={label}>`.
   Let op: `bestand` met `encodeURIComponent`.
2. Een keuzemenu **"Ondertitels"** naast de speler: "Uit" + elke ondertitel. Keuze zet de `mode` van de juiste
   `textTrack` op `showing`, de rest op `disabled`.
3. Standaard: is er een Nederlandse (`taal === 'nl'`) en staat de voorkeur aan, dan die aan. De voorkeur
   ("Ondertitels standaard aan", standaardtaal nl/en/uit) bewaren met de bestaande `voorkeuren.ts` (localStorage mag:
   dit is geen geheim).
4. Geen ondertitels: menu verbergen. Fout bij ophalen: menu verbergen, speler blijft werken.

## Tests (Vitest)
- tracks worden gemaakt met juist gecodeerde `src`, `srclang` en `label`;
- Nederlands gaat standaard aan als de voorkeur aan staat, niet als hij uit staat;
- keuze "Uit" zet alle tracks op `disabled`;
- lege lijst / fout → geen menu.

## Klaar als
`pwsh build.ps1 -Snel` groen; lokaal committen, niet pushen.
