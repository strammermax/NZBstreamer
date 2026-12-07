# Functioneel overzicht: Start (Loek) en onze Start-plugins

Gemaakt door de PC (lokaal model qwen2.5-coder:14b) op 2026-12-06. In eigen woorden; geen code of teksten van Loek.
Doel: per pagina weten welke functies NZBstreamer moet hebben (vergelijk met docs/pva.md en docs/instellingen.md).

## Start (Loek)

### Community

- **Functie**: Toont een forum met onderwerpen en berichten. *Server:* Haalt forumdata op van de server en toont deze in een lijst.
- **Functie**: Laat gebruiker een nieuw onderwerp of bericht plaatsen. *Server:* Verzendt het nieuwe onderwerp of bericht naar de server en toont een bevestiging.
- **Functie**: Laat gebruiker afbeeldingen toevoegen aan een bericht. *Server:* Verzendt de afbeeldingen naar de server en toont een bevestiging.
- **Functie**: Laat gebruiker een spraakbericht opnemen of dicteren. *Server:* Verzendt het opgenomen spraak of de getypte tekst naar de server en toont een bevestiging.

### Downloads/SABnzbd

- **Functie**: Stuurt spots naar SABnzbd of downloadt NZB-bestanden | Server: Verstuurt downloadaanvragen naar server
- **Functie**: Gebruiker kan actieve downloads annuleren | Server: Verstuurt een verzoek om een download te annuleren
- **Functie**: Gebruiker kan de downloadgeschiedenis bekijken | Server: Haalt de downloadgeschiedenis op van SABnzbd
- **Functie**: Gebruiker kan bestanden naar SABnzbd sturen | Server: Verstuurt een verzoek om een bestand naar SABnzbd te pushen
- **Functie**: Gebruiker kan individuele bestanden naar SABnzbd sturen | Server: Verstuurt een verzoek om een individueel bestand naar SABnzbd te pushen

### Favoriete spotters

- **Functie**: Laadt de lijst van favoriete spotters
- **Functie**: Bewaart de lijst van favoriete spotters
- **Functie**: Controleert of een spotter in de lijst van favorieten zit
- **Functie**: Voegt of verwijdert een spotter van de lijst van favorieten
- **Functie**: Maakt een knopje aan voor een favoriete spotter
- **Functie**: Render de lijst van favoriete spotters
- **Functie**: Toont of verbergt het menu met favoriete spotters
- **Functie**: Sluit het menu met favoriete spotters

### Filters

- **Functie**: Filtert spots op basis van criteria | Instellingen: Categorieën, Subcategorieën | Server: Laadt gefilterde spots
- **Functie**: Toont geavanceerde filteropties | Instellingen: Omvang, IMDb-score, beginletter | Server: Filtert spots op basis van geselecteerde criteria
- **Functie**: Filtert spots op basis van de afzender | Instellingen: - | Server: -
- **Functie**: Wisst de afzenderfilter | Instellingen: - | Server: -

### Hoofdscherm

Hier is een nette, ontdubbelde lijst van de functies van de pagina Hoofdscherm:

