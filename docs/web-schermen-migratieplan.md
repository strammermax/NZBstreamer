# Migratieplan voor `web/src/schermen`

## Doel

Verwijder verouderde schermen pas nadat elk actief scherm en elke import een vervanger heeft in de huidige `web/src/views`-structuur. De productiebuild en tests moeten na elke verhuisstap blijven slagen.

## Huidige aanpak

- `web/src/schermen/instellingen/Instellingen.tsx` bevat het huidige instellingenoverzicht en wordt nog als route gebruikt. Dit is geen oud scherm en mag niet worden verwijderd.
- Bestanden onder `web/src/schermen/speler` bevatten de speler die nog in detailweergaven wordt gebruikt. Dit is eveneens actieve code.
- `web/src/views` bevat de huidige routeweergaven; `web/src/views/oud` bestaat niet.
- Voorafgaand aan een verwijdering moeten alle imports, routeverwijzingen, dynamische imports en tests worden nagezocht; mapnamen alleen bewijzen niet dat code verouderd is.

## Uitvoering in kleine stappen

1. Maak voor ieder bestand onder `schermen` een lijst van importerende bestanden en routegebruikers met `rg`.
2. Label elk bestand als actief, ongebruikt of onduidelijk. Behandel onduidelijke bestanden als actief.
3. Verplaats alleen ongebruikte componenten naar een tijdelijke archiefmap buiten de productiebundel, één groep per commit. Verwijder exports en styles pas als de zoekresultaten leeg zijn.
4. Controleer na iedere groep `npm run build`, `npm test` en `npm run lint`; controleer ook `git diff --check`.
5. Verwijder de tijdelijke archiefmap pas na een aparte controle dat geen route, test of plugin ernaar verwijst.

## Huidige conclusie

De instellingen- en spelerbestanden zijn actief. Op basis van deze inventaris is er nog geen onderbouwde groep die veilig verwijderd kan worden. De volgende stap is de bestandsgewijze importinventaris; er wordt nu geen schermcode verwijderd.
