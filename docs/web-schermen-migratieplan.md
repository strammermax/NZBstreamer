# Migratieplan voor `web/src/schermen`

## Doel

Verwijder verouderde schermen pas nadat elk actief scherm en elke import een vervanger heeft in de huidige `web/src/views`-structuur. De productiebuild en tests moeten na elke verhuisstap blijven slagen.

## Huidige aanpak

- `web/src/views/oud/index.tsx` bestaat en laadt nog `SpotDetail`, `Instellingen`, `Plugins`, `Bibliotheek` en `ServerStatus` uit `schermen`.
- Andere actieve oude schermen: `Downloads` (SABnzbd-wachtrij), `Speler` en `InstallatieWizard`.
- Gedeelde voorkeurhelpers in `schermen/posters` en `schermen/speler` worden door de huidige spots- en detailweergaven gebruikt.
- Voorafgaand aan een verwijdering moeten alle imports, routeverwijzingen, dynamische imports en tests worden nagezocht; mapnamen alleen bewijzen niet dat code verouderd is.

## Uitvoering in kleine stappen

1. Maak voor ieder bestand onder `schermen` een lijst van importerende bestanden en routegebruikers met `rg`.
2. Label elk bestand als actief, ongebruikt of onduidelijk. Behandel onduidelijke bestanden als actief.
3. Verplaats alleen ongebruikte componenten naar een tijdelijke archiefmap buiten de productiebundel, één groep per commit. Verwijder exports en styles pas als de zoekresultaten leeg zijn.
4. Controleer na iedere groep `npm run build`, `npm test` en `npm run lint`; controleer ook `git diff --check`.
5. Verwijder de tijdelijke archiefmap pas na een aparte controle dat geen route, test of plugin ernaar verwijst.

## Uitgevoerde inventaris en conclusie

`Posters.tsx` had geen productie-import meer; de huidige spotweergave bevat het zoeken en de filters. De oude component, zijn test en stylesheet zijn daarom verwijderd. De rest van de bestanden heeft nog route- of helperimports en blijft staan tot die schermen één voor één naar `views` zijn gemigreerd. `web/src/schermen/nzb` bevat geen bestanden.
