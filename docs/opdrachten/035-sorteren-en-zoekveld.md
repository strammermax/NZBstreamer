# Opdracht 035: sorteren en zoeken op titel, spotter en jaar

**Status: afgerond 2026-12-07.**

**Voor:** Codex (alleen `web/`). **Past in 9.1:** zoeken, sorteren en filteren bij elkaar, zoals in Start.
**Server:** klaar, zie `docs/api-spots.md`; `SpotVraag` in `typen.ts` heeft `veld`, `jaar`, `sorteer`, `oplopend`.

## Wat
1. Naast het zoekveld een keuze **zoeken in**: Alles / Titel / Spotter, en **Jaar** (bij Jaar gaat de invoer als `jaar`,
   niet als `q`; "2010" of "2005-2010").
2. Een **sorteerkeuze**: Datum (nieuwste/oudste), Titel (A-Z/Z-A), Omvang (grootste/kleinste), Afzender (A-Z/Z-A),
   Cijfer (hoog/laag).
3. Keuzes in de route (zoals de andere filters), pagina terug naar 1 bij een wijziging, sortering onthouden.
4. Zoeken op acteur hoort er nog niet bij (server kan dat nog niet).

## Tests
De juiste parameters gaan mee; jaar gaat niet als `q`; wijzigen zet pagina 1; sortering blijft bewaard.

De zoek- en sorteerkeuzes staan in de URL en worden bij terugnavigeren hersteld. Jaarbereik gaat als `jaar`; sortering blijft lokaal bewaard. Pagina's beginnen opnieuw bij 1 na een wijziging. `pwsh build.ps1 -Snel`: 355 NUnit-tests en 132 webtests geslaagd, productiebuild geslaagd; lint met vier bestaande waarschuwingen. Lokaal committen, niet pushen.
