# SmartAdmin-integratie

De eigenaar heeft het gebruik van de aangekochte template in het privéproject expliciet goedgekeurd. De brontemplate blijft in `HTML-template/` en door `.gitignore` buiten Git; vóór openbaar maken worden de aankoopvoorwaarden opnieuw gecontroleerd.

## Overgenomen onderdelen

- Startpunt: `HTML-template/React/React/SmartAdmin-Seed/TS/`.
- SmartAdmin SCSS-componenten staan in `web/src/assets/sass/` en worden vanuit `web/src/main.tsx` ingeladen.
- De iconensprite staat in `web/public/icons/sprite.svg`; de service worker cachet deze mee voor offline navigatie.
- Bootstrap 5.3.8 en Sass 1.77.6 worden door Vite gebruikt om de template-SCSS te compileren.
- De templatekleurmodus is donker, passend bij de bestaande schermcomponenten; het globale frame gebruikt SmartAdmin `app-wrap`, `app-header`, `app-sidebar`, `app-body` en `app-content`.

## Bestaande NZBstreamer-functies behouden

De bestaande `useRoute`-hashroutes, QueryClient, schermcomponenten, NZB-openknop, serverstatus, upload/drop, spelerlogica, PWA-updatebanner en sneltoetshulp blijven de bron van gedrag. SmartAdmin levert de vormgeving en shell; de demo-router, demo-inhoud, account-/profielmenu's, dashboards en niet gebruikte templatebibliotheken zijn niet meegenomen.

Navigatie-items blijven Spots, Bibliotheek, Downloads, Overzicht, Plugins en Instellingen. Desktop toont de vaste zijbalk; onder de SmartAdmin-lg-grens wordt deze een inklapbaar menu met `aria-expanded` en toetsenbordbedienbare knoppen. De backdrop is decoratief voor screenreaders. De detailactiezone is bij de spotmetadata geplaatst volgens `docs/opdrachten/091-start-layout-mapping.md`.

## Build

Vite verwerkt de Sass-bestanden; de gebruikte navigatiesprite wordt vanuit `web/public/` meegeleverd. De map `HTML-template/` wordt niet door het buildproces gekopieerd. Verificatie op 2026-12-07: `pwsh build.ps1 -Snel` — 353 NUnit-tests en 128 webtests geslaagd, lint en productiebuild geslaagd; drie bestaande Oxlint-waarschuwingen blijven staan in SpotDetail en Posters.

## Schil uit de template (2026-12-07, opdracht 043 stap 1)
- Alle stijlen van de template staan in `web/src/assets/sass`; menu, bovenbalk, voettekst, logo en indelingscontext
  zijn uit de template gekopieerd naar `web/src/sa` en aangepast (eigen menu in `sa/layouts/data.ts`).
- Demoschermen, grafieken, agenda en demodata zijn niet meegenomen.
- Terug naar de versie van daarvoor: tag `backup-voor-smartadmin`.
- Volgende stappen: lichte kleuren in onze schermen, categorieën met aantallen in het menu, zoekbalk bovenin.