- **Functie**: Toont een lijst van beschikbare spots
- **Functie**: Klikken op een spot voor details
- **Functie**: Wisselen tussen tabel en kaartenweergave
- **Functie**: Selecteren van een kaart voor batchdownload
- **Functie**: Gebruiken van Ctrl/Cmd-klik om meerdere kaarten te selecteren
- **Functie**: Stuurt een spot naar SABnzbd
- **Functie**: Downloadt het NZB-bestand van een spot
- **Functie**: Selecteren van meerdere kaarten voor batchdownload
- **Functie**: Stuurt de selectie van kaarten naar SABnzbd
- **Functie**: Filteren op een specifieke afzender
- **Functie**: Toont een overzicht van beschikbare spots | *Instellingen*: Thema, Kaart FX, Opties | *Server*: Synchroniseert met de Usenet-server voor nieuwe spots
- **Functie**: Toont een kaart met spots | *Instellingen*: Hover-effect | *Server*: Laadt kaartgegevens en update spots
- **Functie**: Toont een tabel met spots | *Instellingen*: Zichtbare velden | *Server*: Laadt tabelgegevens en update spots
- **Functie**: Toont een lijst met beschikbare content | *Instellingen*: Sorteeropties, filteropties | *Server*: Haalt content op van de Spotnet-server
- **Functie**: Klikt op "Alles 18j" om alle content van de afgelopen 18 jaar te tonen | *Server*: Haalt content van de afgelopen 18 jaar op
- **Functie**: Klikt op "Search" om een zoekfunctie te activeren | *Server*: Bereidt de server voor op een zoekopdracht
- **Functie**: Klikt op "≡ƒÆû NEW" om nieuwe content te tonen | *Server*: Haalt nieuwe content op
- **Functie**: Klikt op "≡ƒÄ» NEW" om een andere vorm van nieuwe content te tonen | *Server*: Haalt een andere vorm van nieuwe content op
- **Functie**: Klikt op "All Ratings" om alle beoordelingen te tonen | *Server*: Haalt alle beoordelingen op
- **Functie**: Klikt op "6.0+" om content met een beoordeling van 6.0 of hoger te tonen | *Server*: Haalt content met een beoordeling van 6.0 of hoger op
- **Functie**: Klikt op "7.0+" om content met een beoordeling van 7.0 of hoger te tonen | *Server*: Haalt content met een beoordeling van 7.0 of hoger op
- **Functie**: Klikt op "8.0+" om content met een beoordeling van 8.0 of hoger te tonen | *Server*: Haalt content met een beoordeling van 8.0 of hoger op
- **Functie**: Klikt op "Nieuwste eerst" om de content van nieuwste naar oudste te sorteren | *Server*: Sorteert de content op datum
- **Functie**: Klikt op "Oudste eerst" om de content van oudste naar nieuwste te sorteren | *Server*: Sorteert de content op datum
- **Functie**: Klikt op "Cijfer (10 Γ₧ö 0)" om de content van hoog naar laag beoordeling te sorteren | *Server*: Sorteert de content op beoordeling
- **Functie**: Klikt op "Cijfer (0 Γ₧ö 10)" om de content van laag naar hoog beoordeling te sorteren | *Server*: Sorteert de content op beoordeling
- **Functie**: Klikt op "Titel (A Γ₧ö Z)" om de content van A naar Z titel te sorteren | *Server*: Sorteert de content op titel
- **Functie**: Klikt op "Titel (Z Γ₧ö A)" om de content van Z naar A titel te sorteren | *Server*: Sorteert de content op titel
- **Functie**: Klikt op "Grootte (Klein Γ₧ö Groot)" om de content van klein naar groot te sorteren | *Server*: Sorteert de content op grootte
- **Functie**: Klikt op "Grootte (Groot Γ₧ö Klein)" om de content van groot naar klein te sorteren | *Server*: Sorteert de content op grootte
- **Functie**: Klikt op "Afzender (A Γ₧ö Z)" om de content van A naar Z afzender te sorteren | *Server*: Sorteert de content op afzender
- **Functie**: Klikt op "Afzender (Z Γ₧ö A)" om de content van Z naar A afzender te sorteren | *Server*: Sorteert de content op afzender
- **Functie**: Klikt op "Alle" om alle content te tonen | *Server*: Haalt alle content op
- **Functie**: Klikt op "0-9" om content met cijfers in de titel te tonen | *Server*: Haalt content met cijfers in de titel op
- **Functie**: Klikt op "Apply" om de geselecteerde filters toe te passen | *Server*: Pas de geselecteerde filters toe op de content
- **Functie**: Klikt op "Clear" om alle filters te wissen | *Server*: Wis alle filters
- **Functie**: Klikt op "Movies 143" om 143 films te tonen | *Server*: Haalt 143 films op
- **Functie**: Klikt op "Series 41" om 41 series te tonen | *Server*: Haalt 41 series op
- **Functie**: Klikt op "Music 23" om 23 muziekitems te tonen | *Server*: Haalt 23 muziekitems op
- **Functie**: Klikt op "Games 3" om 3 games te tonen | *Server*: Haalt 3 games op
- **Functie**: Klikt op "Apps 21" om 21 apps te tonen | *Server*: Haalt 21 apps op
- **Functie**: Klikt op "Books 15" om 15 boeken te tonen | *Server*: Haalt 15 boeken op
- **Functie**: Klikt op "72h" om content van de afgelopen 72 uur te tonen | *Server*: Haalt content van de afgelopen 72 uur op
- **Functie**: Klikt op "Kenji 451" om content van Kenji te tonen | *Server*: Haalt content van Kenji op
- **Functie**: Klikt op "Wasbeertje 72" om content van Wasbeertje te tonen | *Server*: Haalt content van Wasbeertje op
- **Functie**: Klikt op "chien 62" om content van chien te tonen | *Server*: Haalt content van chien op
- **Functie**: Zoeken naar content | *Instellingen*: Zoekopdracht, sortering, zoekmodus | *Server*: Verwerkt zoekopdrachten en retourneert resultaten
- **Functie**: Toon favoriete spotters | *Server*: Haalt de lijst van favoriete spotters op
- **Functie**: Toon persoonlijke filters | *Server*: Laadt de persoonlijke filters
- **Functie**: Toon geavanceerde filters | *Server*: Toont het paneel voor geavanceerde filters
- **Functie**: Toon watchlist | *Server*: Haalt de watchlist op
- **Functie**: Toon ranglijst | *Server*: Haalt de ranglijst op
- **Functie**: Verander weergavemodus | *Instellingen*: Weergavemodus | *Server*: Wijzigt de weergavemodus van de content
- **Functie**: Gebruiker kan thema's kiezen | *Instellingen*: Thema selecteren | *Server*: Thema-instellingen opslaan
- **Functie**: Gebruiker kan kaart hover-effecten kiezen | *Instellingen*: Kaart FX selecteren | *Server*: Kaart FX-instellingen opslaan
- **Functie**: Gebruiker kan instellingen en opties openen | *Instellingen*: Instellingen openen
- **Functie**: Gebruiker kan help-documentatie openen | *Instellingen*: Help openen
- **Functie**: Gebruiker kan de pagina verversen en nieuwe spots ophalen | *Server*: Nieuwe spots ophalen
- **Functie**: Gebruiker kan geavanceerd filteren toepassen | *Instellingen*: Minimale en maximale grootte, minimale IMDb-score, sortering en letterfilter | *Server*: Filtercriteria toepassen en spots filteren
- **Functie**: Toont een lijst met beschikbare categorieën
- **Functie**: Toont een tabel met beschikbare spots | *Server*: Haalt spotgegevens op en toont deze in de tabel
- **Functie**: Toont een banner voor incompleet database | *Server*: Controleert de database status en toont een banner als deze incompleet is
- **Functie**: Toont een grid-container voor alternatieve weergave | *Server*: Haalt spotgegevens op en toont deze in een grid-indeling
- **Functie**: Toont community-laserknoppen voor categorien | *Server*: Haalt community-categoriegegevens op en toont deze als knoppen
- **Functie**: Toont een health-laserbadge met statusindicator | *Server*: Controleert de systeemstatus en toont deze in de badge
- **Functie**: Toont de status van de community
- **Functie**: Toont recente spots | *Server*: Laadt en toont beschikbare spots
- **Functie**: Toont de startpagina
- **Functie**: Opent de instellingen
- **Functie**: Toont direct de hulpinformatie
- **Functie**: Sluit het hulpvenster
- **Functie**: Toont een lijst met verschillende categorieën voor content zoals series, muziek, spellen, boeken en applicaties
- **Functie**: Toont een lijst van profielen
- **Functie**: Gebruiker kan instellen binnen welke periode spots worden getoond | *Server*: Filtert spots op basis van de ingestelde periode en sorteert ze volgens de geselecteerde optie
- **Functie**: Gebruiker kan instellen welke spotters spots moeten plaatsen | *Server*: Filtert spots op basis van de geselecteerde spotters
- **Functie**: Gebruiker kan favoriete spotters toevoegen | *Server*: Voegt de geselecteerde spotters toe aan de lijst van favoriete spotters
- **Functie**: Gebruiker kan een samenvatting van de huidige filters zien
- **Functie**: Gebruiker kan een toast-notificatie zien
- **Functie**: Gebruiker kan een spot direct downloaden | *Server*: Start een directe download van de geselecteerde spot en toont de voortgang op de knop
- **Functie**: Toont een downloadbalk onderaan met voortgangsbalk, snelheid, verbindingen, resterende tijd en knoppen (pauze/hervat, stop, map openen, opnieuw downloaden) | *Server*: Verwerkt API-aanroepen voor downloadacties en statusupdates
- **Functie**: Toont een melding wanneer een bestand al gedownload is, met opties om de map te openen of opnieuw te downloaden | *Server*: Verwerkt API-aanroepen voor bestands- en mapopenen
- **Functie**: Toont een chip met de gezondheidsstatus van een download (volledig beschikbaar, deels beschikbaar, slecht, niet meer beschikbaar) | *Server*: Verwerkt API-aanroepen voor gezondheidscontrole van downloads
- **Functie**: Download NZB-bestand | *Server*: NZB-bestand downloaden
- **Functie**: NZB naar SABnzbd verzenden | *Server*: NZB naar SABnzbd verzenden
- **Functie**: Health check voor NZB-segmenten | *Server*: Controleert beschikbaarheid van NZB-segmenten op Usenet
- **Functie**: Bevestiging bij openen van externe links
- **Functie**: Gebruiker kan spots bekijken en interacteren
- **Functie**: Toont het aantal geblokkeerde posters
- **Functie**: Toont een lijst met uitgepakte muziekalbums
- **Functie**: Verwijdert uitgepakte muziekalbums | *Server*: Verwijdert albums van de server
- **Functie**: Opent de map waar de uitgepakte muziekalbums zijn opgeslagen
- **Functie**: Toont een melding als de uitgepakte muziek te groot is
- **Functie**: Toont een melding als er oude uitgepakte muziekalbums zijn die niet zijn afgespeeld
- **Functie**: Downloaden van NZB-bestanden | *Server*: NZB-bestand wordt aangevraagd en gestuurd naar de gebruiker
- **Functie**: Afbeeldingen in kaarten aanpassen aan de juiste verhouding | *Server*: Afbeeldingsverhoudingen worden berekend en opgeslagen in een cache
- **Functie**: Zoeken en filteren van inhoud op basis van resolutie, tijd en formaat | *Instellingen*: Resolutie, tijd en formaat filters | *Server*: Gezochte criteria worden toegepast op de beschikbare inhoud
- **Functie**: Categorieën en subcategorieën beheren en tonen/verbergen | *Instellingen*: Categorie zichtbaarheid | *Server*: Gebruikersinstellingen voor categorieën worden opgeslagen en toegepast
- **Functie**: Subcategorieën selecteren en filteren | *Instellingen*: Subcategorie filters | *Server*: Gezochte subcategorieën worden toegepast op de beschikbare inhoud
- **Functie**: Toont een welkomstbalk met statistieken en tips | *Server*: Haalt dagelijkse statistieken en top spotters op
- **Functie**: Toont de top 3 spotters en de optie om de periode te veranderen

