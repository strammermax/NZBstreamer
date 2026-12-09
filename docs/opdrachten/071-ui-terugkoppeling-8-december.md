# 071 - UI-terugkoppeling van de eigenaar (8 december)

Verzameling kleinere bugs en wensen uit `docs/nog-te-doen.md` (sectie "Claude (webclient, controle, uitrol)",
items van 8 december). Werk van boven naar beneden af; is iets niet duidelijk genoeg om te bouwen, noteer dat in
het verslag en ga door met het volgende punt. Elk punt is een eigen commit.

## 1. Bug: Bureaubladmeldingen-schakelaars bewegen niet

`web/src/layouts/components/topbar/components/NotificationDropdown.tsx`: de schakelaars "Nieuwe spots" en
"Gevonden wensen" reageren niet zichtbaar op een klik. Vermoeden: `zetInstelling` roept
`vraagBrowserMeldingToestemming()` (een `await Notification.requestPermission()`) aan in een async handler; als de
browser daardoor de user-gesture-context verliest, reject/hangt de permissiepromise, en omdat de checkbox
`checked={instellingen.nieuweSpots}` volledig controlled is, springt hij terug naar de oude stand. Controleer dit,
en zorg in elk geval dat **uitzetten** (geen permissie nodig) altijd meteen werkt; voor **aanzetten** de permissie
synchroner aanvragen (bijvoorbeeld los van de async state-update) zodat de browser het nog als directe
gebruikersactie herkent.

## 2. "Cast en regie" layout op de titelpagina

Zie `web/src/views/detail/CastEnMeer.tsx` (of de juiste titelpagina-component). De eigenaar gaf een screenshot
door waarop de poster/afbeelding boven het paneel afgesneden/verkeerd uitgelijnd oogt naast de kop "Cast en
regie". Zoek uit wat er precies mis is (breakpoint, overflow, flex/grid-regel) en herstel de uitlijning.

## 3. Alle panelen versleepbaar en hun positie onthouden

Nu zijn alleen bepaalde panelen (bijv. op het dashboard) versleepbaar. De eigenaar wil:
- Op de detailpagina is ook de bovenste poster/afbeelding-paneel versleepbaar, net als de andere panelen eronder.
- **Alle** panelen op de hele site versleepbaar, niet alleen op specifieke schermen.
- De versleepte positie wordt per scherm onthouden (bewaren in `localStorage`, net zoals andere
  weergave-voorkeuren in dit project al gebeurt, bijvoorbeeld `weergaveInstellingen.ts`).

Zoek eerst uit welk bestaand mechanisme de huidige versleepbare panelen gebruikt (waarschijnlijk een
SmartAdmin/jQuery-UI-sortable-laag of een losse React-wrapper) en brei dat generiek door naar alle
`ComponentCard`/paneel-achtige containers, in plaats van per scherm iets eigens te bouwen.

## 4. Geen witruimte tussen posterpaneel en "Reacties" op de detailpagina

Op de detailpagina staat een rand/witruimte tussen het posterpaneel en het eronder liggende "Reacties"-paneel.
Vermoedelijk heeft het posterpaneel een footer (lege ruimte) die dat veroorzaakt. Verwijder die ruimte zodat de
panelen strak op elkaar aansluiten, zoals in de rest van de layout.

## 5. Bug (lijkt incidenteel): "De NZB kon niet worden opgehaald" bij Boeken

Bij een Boeken-spot ("Computer Idee - 2026 alle HQ-versies") toonde het tabblad "Boeken" op de detailpagina soms
de melding "De NZB kon niet worden opgehaald.", en bij een volgende poging werkte het gewoon. Zoek uit of dit een
race condition, timeout, of cache-probleem is in het ophalen/parsen van de NZB voor de inhoudsopgave, en of er een
retry of duidelijkere foutmelding nodig is.

## 6. Icoon "Spots geforceerd verversen" in de bovenbalk

Naast de bestaande iconen (instellingen/helderheid/schermvullend/bel/help) een icoon toevoegen waarmee je spots
geforceerd opnieuw ophaalt bij de server, ongeacht de normale ververscyclus. Er bestaat al iets vergelijkbaars als
taakbalk-knop met tekst "Verversen & Nieuwe spots ophalen" — gebruik die naam en dat gedrag als uitgangspunt voor
het icoon/de tooltip in de webclient.

## 7. "Compleet · 100% / Nu controleren" instelbaar maken

Op de detailpagina (tabblad met bestandscontrole) staat een regel "Compleet · 100%" met een knop "Nu
controleren". Maak hiervan een instelling (aan/uit) in Instellingen → Weergave (of een logische plek daarin),
**standaard uit**. Staat de instelling uit, dan blijft deze regel/knop verborgen.

