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

## Uitgevoerde migratie

- `Posters.tsx` had geen productie-import meer; de oude component, test en stylesheet zijn verwijderd.
- `detail`, `instellingen`, `plugins`, `bibliotheek` en `status` staan nu onder `views/oud`; `views/oud/index.tsx` blijft tijdelijk de bestaande URL's afhandelen.
- De SABnzbd-wachtrij staat onder `views/downloads/sabnzbd`, de speler onder `views/speler/components`, spotweergave-instellingen onder `views/spots/filterState` en de wizard onder `views/setup`.
- Alle imports zijn bijgewerkt; `web/src/schermen` bevat geen gevolgde bronbestanden meer. De routebrug `views/oud` blijft staan om bestaande paden te behouden en kan later scherm voor scherm in eigen routes worden opgesplitst.

De gevraagde opschoning van `web/src/schermen` is daarmee klaar. Eventuele verdere vernieuwing van de oude schermcode is een apart vervolg.