### Instellingen & Weergave

- **Functie**: Toont de instellingen en weergaveopties.

### Instellingen > Achter een reverse proxy

- **Functie**: Stelt de hostnaam in voor reverse proxy | Instellingen: Hostnaam | Server: Herstart Start

### Instellingen > Algemeen

- **Functie**: Gebruiker kan instellingen voor verschillende functies in- of uitschakelen. *Instellingen:* Sorteren, Zoeken, Filters, Watchlist, Favoriete spotters, Persoonlijk filter, Ranglijst, Weergave, Thema, Kaart FX, Help, Refresh. *Server:* Instellingen worden opgeslagen en toegepast.
- **Functie**: Gebruiker kan de breedte van de scrollbalk aanpassen. *Instellingen:* Breedte scrollbalk (4-40 pixels). *Server:* Breedte wordt opgeslagen en toegepast.
- **Functie**: Gebruiker kan instellingen opslaan. *Instellingen:* Muziekmap, Precache posters, Precache details, Synchronisatie van reacties en verbindingen, Binaire verbindingen, Auto sluiten, Sluiten naar tray, Openen in browser, Terminal naar tray, Alleen lokaal, Poort, Hostnaam toestaan, Achtergrond alleen bij gebruik, Achtergrond stilte min, Filter executable. *Server:* Instellingen worden opgeslagen op de server.

### Instellingen > Directe download

- **Functie**: Gebruiker kan optie voor directe download inschakelen of uitschakelen | Instellingen: Directe download knop | Server: Instellingen worden opgeslagen op de server

### Instellingen > Exporteren

- **Functie**: Gebruiker kan instellingen exporteren naar een JSON bestand. *Instellingen:* Exporteren. *Server:* Instellingen worden opgeslagen op de server.

### Instellingen > Filter executable

- **Functie**: Gebruiker kan optie voor executable filter inschakelen of uitschakelen. *Instellingen:* Filter executable | *Server:* Instellingen worden opgeslagen op de server

### Instellingen > General

Het lijkt erop dat je een lege pagina hebt gegeven met geen specifieke aantekeningen of functionaliteiten. Als je specifieke aantekeningen of functionaliteiten wilt omzetten in een nette, ontdubbelde lijst, kun je deze hier plaatsen. Ik zal dan helpen om de lijst te maken volgens de gevraagde formaten.

### Instellingen > Geschiedenis & pre-cache

- **Functie**: Stelt de historie- en pre-cache-instellingen in. *Instellingen:* Aantal historie, Posterpopup. *Server:* Laadt historie en pre-cache.

### Instellingen > Importeren

- **Functie**: Gebruiker kan instellingen importeren vanuit een JSON bestand. *Instellingen:* Importeren *Server:* Instellingen worden opgeslagen op de server

### Instellingen > Instructies

- **Functie**: Toon en sluiten van de instructiemodal | Instellingen: - | Server: -

### Instellingen > Meldingen

