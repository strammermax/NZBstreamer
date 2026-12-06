# NZBstreamer

**Doel: NZB's live streamen**: een film of serie kijken terwijl hij nog van Usenet komt, zonder eerst alles te
downloaden. In de browser, op tv (Jellyfin/Plex) of in een eigen client.

Opzet: server/client rond Start (Spotnet-client van Loek). Een **headless backend** (Start + de streaming-plugins:
MovieSeriesStreamer, webspeler, StartPlexStreamer) en een **losse webinterface** (later ook een exe-client).
Eerste stap: de interface los van de backend.

## Opzet

```
Browser / exe-client ──► NZBstreamer Web (frontend)        ──► Start-backend (headless, --server)
                         • serveert de webinterface          • API + streaming + plugins
                         • reverse proxy /api/* → backend    • allowed_hosts = naam van de frontend
                         • later: inloggen, HTTPS
```

- Start blijft ongewijzigd: de backend accepteert de frontend via de bestaande instelling `allowed_hosts`
  (proxy-hosts in `controleer_lokale_api_herkomst`). Geen CORS: voor de browser komt alles van één adres.
- Frontend-server: Caddy (statisch + reverse proxy + streaming/Range + later automatisch HTTPS).

## Stappen

1. Prototype: Caddy-frontend → backend op LXC 134, `allowed_hosts` aanvullen; testen (spots, zoeken, posters,
   downloaden, webspeler-streaming, plugins).
2. Vastleggen wat niet via de proxy kan (bijv. instellingen opslaan: alleen op de server zelf).
3. Pakket NZBstreamer Web: Docker / LXC / Windows.
4. Inloggen + HTTPS; daarna de exe-client (WebView2) die naar NZBstreamer Web wijst.

## Open punten

- Webinterface (`Start.html`) is code van Loek: niet in deze repo opnemen zonder afspraak.
  Optie: de frontend haalt de interface bij het starten op van de backend en serveert die zelf.
- Eén server per gebruiker of gedeeld (accounts)?
- Toegang buiten het thuisnetwerk (Start staat alleen privé-IP's toe)?

## Mappen

- `web/` — frontend-server (Caddyfile, eigen aanvullingen op de interface)
- `deploy/` — installatie (Docker, LXC, Windows)
