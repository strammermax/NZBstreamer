# Voorstel: VobSub-OCR en NZBstreamer-plugin voor Jellyfin

Dit document is een ontwerp voor punt 13 van opdracht 058. Er is geen OCR-tool, Jellyfin-package of externe sleutel
geïnstalleerd of gedistribueerd.

## VobSub → SRT

VobSub bestaat uit een `.idx`-index en een binaire `.sub`-bitmapstroom. Alleen tekstherkenning is nodig; er hoeft geen
video te worden omgezet.

Voorgestelde pipeline:

1. De server herkent alleen geldige gekoppelde `.idx`/`.sub`-bestanden die bij de release horen.
2. De bestaande subtitle-interface vraagt één taal/track tegelijk op en levert een begrensde bitmapstream aan een
   adapter. Padnamen en OCR-uitvoer blijven in een tijdelijke map onder de datamap.
3. Een vervangbare OCR-adapter maakt tekst en tijdcodes; onzekere pagina's krijgen een lage confidence en worden niet
   stilzwijgend als betrouwbare ondertiteling aangeboden.
4. SRT wordt gecachet op hash van beide bronbestanden, taal en OCR-configuratie. Bij annuleren of een fout blijft de
   oorspronkelijke VobSub beschikbaar.
5. In de speler verschijnt OCR als aparte bron. De gebruiker kan resultaat downloaden of als WebVTT afspelen.

Aanbevolen procesgrenzen: maximale bron 256 MiB, maximale duur 30 minuten, time-out per track en expliciete
annulering. Nooit OCR uitvoeren tijdens de web-requestthread; taakstatus hoort bij de download-/wachtrijroutes.

## Jellyfin-plugin

De Jellyfin-plugin hoort op de Jellyfin-host te draaien. Hij mag geen Jellyfin-code of serverbinary meeleveren.

- Een achtergrondservice vraagt de NZBstreamer-server om metadata en beschikbare trailers via een versieerbare API.
- Een Jellyfin-serverplugin is geschikter dan een clientplugin voor zoeken en achtergrondtaken. Introdetectie of
  afspelen aanpassen is een aparte fase en vraagt compatibiliteitstests tegen iedere ondersteunde Jellyfin-major.
- De plugin gebruikt een apart beperkt API-token; wachtwoorden en TMDB-sleutels blijven op NZBstreamer.
- Updates komen via een beheerdersinstallatie in Jellyfin. De NZBstreamer-plugin-updater installeert geen Jellyfin-code.
- Eerst alleen zoeken en trailerlinks tonen. Introdetectie, automatisch opslaan en het wijzigen van Jellyfin-afspeelgedrag
  blijven buiten de eerste versie.

## Open keuzes die implementatie blokkeren

1. Welke OCR-engine en wrapper worden ondersteund en gedistribueerd? Inzet via systeemprogramma voorkomt bundeling,
   maar maakt versiebeheer en foutmeldingen serverafhankelijk. Tesseract is Apache-2.0; de IDX/SUB-demuxer en
   tijdcodewrapper moeten apart op licentie en onderhoud worden gekozen.
2. Welke talen en kwaliteitsgrens gelden voor een eerste versie? OCR op bitmapondertitels verschilt sterk per font,
   taal en beeldkwaliteit.
3. Welke Jellyfin-major/minor is de minimale ondersteunde hostversie en hoe lang worden oudere majors ondersteund?
4. Onder welke licentie wordt de Jellyfin-plugin aangeboden? De NZBstreamer-projectlicentie is nog niet gekozen.
5. Mag de Jellyfin-plugin buiten het officiële plugin-catalogus worden geleverd, of moet distributie via de catalogus
   plaatsvinden?

Advies voor eerste versie: systeemgeïnstalleerde OCR zonder bundeling, alleen zoeken/trailerlinks in een losse
Jellyfin-serverplugin, één gekozen Jellyfin-major en een beperkte set Europese talen. Dit is nog geen besluit; daarom
begint de bouw pas nadat die keuzes vaststaan.
