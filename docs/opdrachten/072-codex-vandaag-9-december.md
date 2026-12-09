# 072 - Opdracht voor Codex (9 december)

Verzameling punten die vandaag lokaal te bouwen/testen zijn, zonder echte newsserver, LXC/Proxmox
of een ontbrekend screenshot. Werk van boven naar beneden af; is iets niet duidelijk genoeg om te
bouwen, noteer dat in het verslag en ga door met het volgende punt. Elk punt is een eigen commit.

## 1. Alle panelen versleepbaar en hun positie onthouden

Nu zijn alleen bepaalde panelen (bijv. op het dashboard) versleepbaar. De eigenaar wil:
- Op de detailpagina is ook de bovenste poster/afbeelding-paneel versleepbaar, net als de andere
  panelen eronder.
- **Alle** panelen op de hele site versleepbaar, niet alleen op specifieke schermen.
- De versleepte positie wordt per scherm onthouden (bewaren in `localStorage`, zoals andere
  weergave-voorkeuren in dit project al gebeurt, bijvoorbeeld `weergaveInstellingen.ts`).

Zoek eerst uit welk bestaand mechanisme de huidige versleepbare panelen gebruikt en brei dat
generiek door naar alle `ComponentCard`/paneel-achtige containers, in plaats van per scherm iets
eigens te bouwen.

## 2. Geen witruimte tussen posterpaneel en "Reacties" op de detailpagina

Op de detailpagina staat een rand/witruimte tussen het posterpaneel en het eronder liggende
"Reacties"-paneel. Vermoedelijk heeft het posterpaneel een footer (lege ruimte) die dat
veroorzaakt. Verwijder die ruimte zodat de panelen strak op elkaar aansluiten, zoals in de rest
van de layout.

## 3. Icoon "Spots geforceerd verversen" in de bovenbalk

Naast de bestaande iconen (instellingen/helderheid/schermvullend/bel/help) een icoon toevoegen
waarmee je spots geforceerd opnieuw ophaalt bij de server, ongeacht de normale ververscyclus. Er
bestaat al iets vergelijkbaars als taakbalk-knop met tekst "Verversen & Nieuwe spots ophalen" —
gebruik die naam en dat gedrag als uitgangspunt voor het icoon/de tooltip in de webclient.

## 4. "Compleet · 100% / Nu controleren" instelbaar maken

Op de detailpagina (tabblad met bestandscontrole) staat een regel "Compleet · 100%" met een knop
"Nu controleren". Maak hiervan een instelling (aan/uit) in Instellingen → Weergave (of een
logische plek daarin), **standaard uit**. Staat de instelling uit, dan blijft deze regel/knop
verborgen.

## 5. Paneel-knoppen (minimaliseren/schermvullend) instelbaar

De ⊖ (minimaliseren) en ▢ (schermvullend) knoppen rechtsboven in elk paneel:
- Schermvullend-knop: standaard **niet** beschikbaar/zichtbaar, instelbaar aan/uit in
  Instellingen → Weergave (standaard uit).
- Minimaliseer-knop: standaard **wel** beschikbaar, ook instelbaar aan/uit.

## 6. Speler-laadscherm: transparante achtergrond, instelbaar

Het "Wordt voorbereid…"-laadscherm van de speler (achtergrondafbeelding van de film, met tekst
erover) moet een halftransparante achtergrond krijgen in plaats van de huidige volledig
ondoorzichtige. De mate van transparantie moet instelbaar zijn in Instellingen → Speler.

## 7. Bibliotheek-hint als echte popover

De melding "Stel eerst de bibliotheekmap en het serveradres in. Naar Instellingen → Bibliotheek"
(naast de Afspelen/In bibliotheek-knoppen op de detailpagina) staat er nu lelijk bij: inline tekst
die om de knoppen heen wrapt. Maak hiervan een echte, zwevende popover boven/naast de knop, in de
stijl van SmartAdmin's "Dismissible popover" (zie
https://getwebora.com/smartadmin/html/ui-popovers.html voor het patroon — Bootstrap's eigen
Popover-component, die SmartAdmin/react-bootstrap al aanbiedt).

## 8. Thema's/kleuren uitbreiden

