# Verslag opdracht 072

## Punt 1 — Panelen verslepen

Alle ComponentCard-panelen kunnen via hun titelbalk worden verplaatst. De volgorde wordt per route en paneelcontainer in localStorage bewaard; de detailpagina behoudt haar bestaande kolomindeling. Dit stond al in de code en is eerder gecontroleerd met de volgordetest en TypeScript-check. Commit: zie deze wijziging.

## Punt 2 — Detailpagina: lege posterfooter verborgen zodat poster en Reacties aansluiten.

De lege Card.Footer onder de poster wordt verborgen; zodra die footer badges bevat blijven die zichtbaar. De CSS-fix was al aanwezig.


## Punt 3 — Bovenbalkicoon forceert "Verversen & Nieuwe spots ophalen".

De bovenbalk roept /api/spots/sync aan, toont de lopende status en ververst de spots- en meldingsgegevens. De componenttest was al uitgevoerd.


## Punt 4 — Usenet-volledigheidsregel op de detailpagina is instelbaar en standaard uit.

Instellingen → Weergave bevat de schakelaar voor beschikbaarheidscontrole, standaard uit. Uitgeschakeld verbergt zowel de regel als de controleknop.


## Punt 5 — Paneelknoppen zijn instelbaar: minimaliseren standaard aan, schermvullend standaard uit.

Instellingen → Weergave beheert de knoppen. ComponentCard past wijzigingen direct toe.


## Punt 6 — Transparantie van het spelerlaadscherm is instelbaar.

Instellingen → Speler biedt een transparantieschuif van 0–85%; de standaard is 45%. De tekst blijft volledig leesbaar.


## Punt 7 — Ontbrekende-bibliotheekmelding is een sluitbare popover naast de actieknoppen.

De melding zweeft boven de knop, heeft een sluitknop en linkt naar Instellingen → Bibliotheek; de knoppenrij blijft compact.


## Punt 8 — Zeven project-eigen thema-varianten toegevoegd; bestaande thema's en lichte/donkere modus behouden.

Smart Default, Dark Elegance, Ultra Light, Google Skin, PixelSmash, Glass en MaterialDesign zijn als eigen CSS-kleurvarianten toegevoegd. De bestaande thema's zijn behouden en elke nieuwe variant werkt in lichte en donkere modus; er is geen SmartAdmin-template gekopieerd.


## Punt 9 — Servermap kan vrij worden ingevoerd of via de servermapkiezer worden gekozen.

Bibliotheekinstellingen en wizard bieden vrij typen én Bladeren. De serverroute toont mapnamen, slaat reparse points over en gebruikt dezelfde beheerrechten als instellingen.


## Punt 10 — Centrale blacklist heeft het gevraagde standaardadres en ververst bij serverstart en dagelijks.

Nieuwe instellingen gebruiken https://spotlist.store/spotnet/blacklist.xml. De server ververst na startup en vervolgens dagelijks; handmatig bijwerken blijft beschikbaar.


## Punt 11 — Film-/serieomschrijving staat in de spotlijst zonder extra TMDB-aanroep per spot.

TMDB-zoekresultaten worden per genormaliseerde titel/jaar en taal in de SQLite-cache bewaard. De bestaande batchroute /api/spots/info levert de omschrijving mee voor maximaal 50 zichtbare spots; er is geen extra TMDB-aanroep per spot.


## Punt 12 — Logo heeft meer ruimte tussen afspeelicoon en tekst.

De gedeelde logoweergave gebruikt meer tussenruimte tussen het icoon en NZBstreamer.


## Punt 13 — Eerste-keer-wizard heeft een eigen restyling en subtiele achtergrondanimatie.

De wizard kreeg een eigen kaart, merkregel, stapvoortgang en bewegende kleurachtergrond. De zeven stappen en opslaglogica zijn behouden; animatie respecteert prefers-reduced-motion.

<<<<<<< HEAD
## Punt 14 — Wizard-imports