- **Functie**: De gebruiker kan kiezen welke soort meldingen actief zijn. *Instellingen:* Schakel meldingen in/uit, kies categorieën voor meldingen. *Server:* Controleert de toestemming van de browser voor meldingen en verstuurt meldingen wanneer nieuwe content beschikbaar is.
- **Functie**: De gebruiker kan een testmelding ontvangen om te controleren of de meldingen werken. *Server:* Verstuurt een testmelding naar de gebruiker.

### Instellingen > Meldingen, filters & downloads

- **Functie**: Stelt instellingen in voor het opruimen van uitgepakte muziekalbums | Instellingen: Ja
- **Functie**: Stelt instellingen in voor het downloaden van muziekalbums | Instellingen: Ja

### Instellingen > Muziek

- **Functie**: Toont een keuzemenu om het aantal verbindingen voor een muziekdownload te kiezen. *Server:* Haalt het standaard aantal verbindingen op van de server en toont deze in het keuzemenu.
- **Functie**: Laadt de huidige uitgepakte muziekalbums van de server. *Server:* Haalt de huidige uitgepakte muziekalbums op van de server en toont deze in de instellingen.

### Instellingen > NZB map

- **Functie**: Gebruiker kan NZB map instellen. *Instellingen:* NZB map | *Server:* Instellingen worden opgeslagen op de server

### Instellingen > Offline

- **Functie**: Toont lokaal beschikbare spots | Server: Laadt lokaal beschikbare spots
- **Functie**: Start de helper-server | Server: Start de helper-server voor synchronisatie, reacties en downloads

### Instellingen > Opstarten

- **Functie**: Toont snelkoppelingen die kunnen worden aangezet bij het opstarten van de applicatie | Server: Haalt de huidige snelkoppelingen op van de server en toont deze in de instellingen
- **Functie**: Past de snelkoppelingen aan en bewaart deze op de server | Server: Past de snelkoppelingen aan en bewaart deze op de server
- **Functie**: Stelt in of de applicatie bij Windows opstart | Instellingen: Opstarten

### Instellingen > Opties

- **Functie**: Koppelen van SABnzbd | Instellingen: SABnzbd-gegevens
- **Functie**: Instellen van downloadknoppen | Instellingen: SAB, NZB, beide of geen knoppen
- **Functie**: Beheren van persoonlijke blokkades
- **Functie**: Bijwerken van de centrale blacklist
- **Functie**: Schakelen van bureaubladmeldingen voor nieuwe spots
- **Functie**: Toestemming van de browser om meldingen te tonen
- **Functie**: Kiezen van een thema | Instellingen: Matrix, groen, donker, licht
- **Functie**: Kiezen van een kaartformaat | Instellingen: Tabel, Landscape, Portrait
- **Functie**: Aan- of uitschakelen van animaties
- **Functie**: Verandert verbinding, categorieën, zichtbare velden en synchronisatie | Instellingen: Verbinding, categorieën, zichtbare velden, synchronisatie | Server: Slaat instellingen op en past ze toe
- **Functie**: Gebruiker kan instellingen aanpassen voor het gedrag van subcategorieën | Instellingen: Checkbox voor handmatig openen van subcategorieën | Server: Slaat de configuratie op de server op
- **Functie**: Gebruiker kan subfilters aanpassen voor verschillende categorieën | Instellingen: Selectie van categorie en checkboxen voor subfilters | Server: Slaat de subfilterinstellingen op de server op
- **Functie**: Gebruiker kan zichtbare elementen in de tabel en kaarten aanpassen | Instellingen: Checkboxen voor verschillende elementen zoals categorie-icoon, IMDb-score, reacties, etc. | Server: Slaat de zichtbare elementeninstellingen op de server op
- **Functie**: Gebruiker kan instellingen aanpassen voor lange reacties en spotreacties | Instellingen: Selectie voor het inkorten van lange reacties en plaatsing van reactievakken | Server: Slaat de reactieinstellingen op de server op
- **Functie**: Gebruiker kan instellingen aanpassen voor de community-berichten | Instellingen: Selectie voor de plaatsing van het vak voor nieuw berichten | Server: Slaat de communityinstellingen op de server op
- **Functie**: Zet de taal van de applicatie op Engels | Instellingen: Taal

### Instellingen > Overige instellingen

- **Functie**: Verberg categorieën en subcategorieën. *Instellingen:* Categorieën, Subcategorieën. *Server:* Laadt gefilterde spots.
- **Functie**: Verberg .exe-bestanden. *Server:* Filtert .exe-bestanden uit de resultaten.
- **Functie**: Stelt het aantal gelijktijdige verbindingen in. *Instellingen:* Aantal verbindingen. *Server:* Synchroniseert met de Usenet-server.

### Instellingen > Persoonlijke Blacklist

- **Functie**: Gebruiker kan een lijst met geblokkeerde posters beheren. *Instellingen:* Geblokkeerde posters. *Server:* Lijst wordt opgeslagen en toegepast.

### Instellingen > SABnzbd Koppeling

- **Functie**: Gebruiker kan SABnzbd koppeling instellen en testen. *Instellingen:* SABnzbd URL, API-sleutel, Map voor opgeslagen NZB-bestanden, Map voor directe downloads, Map voor opgeslagen muziek. *Server:* Instellingen worden opgeslagen en toegepast.

### Instellingen > Thuisserver met slaapstand

- **Functie**: Zet de server in slaapstand na inactiviteit | Server: Pauzeert synchronisatie na 15 minuten inactiviteit

### Instellingen > Verbinding instellen

- **Functie**: Stelt de Usenet-serverinstellingen in | Instellingen: Bijnaam, Server, Poort, SSL, Inloggegevens | Server: Test verbinding en opslaat instellingen

### Instellingen > Zijbalk

- **Functie**: Opent of sluit de zijbalk met categorieën en filters.

### Mapkiezer

- **Functie**: Laat de gebruiker een map kiezen

### Persoonlijke filters

- **Functie**: Gebruiker kan eigen filterprofielen samenstellen door kenmerken toe te voegen of te verwijderen. *Server:* Filterprofielen worden opgeslagen en toegepast op de zoekresultaten.