## 8. Paneel-knoppen (minimaliseren/schermvullend) instelbaar

De ⊖ (minimaliseren) en ▢ (schermvullend) knoppen rechtsboven in elk paneel:
- Schermvullend-knop: standaard **niet** beschikbaar/zichtbaar, instelbaar aan/uit in Instellingen → Weergave
  (standaard uit).
- Minimaliseer-knop: standaard **wel** beschikbaar, ook instelbaar aan/uit.

## 9. Speler-laadscherm: transparante achtergrond, instelbaar

Het "Wordt voorbereid…"-laadscherm van de speler (achtergrondafbeelding van de film, met tekst erover) moet een
halftransparante achtergrond krijgen in plaats van de huidige volledig ondoorzichtige. De mate van transparantie
moet instelbaar zijn in Instellingen → Speler.

## 10. Bibliotheek-hint als echte popover

De melding "Stel eerst de bibliotheekmap en het serveradres in. Naar Instellingen → Bibliotheek" (naast de
Afspelen/In bibliotheek-knoppen op de detailpagina) staat er nu lelijk bij: inline tekst die om de knoppen heen
wrapt. Maak hiervan een echte, zwevende popover boven/naast de knop, in de stijl van SmartAdmin's "Dismissible
popover" (zie https://getwebora.com/smartadmin/html/ui-popovers.html voor het patroon — Bootstrap's eigen
Popover-component, die SmartAdmin/react-bootstrap al aanbiedt).

## 11. Thema's/kleuren uitbreiden

Het huidige themapalet (Default/Nebula/Olive/Solar/Lunar/Night/Aurora/Earth/Flare/Storm) mag beter. Bekijk de
officiële SmartAdmin-demo op https://smartadmin-react.firebaseapp.com/#/dashboard/analytics (rechtsboven, het
tandwiel-icoon → "Layout Options" → "SmartAdmin Skins": Smart Default, Dark Elegance, Ultra Light, Google Skin,
PixelSmash, Glass, MaterialDesign) en kijk of (een deel van) die kleurstellingen te matchen of over te nemen zijn
voor dit project, zonder de HTML-template zelf te kopiëren (die blijft privé).

## 12. Veld "Map op de server": typen én kiezen

Het instellingenveld voor een map op de server (bibliotheek-/downloadmap) moet **beide** ondersteunen: vrij
typen (ook een netwerkpad zoals `\\nas\...`) én een map kiezen via een folder-picker-knop ernaast, in de stijl
van SmartAdmin's "File Browser"-veld (knop "Browse..." naast het padveld). Let op: een `<input type="file"
webkitdirectory>` werkt alleen voor de map van de **browser**, niet van de **server** — dit moet een eigen
mapkiezer worden die de serverbestandssysteem-structuur toont (via een bestaande of nieuwe server-endpoint),
niet de bestandsdialoog van de browser zelf.

## 13. Centrale blacklist: standaardadres en automatisch verversen

Bij de instelling "Centrale blacklist" (adres van de centrale Spotnet-blacklist): standaardadres instellen op
`https://spotlist.store/spotnet/blacklist.xml`, en de lijst automatisch laten verversen bij elke serverstart,
naast de bestaande handmatige "Nu bijwerken"-knop.

## 14. Omschrijving in de spots-lijstweergave — eerst uitzoeken

Vraag van de eigenaar: kan de filmomschrijving getoond worden in de lijstweergave van de spots (naast titel,
cijfer, grootte, enz.) zonder dat dit extra TMDB-aanroepen per spot kost? Zoek eerst uit:
- Of de server de TMDB-respons al lokaal cachet (zodat herhaalde verzoeken niet opnieuw bij TMDB uitkomen).
- Of de omschrijving meegenomen kan worden in de bestaande batch-aanroep `/api/spots/info` (al gebruikt voor de
  cijfers), in plaats van een nieuwe aanroep per spot.

Bouw pas als dit duidelijk is; beschrijf de conclusie in het verslag, ook als je besluit het (nog) niet te
bouwen.

## Niet in deze opdracht

- Opdracht 069 (Bazarr) en 070 (wensenlijst als spots) staan al als eigen opdrachten; niet hier opnieuw doen.
- De Jellyfin-plugin (`JellyfinNZBReciever`, nieuwe eigen repo) staat los genoteerd in `docs/nog-te-doen.md` en is
  geen onderdeel van deze opdracht.

## Testen

`npx tsc -b`, `npm run lint` (0 fouten) en `npm run build` moeten groen blijven in `web/`; voeg bij nieuwe
instellingen/gedrag een test toe. Werk `docs/nog-te-doen.md` bij: vink een punt af of verwijder het zodra het is
opgelost, en noteer per punt kort wat er is gebouwd of waarom niet in `docs/opdrachten/071-verslag.md`.