Het huidige themapalet (Default/Nebula/Olive/Solar/Lunar/Night/Aurora/Earth/Flare/Storm) mag
beter. Bekijk de officiële SmartAdmin-demo op
https://smartadmin-react.firebaseapp.com/#/dashboard/analytics (rechtsboven, het tandwiel-icoon →
"Layout Options" → "SmartAdmin Skins": Smart Default, Dark Elegance, Ultra Light, Google Skin,
PixelSmash, Glass, MaterialDesign) en kijk of (een deel van) die kleurstellingen te matchen of
over te nemen zijn voor dit project, zonder de HTML-template zelf te kopiëren (die blijft privé).

## 9. Veld "Map op de server": typen én kiezen

Het instellingenveld voor een map op de server (bibliotheek-/downloadmap) moet **beide**
ondersteunen: vrij typen (ook een netwerkpad zoals `\\nas\...`) én een map kiezen via een
folder-picker-knop ernaast, in de stijl van SmartAdmin's "File Browser"-veld (knop "Browse..."
naast het padveld). Let op: een `<input type="file" webkitdirectory>` werkt alleen voor de map
van de **browser**, niet van de **server** — dit moet een eigen mapkiezer worden die de
serverbestandssysteem-structuur toont (via een bestaande of nieuwe server-endpoint), niet de
bestandsdialoog van de browser zelf.

## 10. Centrale blacklist: standaardadres en automatisch verversen

Bij de instelling "Centrale blacklist" (adres van de centrale Spotnet-blacklist): standaardadres
instellen op `https://spotlist.store/spotnet/blacklist.xml`, en de lijst automatisch laten
verversen bij elke serverstart, naast de bestaande handmatige "Nu bijwerken"-knop.

## 11. Omschrijving in de spots-lijstweergave — eerst uitzoeken

Vraag van de eigenaar: kan de filmomschrijving getoond worden in de lijstweergave van de spots
(naast titel, cijfer, grootte, enz.) zonder dat dit extra TMDB-aanroepen per spot kost? Zoek eerst
uit:
- Of de server de TMDB-respons al lokaal cachet (zodat herhaalde verzoeken niet opnieuw bij TMDB
  uitkomen).
- Of de omschrijving meegenomen kan worden in de bestaande batch-aanroep `/api/spots/info` (al
  gebruikt voor de cijfers), in plaats van een nieuwe aanroep per spot.

Bouw pas als dit duidelijk is; beschrijf de conclusie in het verslag, ook als je besluit het (nog)
niet te bouwen.

## 12. Logo "NZBstreamer": meer ruimte tussen icoon en tekst

Op o.a. de wizard-header en andere plekken waar het logo (afspeel-icoon + "NZBstreamer"-tekst)
staat: meer witruimte tussen het icoon en de tekst.

## 13. Eerste-keer-wizard (060) restylen

De wizard ziet er nog niet uit. Herstijl 'm op basis van SmartAdmin's landingspagina
https://getwebora.com/smartadmin/html/landing.html#contact (incl. de bewegende
achtergrondanimatie) — niet de hele pagina overnemen, alleen de look (achtergrondanimatie,
stijlelementen); de wizardstappen zelf (volgorde, velden, logica) blijven ongewijzigd.

## 14. Import-instellingen zichtbaar maken en afmaken (060)

Op het "Welkom"-scherm (stap 1 van 7) staat nu alleen een "Verder"-knop. Voeg daar een zichtbare
optie toe om instellingen te importeren, die naar de bestaande importflow leidt (zie screenshot
eigenaar, 9 december). De basis (`test.json`-import met settings/secrets, downloadmap, SABnzbd en
plugin-ZIP-instellingen) werkt al — nog ontbrekend, zie ook `opdrachten/060-verslag.md`:
- Catalogus uit de releases van `strammermax/NZBstreamer` laten kiezen in de eerste wizardstap,
  in plaats van alleen een losse `test.json`.
- Versleutelde export toevoegen als optie naast de bestaande import in die wizardstap.
- Plugin-doelenkeuze bij het importeren (welke plugins mee-importeren/activeren).
- De ondertekeningssleutel voor de export blijft een keuze van de eigenaar — alleen de structuur
  klaarzetten, niet zelf een sleutel verzinnen of invullen.

