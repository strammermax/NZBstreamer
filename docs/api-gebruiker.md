# API gebruiken als script

Met accounts aan zijn `/api/openapi.json` en de interactieve pagina `/api/docs` alleen voor beheerders. Meld je eerst
aan via `POST /api/aanmelden`; de server zet een HttpOnly-sessiecookie. Gebruik daarna die cookie bij API-aanvragen.
Een gewone gebruikerssessie krijgt `403` op beheerroutes. Stream-API-sleutels werken niet op de API-beschrijving.

## curl

Maak een lokaal cookiejar-bestand en vul je eigen accountgegevens interactief in. De voorbeeldwaarden hieronder zijn
bewust placeholders; zet wachtwoorden niet in gedeelde scripts of shellgeschiedenis.

```sh
curl -sS -c nzbstreamer-cookies.txt \
  -H 'Content-Type: application/json' \
  -d '{"naam":"<beheerder>","wachtwoord":"<eigen wachtwoord>"}' \
  http://localhost:8100/api/aanmelden

curl -sS -b nzbstreamer-cookies.txt http://localhost:8100/api/openapi.json
curl -sS -b nzbstreamer-cookies.txt http://localhost:8100/api/spots
```

Bewaar het cookiejar als een sessiegeheim en verwijder het na gebruik. `POST`, `PUT` en `DELETE`-aanvragen vanuit een
browser moeten dezelfde oorsprong gebruiken; curl-scripts hoeven geen `Origin`-header toe te voegen.

## Interactieve beschrijving

Open `http://localhost:8100/api/docs` nadat je als beheerder bent aangemeld. De OpenAPI JSON en Swagger UI-assets
worden lokaal door NZBstreamer geleverd; er is geen CDN nodig. Voorbeeldverzoeken bevatten geen echte sleutels of
wachtwoorden. `POST /api/aanmelden` is de enige route die een sessie maakt; de OpenAPI-pagina zelf verstuurt geen
aanmeldgegevens automatisch.