Niet afgerond. De eerste wizardstap heeft nog geen importoptie. De bestaande versleutelde export/import API kan niet veilig worden gekoppeld zonder eerst een preview- en selectiecontract te maken; catalogusdownloads hebben ook nog geen ondertekende catalogus. Plugin-doelenkeuze ontbreekt. De sleutel blijft bewust een eigenaarskeuze. Deze lacunes blijven in docs/nog-te-doen.md staan; geen onvolledige importflow toegevoegd.
=======

## Punt 15 — Browserrooktest doorloopt de eerste-startwizard en bereikt een testspot in de speler; echte videostream blijft praktijktest.

deploy/browser-smoke.mjs vult de eerste-startwizard in, onderschept een testspot en navigeert via Afspelen naar de webspeler. De smoke-test is tegen een tijdelijke AOT-publicatie uitgevoerd; hij streamt geen echte video. De volledige testresultaten staan in docs/opdrachten/071-verslag.md.


## Punt 14 — Wizard-imports

Niet afgerond. De eerste wizardstap heeft nog geen importoptie. De bestaande versleutelde export/import API kan niet veilig worden gekoppeld zonder eerst een preview- en selectiecontract te maken; catalogusdownloads hebben ook nog geen ondertekende catalogus. Plugin-doelenkeuze ontbreekt. De sleutel blijft bewust een eigenaarskeuze. Deze lacunes blijven in docs/nog-te-doen.md staan; geen onvolledige importflow toegevoegd.

## Punt 15 — Browserrooktest doorloopt de eerste-startwizard en bereikt een testspot in de speler; echte videostream blijft praktijktest.

deploy/browser-smoke.mjs vult de eerste-startwizard in, onderschept een testspot en navigeert via Afspelen naar de webspeler. De smoke-test is tegen een tijdelijke AOT-publicatie uitgevoerd; hij streamt geen echte video. De volledige testresultaten staan in docs/opdrachten/071-verslag.md.

## Punt 16 — AGPL-3.0 voorbereiden


## Punt 14 — Wizard-imports

Niet afgerond. De eerste wizardstap heeft nog geen importoptie. De bestaande versleutelde export/import API kan niet veilig worden gekoppeld zonder eerst een preview- en selectiecontract te maken; catalogusdownloads hebben ook nog geen ondertekende catalogus. Plugin-doelenkeuze ontbreekt. De sleutel blijft bewust een eigenaarskeuze. Deze lacunes blijven in docs/nog-te-doen.md staan; geen onvolledige importflow toegevoegd.

## Punt 15 — Browserrooktest doorloopt de eerste-startwizard en bereikt een testspot in de speler; echte videostream blijft praktijktest.

deploy/browser-smoke.mjs vult de eerste-startwizard in, onderschept een testspot en navigeert via Afspelen naar de webspeler. De smoke-test is tegen een tijdelijke AOT-publicatie uitgevoerd; hij streamt geen echte video. De volledige testresultaten staan in docs/opdrachten/071-verslag.md.

## Punt 16 — AGPL-3.0 voorbereiden

LICENSE bevat de ongewijzigde AGPL-3.0-tekst van GNU. THIRD-PARTY-NOTICES.md maakt duidelijk dat de commerciële SmartAdmin-webclient buiten deze licentie valt en niet zonder licentiecontrole openbaar of herdistribueerbaar is. npm-audit van productieafhankelijkheden vond 76 MIT, 2 Apache-2.0, 1 BSD-3-Clause, 1 0BSD en 1 MIT-or-CC0 component, plus ApexCharts met een custom licentie-URL en de private SmartAdmin-app als UNLICENSED. NuGet-metadata confirms TagLibSharp 2.3.0 declares LGPL-2.1-only, so compatibility with AGPL-3.0 requires legal review. ApexCharts has a custom license URL; see THIRD-PARTY-NOTICES.md. De SmartAdmin-licentie moet eigenaar/jurist controleren vóór publicatie; de repository is niet openbaar gemaakt.

## Punt 17 — CONTRIBUTING.md

Korte bijdragegids toegevoegd met bouw- en testcommando's, commitstijl, vertrouwelijke gegevens en de grens rond de commerciële SmartAdmin-template. De repo blijft privé; verdere licentiecontrole staat nog open.