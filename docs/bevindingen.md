# Bevindingen en prioriteiten NZBStreamer

Bron: `bevindingen.docx`. De opdrachten zijn geordend van noodzakelijk naar bewust buiten scope. De oorspronkelijke Must-have-items staan bovenaan; aanvullende wensen volgen daarna.

## Uitvoeringsstatus

- Documentconversie: afgerond; afbeeldingen zijn opgenomen onder `docs/bevindingen-afbeeldingen/`.
- Alle functionele werkpakketten: open.
- Per werkpakket wordt hieronder vastgelegd wat is aangepast, welke commit erbij hoort en welke punten nog openstaan.
- Er staan geen expliciete Don’t-items in de bron. Nieuwe ideeën buiten deze scope worden niet als opdracht beschouwd.

## Must — eerst uitvoeren

### 1. Instellingen en plugin-architectuur (WP 2)
- Scheid serverinstellingen, gebruikersvoorkeuren en plugininstellingen.
- Beperk serverinstellingen en serverstatus tot admins; maak clientinstellingen per gebruiker instelbaar.
- Groepeer serverinstellingen voor verbindingen, achtergrondtaken, centrale blacklist, wachtwoorden, TMDB-posters en Usenet-controle.
- Ondersteun server- en clientinstellingen voor plugins: ondertitels, boekenlezer, JellyStreamer, muziek, trailers en wensenlijst.
- Geef schermen een versleepbare indeling en sla de posities automatisch op in een cookie.

**Uitgevoerd:** instellingen-, plugin- en statuspagina’s geven nu ook bij rechtstreeks openen in de browser alleen toegang aan beheerders; API-autorisatie was al server-side afgedwongen. De app had al voorkeuren per gebruiker en versleepbare panelen met cookie-opslag. **Open:** controleer de configuratie van elk genoemde plugin (ondertitels, boekenlezer, JellyStreamer, muziek, trailers en wensenlijst) op expliciete server- en clientopties; maak ontbrekende opties aan en groepeer de instellingen volgens de opdracht.

### 2. Zoeken en samenvoegen met Meilisearch (WP 1)
- Gebruik Meilisearch als optionele zoeklaag voor zoektermen, filters, sortering en fuzzy matching.
- Val bij uitval automatisch terug op de bestaande databasezoekopdracht.
- Importeer bestaande spots bij activatie, indexeer nieuwe headers in batches en verwijder verlopen spots uit de index.
- Gebruik fuzzy matching om verwante releases slimmer te groeperen.

**Uitgevoerd:** nog niets. **Open:** optionele service, indexbeheer, synchronisatie, zoekfallback en groeperingsintegratie.

### 3. Overzichten voor alles, series en muziek (WP 3)
- Versnel het Alles-overzicht door efficiënt de eerste 50 resultaten over categorieën op te halen.
- Toon bij series het aantal unieke series naast het totaal aantal spots en voeg een filter “Toon alleen series” toe.
- Groepeer muziekreleases van hetzelfde album over audioformaten heen; onderzoek albumherkenning met tags en fuzzy matching.

**Uitgevoerd:** nog niets. **Open:** queryoptimalisatie, telling/filter en albumgroepering.

### 4. Muziek afspelen en audio converteren (WP 4)
- Vervang de preview van 30 seconden door volledig afspelen.
- Voeg autoplay toe, standaard ingeschakeld.
- Converteer ongeschikte audioformaten zoals DTS en WAV server-side naar browservriendelijk AAC of Opus.

**Uitgevoerd:** de afspeellijst speelt volledige tracks; de losse 30-secondenknoppen zijn verwijderd. Autoplay staat standaard aan en is instelbaar in de speler; de keuze wordt in een cookie onthouden. **Open:** server-side conversie van niet-browservriendelijke bronnen zoals DTS naar AAC of Opus.

### 5. Verbruik en snelheid tonen (WP 5)
- Toon vóór het instellingenicoon de huidige maximale snelheid en het download- en uploadvolume van vandaag.
- Toon bij aanklikken een pop-up met uitgebreidere statistieken.
- Voeg het totale upload- en downloadverbruik toe aan de serverstatuspagina.

**Uitgevoerd:** de serverstatus had al live snelheid en totalen. De bovenbalk toont nu actuele download- en uploadsnelheid; aanklikken opent een grafiek met de pieksnelheid sinds het laden en de totalen van vandaag. **Open:** NZBstreamer heeft geen ingestelde snelheidslimiet; als “maximale snelheid” een configureerbare limiet betekent, vraagt dat een aparte instelling en snelheidsbegrenzer.

![Voorbeeld van snelheid en dataverkeer in de bovenbalk](bevindingen-afbeeldingen/afbeelding-1.png)

![Voorbeeld van een compacte statusweergave](bevindingen-afbeeldingen/afbeelding-2.png)

![Voorbeeld van de uitgebreide statistieken](bevindingen-afbeeldingen/afbeelding-3.png)

## Should — na de Must-items

### 6. Live voortgang in de downloadwachtrij (WP 6B)
Werk de voortgang van actieve downloads live bij op de pagina Gedownload/Wachtrij, zonder de pagina te verversen.

**Uitgevoerd:** nog niets. **Open:** live updates voor actieve downloads.

![Mockup van de downloadwachtrij](bevindingen-afbeeldingen/afbeelding-4.png)

## Could — alleen als er ruimte is

### 7. Performance logging (WP 6C)
Leg trage acties, queries en API-aanroepen vast, inclusief waar mogelijk de oorzaak, zodat knelpunten gericht onderzocht kunnen worden.

**Uitgevoerd:** nog niets. **Open:** meetinstrumentatie en beheerweergave.

### 8. Plugin voor “Spot toevoegen” (WP 6A)
Maak “Spot toevoegen” een zelfstandige plugin. Toon de knop en pagina alleen wanneer de plugin geïnstalleerd en ingeschakeld is.

**Uitgevoerd:** nog niets. **Open:** pluginextractie, registratie en UI-visibility.

![Voorbeeld voor de plugin “Spot toevoegen”](bevindingen-afbeeldingen/afbeelding-5.png)
