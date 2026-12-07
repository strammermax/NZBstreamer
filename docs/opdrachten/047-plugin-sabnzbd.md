# Opdracht 047 — SABnzbd wordt een plugin (Codex)

Het pluginplatform uit 046 staat er. SABnzbd is de eerste koppeling die er echt op gaat draaien.

## Werkwijze

- Eerst `git pull` (main is bijgewerkt).
- Alleen `src/`, `tests/`, `docs/` en `plugins.ps1`. **Niet aankomen: `web/` en `web-old/`.**
- Geen `git add -A`, `stash`, `clean` of `reset`. Lokaal committen, niet pushen.
- Native AOT: elke DTO geregistreerd, geen reflectie. **Start de server na je wijziging een keer echt** en roep een
  paar routes aan: een ontbrekende registratie laat elke route met 500 falen en de tests zagen dat eerder niet.

## Deze opdracht: alleen de plugin erbij

De ingebouwde SABnzbd-routes, -instellingen en -schermen **blijven nog staan**. Zo werkt de webclient gewoon door.
Verwijderen uit de kern is een latere opdracht, nadat Claude de schermen heeft omgezet.

## Plugin `src/Plugins/Sabnzbd` (id `sabnzbd`)

- `plugin.json`: instellingen `url` (tekst), `apiSleutel` (geheim), `categorie` (tekst, mag leeg).
- Actie `{ "id": "stuur", "label": "SABnzbd", "icoon": "zap", "bij": "spot", "rol": "gebruiker" }`:
  haalt via de kern-API de NZB (`POST /api/kern/spots/{messageId}/nzb`, dan `GET /api/kern/nzb/{id}/bestand`) en stuurt
  die naar SABnzbd. Antwoord `{ "melding": "Verzonden naar SABnzbd: …" }`.
- Tweede actie met dezelfde werking `bij: "nzb"` (id `stuur-nzb`).
- Eigen routes (via `/api/plugin/sabnzbd/…`, beheerder): `GET /wachtrij`, `POST /wachtrij/pause`, `/wachtrij/resume`,
  `DELETE /wachtrij/{id}`, `POST /test`. Zelfde antwoordvormen als de huidige `/api/sabnzbd/…`.
- Hergebruik de logica van `Downloaden/SabnzbdApi.cs`.
- Foutmeldingen in gewoon Nederlands; de API-sleutel nooit in een antwoord, log of foutmelding (ook niet als deel van een URL).

## Overnemen van bestaande instellingen

Bij het installeren hoeft de gebruiker niets opnieuw in te vullen: heeft de kern al een SABnzbd-adres en -sleutel en
de plugin nog niets, dan neemt de kern ze eenmalig over in de plugininstellingen. Alleen voor plugin-id `sabnzbd`.

## Pakket

`plugins.ps1` en de release maken ook de ZIP van deze plugin.

## Klaar wanneer

Tests met een nagebootste SABnzbd voor: actie vanaf een spot en vanaf een NZB, fout adres, foute sleutel (zonder sleutel
in melding of log), eenmalig overnemen, en dat een gewone gebruiker de actie mag maar de wachtrijroutes niet.
Zet in je verslag welke webonderdelen Claude moet aanpassen.
