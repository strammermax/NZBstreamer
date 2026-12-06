# Opdracht 032: installeerbaar (PWA) en goed op telefoon/tablet

**Voor:** Codex (alleen `web/`). **Server:** niets nodig (de server serveert `wwwroot` met terugval op index.html).

## Wat
1. **Web-app-manifest** (`web/public/manifest.webmanifest`): naam NZBstreamer, korte naam, eigen pictogrammen
   (192 en 512 px, zelf gemaakt, geen SmartAdmin- of Start-afbeeldingen), `display: standalone`, themakleur uit het
   donkere thema. Link in `index.html`, plus `theme-color` en `apple-touch-icon`.
2. **Service worker**: alleen de app-schil (HTML/JS/CSS/pictogrammen) cachen; **nooit** `/api/…` cachen (streams,
   instellingen). Bij een nieuwe versie een melding "Nieuwe versie — vernieuwen". Eigen kleine code of
   `vite-plugin-pwa`, wat het eenvoudigst blijft.
3. **Mobiel**: lijst en posters bruikbaar vanaf 360 px breed; zijbalk wordt een uitklapmenu; knoppen minstens 44 px
   hoog; speler op volle breedte; geen horizontaal scrollen.

## Tests (Vitest)
- manifest bestaat en heeft de verplichte velden;
- service worker cachet geen `/api/`-adressen (unit-test van de routeerfunctie);
- bij smalle breedte (matchMedia-mock) verschijnt de menuknop i.p.v. de zijbalk.

## Klaar als
`pwsh build.ps1 -Snel` groen; lokaal committen, niet pushen.
