# Bevindingen en prioriteiten NZBStreamer

Bron: `bevindingen.docx`. De opdrachten zijn geordend van noodzakelijk naar bewust buiten scope. De oorspronkelijke Must-have-items staan bovenaan; aanvullende wensen volgen daarna.

## Uitvoeringsstatus

- Documentconversie: afgerond; afbeeldingen zijn opgenomen onder `docs/bevindingen-afbeeldingen/`.
- Afgerond: live voortgang in de downloadwachtrij (WP 6B).
- Gedeeltelijk afgerond: instellingen/plugins (WP 2), Meilisearch (WP 1), overzichten (WP 3), muziek (WP 4), verbruik (WP 5), performance logging (WP 6C) en Spot toevoegen (WP 6A); de resterende punten staan per werkpakket.
- Per werkpakket wordt hieronder vastgelegd wat is aangepast, welke commit erbij hoort en welke punten nog openstaan.
- Er staan geen expliciete Don’t-items in de bron. Nieuwe ideeën buiten deze scope worden niet als opdracht beschouwd.

## Must — eerst uitvoeren

### 1. Instellingen en plugin-architectuur (WP 2)
- Scheid serverinstellingen, gebruikersvoorkeuren en plugininstellingen.
- Beperk serverinstellingen en serverstatus tot admins; maak clientinstellingen per gebruiker instelbaar.
- Groepeer serverinstellingen voor verbindingen, achtergrondtaken, centrale blacklist, wachtwoorden, TMDB-posters en Usenet-controle.
- Ondersteun server- en clientinstellingen voor plugins: ondertitels, boekenlezer, JellyStreamer, muziek, trailers en wensenlijst.
- Geef schermen een versleepbare indeling en sla de posities automatisch op in een cookie.

**Uitgevoerd:** instellingen-, plugin- en statuspagina’s geven ook bij rechtstreeks openen alleen toegang aan beheerders; API-autorisatie is server-side afgedwongen. Pluginvoorkeuren hebben nu een schema per plugin en worden per account in SQLite opgeslagen en meegenomen in accountback-ups. De pagina “Mijn pluginvoorkeuren” beheert deze keuzes. Boekenlezer (lezen), trailers (tonen), muziek (autoplay) en ondertitels (voorkeurstalen) ondersteunen persoonlijke keuzes; zonder accounts blijven de bestaande browservoorkeur of serverinstelling gelden. Plugininstellingen houden gewone waarden in plugin-JSON en geheimen apart. **Open:** JellyStreamer heeft nog geen passende persoonlijke voorkeur; de server/clientgroepen voor alle algemene instellingen zijn nog niet geordend. Een versleepbare indeling en cookie-opslag bestonden al. **Commits:** `fdf9e38`, `16aaed3`, `b181c39`.

### 2. Zoeken en samenvoegen met Meilisearch (WP 1)