### Pluginbeheer

Het lijkt erop dat je een lege lijst hebt ontvangen voor de pagina "Pluginbeheer". Er zijn geen aantekeningen of functies vermeld die ik kan samenvoegen in een nette lijst. Als je meer informatie of aantekeningen hebt voor deze pagina, kun je die delen en ik zal er een lijst van maken zoals je hebt gevraagd.

### Ranglijst

- **Functie**: Toont de ranglijst | Instellingen: - | Server: Haalt ranglijst op van server
- **Functie**: Toont een leaderboard met gebruikers en hun statistieken | Instellingen: Periode en categorie selectie | Server: Haalt ranglijstgegevens op en verwerkt ze
- **Functie**: Toont reactieaantallen op berichten in de ranglijst | Instellingen: - | Server: Haalt reactieaantallen op van de server
- **Functie**: Gebruiker kan de top uploaders en spotters zien | Instellingen: Sorteren op data, likes of spots | Server: Ranglijst wordt opgehaald en getoond op basis van de geselecteerde sortering
- **Functie**: Gebruiker kan ranglijst openen en sluiten | Instellingen: - | Server: -

### Ranglijst 🏆

- **Functie**: Bekijken van de ranglijst van uploaders en spotters
- **Functie**: Sorteren op data, waardering of aantal spots
- **Functie**: Filteren op All-Time of de laatste 30 dagen
- **Functie**: Filteren op categorie

### SABnzbd Downloadgeschiedenis

- **Functie**: Toont de downloadgeschiedenis van SABnzbd | Server: Haalt de downloadgeschiedenis op van de SABnzbd-server

### Speler

- **Functie**: Speelt media af | Instellingen: - | Server: -

### Spotdetail

Hier is een nette, ontdubbelde lijst van de functies van de Spotdetail-pagina:

- **Functie**: Toont de omschrijving van de spot
- **Functie**: Toont de NFO-bestanden van de spot
- **Functie**: Toont de bestandenlijst van de spot
- **Functie**: Toont de reacties op de spot
- **Functie**: Klikken op de poster om die groter te bekijken
- **Functie**: Gebruiken van Vorige en Volgende om door resultaten te bladeren
- **Functie**: Stuurt een spot naar SABnzbd
- **Functie**: Downloadt het NZB-bestand van een spot
- **Functie**: Plaatsen van een reactie op een spot
- **Functie**: Lezen van reacties op een spot
- **Functie**: Blokkeren van een poster
- **Functie**: Toont gedetailleerde informatie over een specifiek spot | Server: Laadt spotdetails
- **Functie**: Toont beschrijving, bestanden en reacties van een spot | Server: Haalt spotdetails op van server
- **Functie**: Toont gedetailleerde informatie over een spot, inclusief media weergave | Server: Haalt spotdetails op en verwerkt ze
- **Functie**: Gebruiker kan een poster bekijken en klikken om deze in een volledig venster te openen
- **Functie**: Gebruiker kan navigeren door Steam-screenshots met vorige en volgende knoppen
- **Functie**: Gebruiker kan verschillende tabbladen selecteren om de beschrijving, bestanden in NZB of ruwe NFO te bekijken
- **Functie**: Gebruiker kan een downloadkeuze maken tussen NZB-bestand en SABnzbd
- **Functie**: Gebruiker kan reacties op een spot plaatsen en emoticons toevoegen
- **Functie**: Gebruiker kan de inhoud van RAR/PAR2 bestanden inspecteren | Instellingen: Automatische inspectie van RAR/PAR2 bestanden | Server: Verstuurt een verzoek om de inhoud van een RAR/PAR2 bestand te inspecteren
- **Functie**: Toont de inhoud van een NZB-bestand | Server: Haalt de bestandenlijst op uit de NZB
- **Functie**: Laat de gebruiker bestanden individueel downloaden via SABnzbd of als NZB-bestand | Server: Verstuurt downloadaanvragen naar de server
- **Functie**: Toont een knop om verborgen bestandsnamen in RAR/PAR2-archieven te onthullen | Server: Verstuurt een aanvraag om de inhoud van RAR/PAR2-archieven te inspecteren
- **Functie**: Toont de resultaten van de inspectie van RAR/PAR2-archieven | Server: Verstuurt een aanvraag om de inhoud van RAR/PAR2-archieven te inspecteren
- **Functie**: Toont een waarschuwing als een RAR-bestand beveiligd is met een wachtwoord | Server: Verstuurt een aanvraag om de inhoud van RAR/PAR2-archieven te inspecteren
- **Functie**: Toont alternatieve kwaliteiten van een spot | Server: Haalt alternatieve kwaliteiten op via API
- **Functie**: Opent een andere versie van een spot | Server: Haalt de andere versie van de spot op via API
- **Functie**: Toont muziekpreview | Server: Zoekt naar muziekpreview via iTunes API
- **Functie**: De gebruiker kan muziekalbums opslaan in een lokale muziekmap | Server: De server verwerpt de aanvraag om het album op te slaan en rapporteert de voortgang.
- **Functie**: De gebruiker kan de volledige muzieknummers van een album afspelen via de eigen nieuwsserver | Server: De server leest de NZB en RAR-headers en verwerkt de audio-bestanden voor afspelen.
- **Functie**: De gebruiker kan een wachtwoord invoeren voor gecomprimeerde muziekarchieven | Server: De server probeert de audio-bestanden te lezen met het opgegeven wachtwoord.
- **Functie**: De gebruiker kan een foutmelding ontvangen als het album niet kan worden afgespeeld | Server: De server rapporteert de fout en stopt de verwerking.
- **Functie**: De gebruiker kan een melding ontvangen als het album wordt opgeslagen | Server: De server rapporteert de status van het opslaan van het album.
- **Functie**: De gebruiker kan een melding ontvangen als het album wordt afgespeeld | Server: De server rapporteert de status van het afspelen van het album.
- **Functie**: Toont een lijst met muzieklucsjes die kunnen worden afgespeeld | Server: Haalt muzieklucsjes op van de server en bereidt ze voor om af te spelen
- **Functie**: Toont een knop om het hele muziekpakket te downloaden en uit te pakken | Server: Downloadt het hele muziekpakket en probeert het te uitpakken met behulp van 7-Zip, WinRAR of de ingebouwde Windows-uitpakker
- **Functie**: Start het uitpakken van een muziekalbum | Server: Begint het uitpakken van het album
- **Functie**: Toont de status van het uitpakken van een muziekalbum
- **Functie**: Toont de uitgepakte nummers van een muziekalbum
- **Functie**: Speelt een muzieknummer af
- **Functie**: Toont muziekfragmenten voor een spot | Server: Zoekt muziekfragmenten op de achtergrond
- **Functie**: Toont informatie over een Steam-game | Server: Haalt Steam-informatie op de achtergrond
- **Functie**: Toont een poster in een overlay
- **Functie**: Toont reactieaantallen op een specifiek bericht | Server: Haalt reactieaantallen op van de server
- **Functie**: Toont gedetailleerde informatie over een spot, inclusief beschrijving, bestanden, en trailer | Server: Haalt details op van de server en laadt deze in de UI
- **Functie**: Laadt en toont de poster van de spot | Server: Haalt de poster-url op van de server en laadt deze in de UI
- **Functie**: Toont en laadt de beschrijving van de spot | Server: Haalt de beschrijving op van de server en laadt deze in de UI
- **Functie**: Toont en laadt de bestanden die in de NZB zitten | Server: Haalt de bestandsinformatie op van de server en laadt deze in de UI
- **Functie**: Toont en laadt de reacties van de gebruikers | Server: Haalt de reacties op van de server en laadt deze in de UI
- **Functie**: Toont en laadt de trailer van de spot | Server: Haalt de trailer-url op van de server en laadt deze in de UI
- **Functie**: Toont en laadt de NFO-informatie van de spot | Server: Haalt de NFO-informatie op van de server en laadt deze in de UI
- **Functie**: Toont en laadt de regisseur van de spot | Server: Haalt de regisseur-informatie op van de server en laadt deze in de UI
- **Functie**: Toont en laadt de rating van de spot | Server: Haalt de rating-informatie op van de server en laadt deze in de UI
- **Functie**: Toont en laadt de muziekpreview van de spot | Server: Haalt de muziekpreview-url op van de server en laadt deze in de UI
- **Functie**: Toont en laadt de Steam-informatie van de spot | Server: Haalt de Steam-informatie op van de server en laadt deze in de UI
- **Functie**: Toont en laadt de 'Meer Zoals Dit' informatie van de spot | Server: Haalt de 'Meer Zoals Dit' informatie op van de server en laadt deze in de UI
- **Functie**: Toont en laadt de kwaliteitsinformatie van de spot | Server: Haalt de kwaliteitsinformatie op van de server en laadt deze in de UI
- **Functie**: Toont en laadt de castinformatie van de spot | Server: Haalt de castinformatie op van de server en laadt deze in de UI
- **Functie**: Toont en laadt de gezondheidscontrole-informatie van de spot | Server: Haalt de gezondheidscontrole-informatie op van de server en laadt deze in de UI
- **Functie**: Toont reacties op een spot | Server: Haalt reacties op van de server en toont deze in een modaal venster.
- **Functie**: Laat gebruiker een nieuwe reactie plaatsen | Server: Verzendt de nieuwe reactie naar de server en toont een bevestiging.
- **Functie**: Navigeren door zoekresultaten met pijltjestoetsen
- **Functie**: Toont details van een specifiek help-onderwerp | Server: Rendert de geselecteerde help-onderwerp met zijn secties en items.