## 15. Geautomatiseerde smoke-test van wizard tot afspelen

Bouw, als dat haalbaar is, een geautomatiseerde smoke-test op bestaande test-/nepdata
(`InrichtingTestBestand.cs`, `web/src/api/nep.ts`) in plaats van een echte Usenet-account: wizard
doorlopen, instellingen zetten, zoeken, en een nep-/testrelease "afspelen" tot aan de speler.
Beschrijf in het verslag hoe ver je komt, ook als een volledige end-to-end-test niet lukt.

## 16. Licentie voorbereiden (AGPL-3.0)

`LICENSE`-bestand toevoegen (eigenaar koos AGPL-3.0, 8 december), met een duidelijke
uitzondering/vermelding voor de meegeleverde webclient (SmartAdmin, betaalde template — niet
onder AGPL, niet zomaar open source). Controleer ook of alle gebruikte afhankelijkheden
(NuGet/npm) met AGPL samengaan en noteer eventuele uitzonderingen in het verslag. Nog niet de repo
zelf openbaar zetten — dat is een beslissing van de eigenaar.

## 17. Bijdragegids (CONTRIBUTING.md)

Korte richtlijnen voor eventuele externe bijdragers: hoe te bouwen/testen (verwijs naar bestaande
scripts), commit-stijl, en welke delen niet open source zijn i.v.m. de SmartAdmin-licentie.

## 18. LXC-hostscript bouwen (nog niet testen)

`deploy/lxc/install.sh` en `deploy/lxc/nzbstreamer.service` bestaan al (opdracht 063) en draaien
*in* de container, maar er is nog geen hostscript dat op Proxmox zelf de LXC-container aanmaakt
en de installatie erin start. Neem `D:\Project\Start-plugin\src\Start\deploy\lxc\maak-lxc.sh` 1:1
als patroon (`pct create` + code naar de container pushen + `install.sh` aanroepen) en pas het aan
voor NZBstreamer (containernaam, paden, poorten). De eigenaar wil dit script later ook indienen
bij community-scripts.org/scripts (ProxmoxVE Community Scripts) — sluit dus qua vorm/stijl aan bij
hun bestaande scripts.

Je kunt dit script hier alleen **schrijven**, niet echt testen (geen LXC-runtime op deze
Windows-werkplek) — de echte test op de Proxmox-hosts van de eigenaar (192.168.1.97/.98/.99)
blijft bij de eigenaar. Beschrijf in het verslag wat je hebt gebouwd en wat nog getest moet worden.

## Niet in deze opdracht

- Echte film afspelen/doorspoelen, SABnzbd/Jellyfin/Emby/Kodi/Plex-integraties, LXC/Linux op
  echte doelomgevingen: vereisen een echte newsserver/hardware, blijft bij de eigenaar.
- "Cast en regie"-layoutbug op de titelpagina: wacht nog op het ontbrekende screenshot van de
  eigenaar.
- MSI-wizard (068): bij Claude, werkt inmiddels end-to-end; wacht op een praktijktest door de
  eigenaar.
- Opdracht 069 (Bazarr) en 070 (wensenlijst als spots) staan al als eigen opdrachten; niet hier
  opnieuw doen.
- De Jellyfin-plugin (`JellyfinNZBReciever`, nieuwe eigen repo) staat los genoteerd in
  `docs/nog-te-doen.md` en is geen onderdeel van deze opdracht.
- Privé-e-mailadres uit de commitgeschiedenis verwijderen: git-geschiedenis herschrijven is
  risicovol, dat stem ik eerst af met de eigenaar.

## Testen

`npx tsc -b`, `npm run lint` (0 fouten) en `npm run build` moeten groen blijven in `web/`; voeg bij
nieuwe instellingen/gedrag een test toe. Werk `docs/nog-te-doen.md` bij: vink een punt af of
verwijder het zodra het is opgelost, en noteer per punt kort wat er is gebouwd of waarom niet in
`docs/opdrachten/072-verslag.md`.

Zoals altijd: lokaal committen, niet pushen (Claude pusht).
