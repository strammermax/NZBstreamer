# 065 - Steam-score, link en screenshots bij spellen

## Besluit eigenaar (8 december)
Bron: de officiële **Steam Web API / Storefront API**. Elke gebruiker vult zijn eigen API-sleutel in, net als nu
al bij TMDB en MDBList (Instellingen → Posters).

## Opzet
- Nieuwe instelling "Steam API-sleutel" bij Posters/Metadata, zelfde patroon als `posters.tmdbSleutel`:
  veld, "ingesteld: ja/nee" naar de client, sleutel zelf nooit naar de client of in het logboek.
- Koppel een spel-spot aan een Steam `appid`. Zoek op titel via de Storefront- of Web-API; laat de gebruiker
  handmatig corrigeren als de match fout is (zoals nu al bij films/series met TMDB).
- Haal op: score (total_positive/total_negative), een link naar de winkelpagina, en screenshots via het
  `appdetails`-endpoint.
- Zonder ingestelde sleutel: geen Steam-blok tonen (geen nepdata), geen foutmelding die opdringerig is.
- Cache de resultaten (zelfde aanpak als TMDB/MDBList), zodat niet bij elke paginaweergave opnieuw wordt opgehaald.

## Techniek
- Native AOT: DTO's in ServerJson.
- Rate limits van Steam respecteren; dit is een publieke, gratis API maar niet onbegrensd.

## Testen
- Servertests met een neppe Steam-API: sleutel ontbreekt, appid niet gevonden, normale respons.
- Geen tests die echt steampowered.com raken.
