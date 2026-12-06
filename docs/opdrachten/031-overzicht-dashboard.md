# Opdracht 031: overzichtsscherm (dashboard)

**Voor:** Codex (alleen `web/`). **Server:** niets nieuws; alles bestaat al (typen in `typen.ts`).

## Wat
Breid het statusscherm (`schermen/status/ServerStatus.tsx`) uit tot één overzicht met kaarten:
1. **Server**: versie en gezondheid (`/api/health`) — bestaat al.
2. **Spots**: aantal en laatste sync (`/api/spots/sync` status, zoals de zijbalk), knop "Nu synchroniseren".
3. **Plugins**: per plugin draait/fout/herstarts (`/api/plugins/status`), link naar het pluginscherm.
4. **Bibliotheek**: aantal items en hoeveel automatisch (`/api/bibliotheek`); "niet ingesteld" → link naar instellingen.
5. **Usenet-check**: laatste uitslagen (`/api/beschikbaarheid`) — bestaat al, in een kaart zetten.
6. Elke kaart laadt los (eigen laad-/foutstatus): één fout breekt de rest niet. Elke 30 s verversen zolang het scherm
   zichtbaar is (`refetchInterval` + `document.visibilityState`).

## Tests (Vitest)
- alle kaarten tonen hun gegevens; één API-fout geeft alleen in die kaart een melding;
- knop synchroniseren doet `POST /api/spots/sync`;
- "niet ingesteld" bij de bibliotheek (409/leeg) toont de link.

## Klaar als
`pwsh build.ps1 -Snel` groen; lokaal committen, niet pushen.
