# NZBstreamer

NZBstreamer is een 64-bit server en client om films, series, muziek en strips rechtstreeks vanaf Usenet te streamen of te lezen. De server haalt spots en NZB-bestanden op en levert de webclient en streams. Je kunt hem gebruiken op Windows, Linux, Docker of in een Proxmox-LXC.

## Producten

| Product | Wat het doet | Beschikbaarheid |
|---|---|---|
| **Server met webclient** | Praat met de nieuwsserver en levert de browserinterface, downloads en streams. | Windows x64; Linux x64 en arm64; Docker x64 en arm64 |
| **Windows-app** | Alles-in-één tray-app, MSI-installatie met wizard, of losse draagbare `.exe`. De MSI biedt Alles-in-één, Server als service en Alleen client. | Windows x64 |
| **Webclient** | Browserinterface die aan een NZBstreamer-server gekoppeld is. De server bevat hem standaard; je kunt hem ook apart hosten. | Browser; losse Nginx-client voor Linux-LXC |
| **Proxmox-LXC-installatie** | Maakt een nieuwe Debian-LXC en installeert Server, Client of allebei. Haalt de nieuwste passende GitHub-release op en controleert de SHA-256-digest. | Proxmox x64 en arm64 |
| **Docker** | Server en webclient in één container, met instellingen en database in een volume. | Linux x64 en arm64; Docker Desktop gebruikt dezelfde Linux-image |

Alleen x64- en arm64-systemen worden ondersteund; 32-bit ARM en x86 niet.

## Poorten

| Onderdeel | Standaardpoort | Gebruik |
|---|---:|---|
| Server en ingebouwde webclient | **8100/tcp** | Browser, API en streams; streams gebruiken dezelfde poort |
| Losse webclient in een Proxmox-LXC | **8080/tcp** | Nginx-webclient; stuurt `/api` door naar de server |
| Lokale ontwikkel-webclient | **5173/tcp** | Alleen bij starten vanuit de broncode |

De Proxmox-installer vraagt de poorten tijdens de installatie; `SERVER_PORT` en `CLIENT_PORT` kunnen vooraf worden gezet. In de stand **Allebei** verwijst de losse webclient intern naar `127.0.0.1:<serverpoort>`. Vanaf andere apparaten open je `http://<lxc-ip>:8080` voor de losse client of `http://<lxc-ip>:8100` voor de serverclient.

## Releases en Windows

