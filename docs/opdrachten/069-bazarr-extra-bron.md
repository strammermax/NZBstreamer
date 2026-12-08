# 069 - Bazarr als extra, optionele ondertitelbron

## Besluit eigenaar (8 december)
Bazarr blijft erbij, naast de bestaande eigen bronnen (OpenSubtitles, Subdl, SubSource in de Ondertitels-plugin).
De eigenaar heeft al een eigen, draaiende Bazarr (niet hardcoderen; adres komt uit instellingen, net als bij de
andere bronnen).

## Waarom dit eerder lastig leek, en hoe we het al hebben opgelost
Bazarr's normale werking verwacht een item uit zijn eigen Radarr/Sonarr-bibliotheek, met een bestandspad dat
Bazarr zelf kan lezen; er is geen manier om los op titel/jaar te zoeken zonder dat. We hebben dit al precies zo
gebouwd in onze eigen `ondertitels`-plugin bij Start-plugin: `D:\Project\Start-plugin\src\Start\Start\Plugins\ondertitels\__init__.py`,
functie `_bazarr` en de bijbehorende instellingen (`ot_bazarr_*`). Dat is **ons eigen werk en mag 1:1 als
ontwerp worden overgenomen** (niet de Python-code letterlijk kopiëren naar C#, wel exact dezelfde aanpak):

1. Zoek het item op via Bazarr's `/api/movies` (films) of `/api/series` + `/api/episodes` (series), gematcht op
   imdb-/tmdb-/tvdb-id uit de eigen metadata.
2. Pak uit het gevonden item de ondertitel-vermeldingen onder `subtitles[]`, gefilterd op taalcode en niet "forced".
3. **Eenvoudiger dan de Python-versie: geen gedeelde map nodig.** In plaats van het Bazarr-pad te herschrijven
   naar een pad dat NZBstreamer zelf kan lezen, haalt NZBstreamer de **inhoud** van het `.srt`-bestand rechtstreeks
   via Bazarr's eigen HTTP-API op (download-/content-endpoint; exacte pad staat in de Swagger-pagina van een
   draaiende Bazarr-instance, te vinden onder `/api` op die server — niet de eigenaar's eigen server gebruiken
   voor dit onderzoek, een eigen lege test-Bazarr-container volstaat) en schrijft die inhoud daarna gewoon zelf
   weg naast het eigen videobestand, op het pad dat NZBstreamer al kent. Kortom: film → ondertitel bij Bazarr
   opvragen → srt-inhoud ontvangen → srt plaatsen in de map waar de film al staat.
4. Geen pad-remap en geen padvertrouwens-check nodig voor het lezen bij Bazarr (er wordt niet van Bazarr's
   bestandssysteem gelezen); de **normale** veiligheidscontrole voor het **schrijven** van het srt-bestand blijft
   gelden (bestandsnaam afleiden van het eigen, al bekende videopad, niet van iets dat Bazarr aanlevert).
5. Als Bazarr toch geen directe download van de inhoud aanbiedt voor een bepaald geval (oudere Bazarr-versie,
   endpoint ontbreekt): dat geval overslaan en in het verslag noteren, niet alsnog een gedeelde map vereisen.

## Instellingen en gedrag
- Zelfde patroon als de bestaande drie bronnen: adres/sleutel instelbaar, aan/uit-schakelaar, meedoen in de
  volgorde-van-bronnen-lijst (`opensubtitles,subdl,subsource,bazarr` bijvoorbeeld).
- Zonder ingesteld adres: Bazarr overslaan, geen foutmelding die opdringerig is.
- Bazarr is altijd **optioneel**; de drie bestaande bronnen blijven de standaard en moeten blijven werken als
  Bazarr niet is ingesteld of niet bereikbaar is.

## Testen
- Unit tests met een neppe Bazarr-API (geen echte server nodig).
- Terugval: Bazarr onbereikbaar, geen sleutel, lege resultaten.
