# Fase 9.4 — route- en responsivecontrole

Op 2026-12-07 gecontroleerd met Chrome headless tegen Vite op `localhost:5173`.

| Route | Desktop 1440px | Mobiel 390px | Resultaat |
|---|---:|---:|---|
| Posters | ✓ | ✓ | Zoeken, categorieën, subfilters en synchronisatie zichtbaar; geen horizontale overflow |
| Spotdetail | ✓ | ✓ | Route opent; detail-API gaf 502 omdat de server niet actief was |
| NZB-detail | ✓ | ✓ | Route opent; API-afhankelijke inhoud bleef laden door ontbrekende server |
| Speler | ✓ | ✓ | Spelerbediening en terugactie renderen; API-inhoud niet beschikbaar |
| Bibliotheek | ✓ | ✓ | Foutstatus voor onbereikbare API zichtbaar |
| Downloads | ✓ | ✓ | SABnzbd-foutstatus zichtbaar |
| Overzicht | ✓ | ✓ | Onafhankelijke laad-/foutstatussen zichtbaar |
| Instellingen | ✓ | ✓ | Instellingentabs renderen; serverdata niet beschikbaar |
| Plugins | ✓ | ✓ | Pluginbeheer en laadstatus renderen; serverdata niet beschikbaar |

De route-smokecontrole mat `scrollWidth === clientWidth` voor alle routes en beide breedtes. Het mobiele hoofdmenu werd met Enter geopend (`aria-expanded=true`), een navigatielink bracht de app naar Instellingen en sloot het menu (`aria-expanded=false`).

## Screenshots

Posters op desktop:

![Posters op desktop](fase9-desktop.png)

Posters op 390px mobiel:

![Posters op mobiel](fase9-mobiel.png)

De eerste mobiele screenshotcontrole vond een te brede bovenbalk en een naar beneden gezakt hulpsymbool. De compacte bovenbalk is aangepast; de uiteindelijke screenshot is 390px breed en zonder horizontale overflow.