### Watchlist

- **Functie**: Toont en beheert de watchlist. *Server:* Haalt watchlist op van server en past updates toe.
- **Functie**: Gebruiker kan zoektermen toevoegen voor spots die hij later wil bekijken. *Instellingen:* Categorie, datum, notificaties. *Server:* Watchlist wordt bijgewerkt met nieuwe spots die voldoen aan de zoektermen.
- **Functie**: Toont reactieaantallen op berichten in de watchlist. *Server:* Haalt reactieaantallen op van de server.
- **Functie**: De gebruiker kan items toevoegen aan de watchlist om later te bekijken. *Instellingen:* Voeg items toe, verwijder items, kies datum en notificatie-instellingen. *Server:* Laadt en opslaat de watchlist-items op de server.
- **Functie**: De gebruiker kan bestaande items in de watchlist bekijken en bewerken. *Server:* Haalt de watchlist-items op van de server en toont deze in de watchlist.
- **Functie**: De gebruiker kan een preview zien van bestaande spots in de database die overeenkomen met de watchlist-items. *Server:* Zoekt naar bestaande spots in de database die overeenkomen met de watchlist-items en toont deze in een preview.

### Watchlist ⭐

- **Functie**: Openen van de watchlist
- **Functie**: Bewaren van zoektermen in de watchlist
- **Functie**: Controleren op nieuwe resultaten in de watchlist
- **Functie**: Instellen van de periode en categorie voor een watchlist-item

### Zoeken

- **Functie**: Zoekt naar specifieke spots met zoekwoorden | Instellingen: Geschiedenis, Pre-cache | Server: Voert zoekopdracht uit en retourneert resultaten
- **Functie**: Zoekt op titel, acteur, spotter of jaar | Instellingen: Categorieën, filters | Server: Verstuurt zoekopdracht naar server
- **Functie**: Wisst de huidige zoekopdracht | Instellingen: - | Server: -
- **Functie**: Zoekt naar spots met een live zoekfunctie | Instellingen: - | Server: Verzenden van zoekopdrachten naar de server
- **Functie**: Zoekt door de help-onderwerpen | Instellingen: - | Server: Filtert de help-onderwerpen op basis van de zoektekst en rendert de resultaten.

## Plugin: movieserieswebspeler

### Downloads/SABnzbd

- **Functie**: Beschrijving van de Downloaded-functie
- **Functie**: Beschrijving van het lezen van PDF of CBR-bestanden
- **Functie**: Beschrijving van de "Alles verwijderen"-functie
- **Functie**: Beschrijving van de onvoltooide downloads

