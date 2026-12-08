# NZBstreamer

**Doel: NZB's live streamen**: een film of serie kijken terwijl hij nog van Usenet komt, zonder eerst alles te
downloaden. In de browser, op tv (Jellyfin/Plex) of in een eigen client.

Opzet: server/client rond Start (Spotnet-client van Loek). Een **headless backend** (Start + de streaming-plugins:
MovieSeriesStreamer, webspeler, StartPlexStreamer) en een **losse webinterface** (later ook een exe-client).
Eerste stap: de interface los van de backend.

## Opzet

Eén **server** praat met Usenet (news) en levert streams; elke kijk-app sluit erop aan met een eigen koppeling.

```
news ◄──► server ◄──► webclient ◄──► extra plugins (webspeler, ondertitels, …)
news ◄──► server ◄──► desktop (webclient in een eigen venster, server optioneel ingebouwd) ◄──► extra plugins
news ◄──► server ◄──► Jellyfin-plugin ◄──► Jellyfin
news ◄──► server ◄──► Kodi-plugin ◄──► Kodi
news ◄──► server ◄──► Plex-plugin (op de server) ◄──► Plex
```

| Koppeling | Waar draait hij | Hoe kijkt de app | Bestaat al? |
|---|---|---|---|
| Webclient | browser | webinterface + webspeler via de API | Start.html + movieserieswebspeler (nog vast aan de backend) |
| Desktop | Windows-exe (WebView2) | dezelfde webclient in een eigen venster; lokaal VLC/PotPlayer openen | nee, nieuw (nu: Start Desktop = server + interface in één) |

**Desktop: twee standen**
- *Alleen client*: verbindt met een server elders (LXC, NAS, andere pc). Bevat geen code van Loek: vrij te verspreiden.
- *Met ingebouwde server*: start de server zelf op de pc (zoals Start Desktop nu). Handig voor wie geen aparte
  server heeft; bevat wél Loeks code, dus verspreiden alleen in overleg.
- Zelfde venster en webclient in beide standen; de ingebouwde server is een los onderdeel (optionele download/installatie),
  zodat de client-only versie apart kan blijven.
| Jellyfin-plugin | in Jellyfin | `.strm` + live intro | StartJellyfinStreamer |
| Kodi-plugin | in Kodi (add-on) | Kodi speelt de stream-URL van de server | nee, nieuw |
| Plex-plugin | op de server | virtuele map (FUSE/WinFsp), Plex leest echte bestanden | StartPlexStreamer |

### Server
- Start (Loek) headless (`--server`) + de streaming-kern: MovieSeriesStreamer (index, `.strm`, `/api/video/stream` met Range),
  StartPlexStreamer (virtuele map).
- Start blijft ongewijzigd; de webclient komt binnen via de bestaande instelling `allowed_hosts`
  (proxy-hosts in `controleer_lokale_api_herkomst`).

### Webclient
- Losse frontend: serveert de interface en stuurt `/api/*` door naar de server (reverse proxy, Caddy voorgesteld).
  Geen CORS: voor de browser komt alles van één adres. Later: inloggen, HTTPS, exe-client (WebView2).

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

## Docker (linux/amd64 en linux/arm64)

De standaard compose bouwt een image met server en webclient. De webpagina staat lokaal op
`http://localhost:8100`; instellingen, plugins en downloads staan in het benoemde volume `nzbstreamer-data`.

```sh
docker compose up -d --build
docker compose down
```

Alleen de server bouwen kan met `docker compose -f docker-compose.yml -f docker-compose.server.yml up -d --build`.
Dat image serveert geen webclientbestanden. Docker Desktop op Windows en macOS gebruikt dezelfde Linux-images; de hostbestanden
blijven in het volume. PlexStreamer vraagt FUSE en werkt niet zonder extra hostrechten; zet die plugin daar niet zomaar aan.

De standaardpoort is aan `127.0.0.1` gebonden. Als je die binding wijzigt om andere apparaten toe te laten, zorg dan eerst dat
accounts zijn ingesteld en expose de server niet onbeveiligd. Alleen 64-bit x64 en arm64 worden ondersteund; 32-bit ARM en x86 niet.