**Referentiearchitectuur:** [jellyfin-plugin-meilisearch](https://github.com/arnesacnussem/jellyfin-plugin-meilisearch/tree/main). Herbruikbare ideeën: configureerbare URL/API-sleutel en gezondheidsstatus, gebufferde update- en verwijderwachtrijen, een begrensde zoektijd met fallback en herindexering via een tijdelijke index plus atomische swap. De NZBstreamer-integratie moet aansluiten op de eigen SQLite/FTS5-zoeker en pluginarchitectuur.
- Gebruik Meilisearch als optionele zoeklaag voor zoektermen, filters, sortering en fuzzy matching.
- Val bij uitval automatisch terug op de bestaande databasezoekopdracht.
- Importeer bestaande spots bij activatie, indexeer nieuwe headers in batches en verwijder verlopen spots uit de index.
- Gebruik fuzzy matching om verwante releases slimmer te groeperen.

**Uitgevoerd:** optionele Meilisearch-instelling en status in het beheerscherm; URL en indexnaam worden in de serverinstellingen bewaard, de API-sleutel in `secrets.json` en `MEILI_URL`/`MEILI_MASTER_KEY` kunnen beide overschrijven. Zoekopdrachten met ondersteunde filters gebruiken fuzzy search en hydrateren gewone spotresultaten uit SQLite; bij fouten en niet-ondersteunde zoekopties blijft SQLite de fallback. Relevantie, datum, titel en grootte kunnen via Meilisearch worden gesorteerd. Spotkoppen en verwijderingen gaan in batches naar Meilisearch. Een volledige herindexering bouwt een tijdelijke index op en wisselt die atomisch om; een opvallend kleinere lokale database voorkomt een onbedoelde indexvervanging. Providerretentie verwijdert oude spots in batches en meldt de verwijderingen aan Meilisearch. Nieuwe beeld- en muziekspots kunnen met een strenge fuzzy-score aan een bestaande groep worden gekoppeld. De referentie is hierboven vastgelegd. **Open:** Meilisearch zelf moet apart worden gehost. Jaartal-, gegroepeerde en persoonlijke zoekfilters blijven op SQLite; het Meilisearch-resultaattotaal is geschat en kan nog verborgen spots meetellen. Fuzzy groepering is beperkt tot 20 beeld- en muziekspots per syncbatch; die limiet en score moeten met echte data worden afgestemd. **Commits:** `7228da6`, `3db515d`.

### 3. Overzichten voor alles, series en muziek (WP 3)
- Versnel het Alles-overzicht door efficiënt de eerste 50 resultaten over categorieën op te halen.
- Toon bij series het aantal unieke series naast het totaal aantal spots en voeg een filter “Toon alleen series” toe.
- Groepeer muziekreleases van hetzelfde album over audioformaten heen; onderzoek albumherkenning met tags en fuzzy matching.

**Uitgevoerd:** het Alles-overzicht vroeg al standaard de eerste 50 resultaten via `SpotZoekVraag` op; de index gebruikt datum- en categorie-indexen om resultaten te pagineren. De server toont bij Series nu het aantal unieke groepen naast het aantal zichtbare spots. In Alles is de URL-filter “Toon alleen series” toegevoegd. Muziekgroepen normaliseren formaten en bitrates uit titels; Meilisearch kan vergelijkbare muziektitels fuzzy koppelen. **Open:** dit gebruikt spot-/releasetitels, niet de TagLib-albumtags, omdat die pas na het openen van een release worden uitgelezen. Normalisatie en fuzzy-score moeten nog met echte releases worden afgestemd; telling en filter zijn ook nog niet met productiedata geverifieerd. **Commits:** `6b2fdaa`, `b016939`, `d803418`.

### 4. Muziek afspelen en audio converteren (WP 4)
- Vervang de preview van 30 seconden door volledig afspelen.
- Voeg autoplay toe, standaard ingeschakeld.
- Converteer ongeschikte audioformaten zoals DTS en WAV server-side naar browservriendelijk AAC of Opus.

**Uitgevoerd:** de afspeellijst speelt volledige tracks; de losse 30-secondenknoppen zijn verwijderd. Autoplay staat standaard aan en is instelbaar in de speler; de keuze wordt in een cookie onthouden. De muziekplugin zet niet-browserbestanden zoals DTS en WAV met ffmpeg om naar Opus tijdens het afspelen. ffmpeg is aanwezig in deze ontwikkelomgeving. **Open:** de doelserver moet ook ffmpeg hebben; conversie is daar nog niet uitgevoerd of gecontroleerd. **Commits:** `8d97350`, `696b12e`.

### 5. Verbruik en snelheid tonen (WP 5)
- Toon vóór het instellingenicoon de huidige maximale snelheid en het download- en uploadvolume van vandaag.
- Toon bij aanklikken een pop-up met uitgebreidere statistieken.
- Voeg het totale upload- en downloadverbruik toe aan de serverstatuspagina.

**Uitgevoerd:** de serverstatus had al live snelheid en totalen. De bovenbalk toont nu actuele download- en uploadsnelheid; aanklikken opent een grafiek met de pieksnelheid sinds het laden en de totalen van vandaag. **Open:** NZBstreamer heeft geen ingestelde snelheidslimiet; als “maximale snelheid” een configureerbare limiet betekent, vraagt dat een aparte instelling en snelheidsbegrenzer. **Commit:** `0ee1299`.

![Voorbeeld van snelheid en dataverkeer in de bovenbalk](bevindingen-afbeeldingen/afbeelding-1.png)

![Voorbeeld van een compacte statusweergave](bevindingen-afbeeldingen/afbeelding-2.png)

![Voorbeeld van de uitgebreide statistieken](bevindingen-afbeeldingen/afbeelding-3.png)

## Should — na de Must-items

### 6. Live voortgang in de downloadwachtrij (WP 6B)
Werk de voortgang van actieve downloads live bij op de pagina Gedownload/Wachtrij, zonder de pagina te verversen.

**Uitgevoerd:** de pagina ververst de downloadstatus via React Query elke 2 seconden zolang een download actief is; zonder actieve downloads is de interval 10 seconden. De wachtrij toont fase, percentage en voortgangsbalk. **Open:** de opdracht is al afgedekt door polling; pushupdates via SSE/WebSocket zijn niet nodig voor de gevraagde werking. **Commit:** `1b7d276`.

![Mockup van de downloadwachtrij](bevindingen-afbeeldingen/afbeelding-4.png)

## Could — alleen als er ruimte is

### 7. Performance logging (WP 6C)
Leg trage acties, queries en API-aanroepen vast, inclusief waar mogelijk de oorzaak, zodat knelpunten gericht onderzocht kunnen worden.

**Uitgevoerd:** API-aanroepen die minstens één seconde duren worden als waarschuwing in het persistente serverlogboek opgeslagen, met methode, routetemplate, HTTP-status en duur. Streamroutes en querystrings worden uitgesloten. SQLite-spotzoekopdrachten loggen vanaf 250 ms categorie, pagina en groepsmodus. Meilisearch-zoekacties en indexeringsbatches loggen vanaf één seconde; een volledige herindexering vanaf vijf seconden logt ook het aantal spots. Het bestaande beheerlogboek kan de meldingen filteren en downloaden. **Open:** overige databasequery’s en achtergrondtaken worden nog niet afzonderlijk gemeten. **Commits:** `3846448`, `916ebb0`, `d36dd29`.

### 8. Plugin voor “Spot toevoegen” (WP 6A)
Maak “Spot toevoegen” een zelfstandige plugin. Toon de knop en pagina alleen wanneer de plugin geïnstalleerd en ingeschakeld is.

**Uitgevoerd:** de NZBstreamer-webclient toont de menuoptie en pagina alleen als de plugin `spottoevoegen` bereikbaar is via de pluginproxy; de pagina laadt de plugininterface in. De Start-bron is `D:\Project\Start-plugin\src\Start\Start\Plugins\spottoevoegen`: een Python/Flask-plugin die Spotnet-artikelen RSA-ondertekent en via NNTP publiceert, met ondersteuning voor NZB/bestanden en ngPost. **Open:** NZBstreamer start native .NET-pluginprocessen en kan deze Python-plugin niet rechtstreeks draaien. De backend, configuratie, dependencies en interface moeten nog naar een NZBstreamer-plugin worden overgezet; de frontend verwacht daarvoor `GET /beschikbaar`, `GET /` en de bijbehorende gebruikersroutes in het manifest. **Commit:** `b7d5c31`.

![Voorbeeld voor de plugin “Spot toevoegen”](bevindingen-afbeeldingen/afbeelding-5.png)