### Hoofdscherm

- **Functie**: Toont een beschrijving van de MovieSeriesWebSpeler-plugin.
- **Functie**: Koppeling naar alle plugininstellingen.
- **Functie**: Titel van de plugin: MovieSeriesWebSpeler.
- **Functie**: Beschrijving van de plugin: speelt films en series in Start af.
- **Functie**: Beschrijving van de plugin: FFmpeg en FFprobe helpen bij bestanden die de browser niet rechtstreeks kan afspelen.
- **Functie**: Beschrijving van de plugin: Start kan de video ook direct in VLC of PotPlayer openen.
- **Functie**: Beschrijving van de plugin: de webspeler gebruikt de meegeleverde map Plugins/_gedeeld en werkt zelfstandig.
- **Functie**: Koppeling naar de Ondertitels-plugin.
- **Functie**: Beschrijving van de plugin: met Ondertitels kan Start ook bij ingestelde diensten naar ontbrekende ondertitels zoeken.

### Instellingen > MovieSeriesWebSpeler

- **Functie**: Schakelaar om de afspeelknop bij videospots met een groene Usenet-badge te tonen | Instellingen: Knop Afspelen tonen
- **Functie**: Keuzelijst om de afspeloptie te selecteren | Instellingen: Afspelen in
  - Optie: Over Start heen
  - Optie: Kleinere pop-up
  - Optie: Eigen venster
  - Optie: Nieuw tabblad
  - Optie: VLC Media Player (Windows)
  - Optie: PotPlayer (Windows)
- **Functie**: Invoerveld om de grootte van het eigen venster in te stellen | Instellingen: Grootte van het eigen venster | Standaardwaarde: 1920 × 1080
- **Functie**: Schakelaar om bioscooptrailers tijdens het downloaden te tonen | Instellingen: Bioscooptrailers tijdens het downloaden
- **Functie**: Invoerveld om de TMDB API-sleutel of Read Access Token in te stellen | Instellingen: TMDB API-sleutel of Read Access Token
- **Functie**: Schakelaar om ook in het thuisnetwerk te downloaden | Instellingen: Downloaded ook in het thuisnetwerk

### Open in VLC of PotPlayer

- **Functie**: Beschrijving van het openen van de video in VLC of PotPlayer
- **Functie**: Beschrijving van het kiezen van de favoriete speler
- **Functie**: Beschrijving van de oorspronkelijke stream
- **Functie**: Beschrijving van het uitpakken van archieven
- **Functie**: Beschrijving van de afspelopties voor MP4 en H.264 met AAC
- **Functie**: Beschrijving van de melding bij een afspeelfout
- **Functie**: Beschrijving van de zoekfunctie voor VLC of PotPlayer

### Speler

Hier is de nette, ontdubbelde lijst van de functies:

- **Functie**: Afspelen van video's
- **Functie**: Muteer geluid
- **Functie**: Reguleren van volume | Instellingen: Minimaal 0, Maximaal 1, Stapgrootte 0.05, Standaardwaarde 1
- **Functie**: Volledig scherm in- of uitschakelen
- **Functie**: Laden van video
- **Functie**: Selecteren van videobestand | Instellingen: Keuzelijst met beschikbare bestanden
- **Functie**: Sluiten van de speler
- **Functie**: Navigeren naar de volgende aflevering
- **Functie**: Afsluiten van de speler met ESC-toets
- **Functie**: Volledig scherm in- of uitschakelen met dubbelklik
- **Functie**: Toon status van ondertitels
- **Functie**: Controleer beschikbaarheid van ondertitels
- **Functie**: Toon melding bij afspelen mislukken
- **Functie**: Toon introductie van de video
- **Functie**: Verwijder introductie van de video
- **Functie**: Toon keuzemogelijkheden voor externe spellers
- **Functie**: Toon wachtmelding voor externe speler
- **Functie**: Wis wachtmelding voor externe speler
- **Functie**: Downloaden van video voor afspelen
- **Functie**: Openen van gekozen externe speler
- **Functie**: Stoppen van trailer afspelen
- **Functie**: Beschrijving van de fullscreenknop
- **Functie**: Beschrijving van de dubbelklik op de video
- **Functie**: Beschrijving van de F11-toets
- **Functie**: Beschrijving van de Esc-toets
- **Functie**: Beschrijving van de CC-optie voor ondertitels
- **Functie**: Beschrijving van de ingebouwde tekstsporen
- **Functie**: Beschrijving van de beschikbare losse ondertitels
- **Functie**: Beschrijving van de beeldondertitels zoals PGS

## Plugin: passwordgrabber

### Hoofdscherm

- **Functie**: Toont een tabel met wachtwoorden en posters | Server: Haalt gegevens op van de API en toont deze in de tabel
- **Functie**: Zoekt op poster of wachtwoord | Server: Verstuurt een zoekverzoek naar de API en toont de resultaten
- **Functie**: Toont het totaal aantal wachtwoorden en posters | Server: Haalt deze gegevens op van de API
- **Functie**: Toont het type van elk wachtwoord | Server: Haalt deze gegevens op van de API
- **Functie**: Toont de poster van elk wachtwoord | Server: Haalt deze gegevens op van de API
- **Functie**: Toont het wachtwoord zelf | Server: Haalt deze gegevens op van de API
- **Functie**: Toont het aantal keer dat elk wachtwoord is gezien | Server: Haalt deze gegevens op van de API
- **Functie**: Toont de meest gezien wachtwoorden eerst | Server: Sorteert de resultaten op het aantal keer dat ze zijn gezien
- **Functie**: Toont maximaal 500 wachtwoorden | Server: Beperkt het aantal weergegeven resultaten tot 500
- **Functie**: Verzendt een zoekverzoek naar de API wanneer de gebruiker typt | Server: Verstuurt een zoekverzoek naar de API en toont de resultaten
- **Functie**: Verzendt een zoekverzoek naar de API wanneer de gebruiker stopt met typen | Server: Verstuurt een zoekverzoek naar de API en toont de resultaten
- **Functie**: Laadt de pagina met wachtwoorden en posters | Server: Haalt gegevens op van de API en toont deze in de tabel
- **Functie**: Toont een loading-bericht terwijl de gegevens worden geladen | Server: -