Open de [GitHub Releases](https://github.com/strammermax/NZBstreamer/releases). Een release bevat, afhankelijk van de build, de Windows-zip, de MSI, de draagbare exe, Linux-pakketten en plugins. De releases heten `pc-v...` en staan als pre-release.

- **Windows MSI**: start de wizard en kies Alles-in-één, Server als achtergrondservice of Alleen client.
- **Windows-zip**: pak de zip uit en start `nzbstreamer.exe`; de app verschijnt in het systeemvak en opent de browser.
- **Losse Windows-exe**: draagbare alles-in-éénversie; de server luistert alleen op de lokale computer.
- **Linux-tar.gz**: bevat de server en webclient. Voor een Proxmox-installatie kun je beter het LXC-script hieronder gebruiken.

De eerste keer vul je in de webclient bij **Instellingen → Verbindingen** de gegevens van je nieuwsserver in en test je de verbinding. Rond de eerste accountinstelling af voordat je de server voor andere apparaten bereikbaar maakt.

## Plugins

Beheerderaccounts kunnen plugins installeren via **Plugins → Plugin installeren**. De losse `plugin-*.zip`-bestanden staan bij de GitHub-release.

| Plugin | Functie |
|---|---|
| SABnzbd | NZB's naar SABnzbd sturen |
| Wensenlijst | Films en series volgen en een melding krijgen bij een treffer |
| Ondertitels | Ondertitels vinden en gebruiken |
| Trailer | Trailers tonen bij films |
| Boekenlezer | CBR-strips lezen |
| Muziek | Albums en tracks afspelen |
| JellyStreamer | Items aan Jellyfin beschikbaar maken |
| EmbyStreamer | Items aan Emby beschikbaar maken |
| KodiStreamer | Items in Kodi beschikbaar maken |
| PlexStreamer | Items in Plex beschikbaar maken |

Plugins kunnen eigen instellingen en externe programma's vereisen. Volg de aanwijzingen op de pluginpagina.

## Proxmox: een nieuwe LXC maken

Gebruik de [Community Scripts-wizard](https://community-scripts.org/docs/ct/detailed_guide) om een Debian-LXC voor NZBstreamer te maken. Voer dit als `root` uit in de shell van de Proxmox-host:

```bash
bash -c "$(curl -fsSL https://raw.githubusercontent.com/strammermax/NZBstreamer/main/ct/nzbstreamer.sh)"
```

Kies **Server**, **Client** of **Allebei** en vul de bijbehorende poortnummers in. Daarna opent **Advanced Install**, waar de Community Scripts-wizard vraagt naar CPU-kernen, RAM, schijfgrootte, opslag, netwerk en GPU-doorgifte. Community Scripts detecteert de beschikbare GPU's als je doorgifte inschakelt. Voor NVIDIA kunnen bijpassende drivers in de LXC nodig zijn.

De installer installeert de benodigde pakketten voor je keuze, controleert de SHA-256-digest van de x64- of arm64-release en test of de geïnstalleerde webdiensten antwoorden. Hij toont daarna de URL's. De server staat onder `/opt/NZBstreamer/Server`, de instellingen en database onder `/var/lib/nzbstreamer` en de losse webclient onder `/opt/NZBstreamer/client`.

| Keuze | Poorten | Standaardbronnen |
|---|---|---|
| Server | Server **8100** | 2 CPU, 2048 MB RAM, 16 GB schijf |
| Client | Client **8080**; vraagt het bereikbare serveradres, bijvoorbeeld `http://192.168.1.20:8100` | 1 CPU, 512 MB RAM, 4 GB schijf |
| Allebei | Server **8100** en client **8080** | 2 CPU, 2048 MB RAM, 16 GB schijf |

### Installatie via de zelfstandige installer

Voer vanuit een checkout op de Proxmox-host `bash deploy/lxc/NZBstreamer-lxc.sh` uit voor een installatie met omgevingsvariabelen. Deze route gebruikt standaard `vmbr0`, DHCP, `local-lvm` voor de schijf en `local` voor de Debian-template. Je kunt vóór het starten bijvoorbeeld CTID, netwerk en poorten opgeven:

```bash
CTID=140 IP=192.168.1.140/24 GW=192.168.1.1 SERVER_PORT=8181 CLIENT_PORT=8081 bash deploy/lxc/NZBstreamer-lxc.sh
```

Andere instelbare waarden staan bovenaan in `deploy/lxc/NZBstreamer-lxc.sh`. Bij **Allebei** gebruikt de aparte client automatisch de server op `127.0.0.1:<serverpoort>`. Bij **Client** moet de server al draaien en moet het opgegeven adres vanuit de client-LXC bereikbaar zijn.

De server gebruikt poort 8100 en de losse webclient poort 8080; sta die poorten toe in je netwerk/firewall als andere apparaten ze moeten bereiken. De downloadmap stel je daarna in via **Instellingen**. Voor een externe schijf kun je bijvoorbeeld `/mnt/media/NZBstreamer/downloads` gebruiken; de server moet daar schrijfrechten hebben.

## Docker

Start de server en webclient samen met Docker Compose:

```sh
docker compose up -d --build
```

Open <http://localhost:8100>. Compose bindt standaard alleen aan `127.0.0.1`; instellingen, plugins en database staan in het volume `nzbstreamer-data`. Als je de binding naar je LAN wijzigt, stel dan eerst een beheeraccount in. PlexStreamer vraagt extra FUSE/WinFsp-configuratie en werkt niet met de gewone Docker-instellingen.

## Vanuit de broncode bouwen

Op Windows met .NET 10, Node.js, PowerShell 7 en de C++-bouwtools:

```powershell
pwsh .\release.ps1
```

Dit bouwt lokaal naar `dist/release/<versie>`. `pwsh .\release.ps1 -Publiceer` bouwt hetzelfde pakket en vraagt daarna bevestiging om `main` te pushen en een GitHub pre-release met de pakketten te maken.