## Plugin: pluginupdater

### Hoofdscherm

- **Functie**: Automatisch controleren op beschikbare plugin-updates | Server: Periodiek checken op nieuwe pluginversies en meldingen verstrekken
- **Functie**: Melding weergeven bij beschikbare updates
- **Functie**: Knop "Start herstarten" weergeven na update
- **Functie**: Knop "Sluiten" weergeven in update-venster
- **Functie**: Knop "Installeren" weergeven bij beschikbare updates
- **Functie**: Knop "Later" weergeven bij beschikbare updates

### Instellingen > Plugins

- **Functie**: Knop "Zoek naar updates" toevoegen | Instellingen: - | Server: -
- **Functie**: Statusmelding weergeven na updatezoekopdracht | Instellingen: - | Server: -
- **Functie**: Knop "Zoek naar updates" inschakelen/uitschakelen | Instellingen: - | Server: -

## Plugin: spottoevoegen

### Acties

- **Functie**: Bekijken van een voorbeeld van de spot | Instellingen: Schakelaar

### Bestanden en afbeelding

- **Functie**: Selecteren van bestanden om te uploaden | Instellingen: Maximaal 500 bestanden, totale grootte maximaal 50 GB
- **Functie**: Selecteren van inpakmethode | Instellingen: Keuzelijst met opties "Automatisch (RAR, anders 7z)" en "Niet inpakken (bestanden zo uploaden)"
- **Functie**: Selecteren van PAR2-herstelpercentage | Instellingen: Keuzelijst met opties 0%, 5%, 10%, 15%, 25%, 50%
- **Functie**: Selecteren van een bestaande NZB-bestand | Instellingen: Accepteert .nzb, .xml-bestanden
- **Functie**: Uploaden van een afbeelding (optioneel) | Instellingen: Accepteert .png, .jpeg, .webp-bestanden
- **Functie**: Invoeren van een website (optioneel) | Instellingen: Maximale lengte 500 tekens

### Categoriegegevens

- **Functie**: Toon of verberg de velden voor categoriegegevens | Instellingen: Schakelaar

### Hoofdscherm

- **Functie**: Terugkeren naar het hoofdscherm van de applicatie
- **Functie**: Titel van de pagina: "Spot toevoegen"
- **Functie**: Een knop om een nieuw Spot toe te voegen
- **Functie**: De knop "Spot toevoegen" opent een dialoogvenster

### Publicatie

- **Functie**: Invoeren van de afzender van de spot | Instellingen: Maximale lengte 30 tekens, alleen letters, cijfers, spaties, underscores, punten en koppeltekens
- **Functie**: Invoeren van een tag (optioneel) | Instellingen: Maximale lengte 25 tekens
- **Functie**: Invoeren van de publicatiesleutel (optioneel) | Instellingen: Verplicht als Start op afstand via HTTPS gebruikt

### Spot toevoegen dialoog

Hier is een nette, ontdubbelde lijst van de functies van de Spot toevoegen dialoog:

- **Functie**: Een formulier om een nieuw Spot te publiceren
- **Functie**: Een knop om het dialoogvenster te sluiten
- **Functie**: Een iframe die de formulierpagina bevat
- **Functie**: Het dialoogvenster kan gesloten worden met de Escape-toets
- **Functie**: Het dialoogvenster kan gesloten worden door op de knop "Sluiten" te klikken
- **Functie**: Het dialoogvenster kan gesloten worden door op de knop "Terug" te klikken
- **Functie**: Een statusbericht dat de status van het formulier weergeeft
- **Functie**: Een voorbeeld van de Spot die wordt gemaakt
- **Functie**: Een tekstvak om de titel van de Spot in te voeren
- **Functie**: Een selectievak om het type van de Spot te kiezen
- **Functie**: Een selectievak om de categorie van de Spot te kiezen
- **Functie**: Een selectievak om het formaat van de Spot te kiezen
- **Functie**: Een selectievak om de codec van de Spot te kiezen
- **Functie**: Een selectievak om de bron van de Spot te kiezen
- **Functie**: Een selectievak om de taal van de Spot te kiezen
- **Functie**: Een selectievak om het genre van de Spot te kiezen
- **Functie**: Een tekstvak om de omschrijving van de Spot in te voeren
- **Functie**: Een tekstvak om de website van de Spot in te voeren
- **Functie**: Een bestandsselectievak om de NZB-bestanden te uploaden
- **Functie**: Een bestandsselectievak om de bestanden te uploaden
- **Functie**: Een bestandsselectievak om de afbeelding van de Spot te uploaden
- **Functie**: Een selectievak om de inpakmethode van de Spot te kiezen
- **Functie**: Een selectievak om het PAR2-herstelpercentage van de Spot te kiezen
- **Functie**: Een knop om de Spot te publiceren
- **Functie**: Een melding die de status van het publiceren weergeeft
- **Functie**: Een melding die de status van het inpakken weergeeft
- **Functie**: Een melding die de status van het maken van PAR2-herstelbestanden weergeeft

### Spotgegevens

- **Functie**: Invoeren van de titel van de spot | Instellingen: Maximale lengte 120 tekens
- **Functie**: Invoeren van de omschrijving van de spot | Instellingen: Maximale lengte 9500 tekens
- **Functie**: Selecteren van het type van de spot | Instellingen: Keuzelijst met beschikbare types
- **Functie**: Selecteren van de categorie van de spot | Instellingen: Keuzelijst met beschikbare categorieën
- **Functie**: Selecteren van het formaat van de spot | Instellingen: Keuzelijst met beschikbare formaten
- **Functie**: Selecteren van de codec/container van de spot | Instellingen: Keuzelijst met opties zoals x265 HEVC, AV1, VP9, x264, MKV, WebM

### Status

- **Functie**: Toon de status van de bewerking

### Voorbeeld

- **Functie**: Toon een voorbeeld van de spot
- **Functie**: Terugkeren naar het formulier
- **Functie**: Publiceren van de spot op Spotnet

