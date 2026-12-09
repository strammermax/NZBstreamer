# NZBstreamer installeren en starten

## Wat je nodig hebt
- **.NET 10 SDK**: om de server te bouwen en te starten.
- **Node.js**: voor de webclient.
- **PowerShell 7** (`pwsh`): voor het startscript.
- **Een Usenet-account**: een newsserver met gebruikersnaam en wachtwoord.

## Hulpprogramma's
NZBstreamer roept een paar programma's van anderen aan, ongewijzigd, als los proces:

| Programma | Waarvoor |
|---|---|
| 7-Zip (`7z.exe`, `7z.dll`) | uitpakken van RAR, 7z en ZIP |
| UnRAR | reserve-uitpakker voor RAR |
| par2 (par2cmdline-turbo) | herstellen met PAR2 |
| par2j64 (MultiPar) | reserve voor PAR2 |
| ffmpeg en ffprobe | omzetten voor de browser en informatie over video |

Deze programma's staan **niet in git**. Zet ze zelf in `tools/`, zie [tools/README.md](../tools/README.md) voor bronnen en licenties.
De server zoekt ze in deze volgorde: `tools/<os>/`, dan `tools/`, dan `PATH`.

Op Linux installeer je ze met de pakketbeheerder:
```sh
sudo apt install 7zip par2 ffmpeg
```

## Starten
```powershell
pwsh start.ps1                 # server en webclient, elk in een eigen venster
pwsh start.ps1 -Alleen server  # alleen de server
pwsh start.ps1 -Alleen web     # alleen de webclient
```
- Server: http://localhost:8100 (de eerste keer bouwen duurt even)
- Webclient: http://localhost:5173

Stoppen: sluit de vensters. De gegevens (instellingen, spots, NZB's, downloads) staan in
`src/NZBstreamer.Server/bin/Release/net10.0/data`.


## Met Docker
Eén image met server, webclient en de hulpprogramma's (7-Zip, par2, ffmpeg):
```sh
docker build -t nzbstreamer .
docker run -d --name nzbstreamer -p 127.0.0.1:8100:8100 -e TrustLoopbackProxy=true -v nzbstreamer-data:/data nzbstreamer
```
Open daarna http://localhost:8100. Alle gegevens staan in het volume `/data`. De poort is aan de eigen computer gebonden;
laat hem zo zolang aanmelden uitstaat. De proxy-instelling is alleen bedoeld voor deze localhost-poortbinding.
Na een release staat het image ook op GitHub Packages: `ghcr.io/strammermax/nzbstreamer:latest`.

Voor de streamingbibliotheek (Jellyfin/Kodi) koppel je ook een map, bijvoorbeeld `-v /media/nzb:/bibliotheek`,
en vul je in Instellingen → Bibliotheek `/bibliotheek` en het adres van de server in.

## Kant-en-klaar pakket
Bij elke release (tag `v…`) staan op GitHub per platform pakketten (`linux-x64`, `linux-arm64`, `win-x64`) met de server
en de webclient. Uitpakken en `nzbstreamer` (of `nzbstreamer.exe`) starten; de webclient zit erin op poort 8100:
```sh
./nzbstreamer --urls http://0.0.0.0:8100
```
Zet de hulpprogramma's ernaast in `tools/` of installeer ze (zie hierboven).

## Proxmox LXC

Op de Proxmox-node kun je een nieuwe Debian-LXC maken en kiezen voor server, client of allebei:

```sh
BUILD=/pad/naar/linux-x64 WEB_BUILD=/pad/naar/web/dist bash deploy/lxc/NZBstreamer-lxc.sh
```

De server luistert standaard op poort 8100. De losse client gebruikt Nginx op poort 8080 en vraagt bij alleen-client om het
bereikbare serveradres. Bij allebei verwijst de client intern naar `127.0.0.1:8100`. Poorten en buildmappen zijn met
`SERVER_PORT`, `CLIENT_PORT`, `BUILD` en `WEB_BUILD` aan te passen. Client-only-LXC krijgt standaard 1 CPU, 512 MB RAM
en 4 GB schijf; voor de server en allebei zijn de standaardwaarden 2 CPU, 2 GB RAM en 16 GB schijf.
Bij alleen-client moet de server al gebruikersaccounts hebben ingeschakeld voor toegang vanaf een andere LXC. Rond de
eerste inrichting zo nodig eerst af via de serverpoort; de bestaande lokale-modusbeveiliging weigert externe API-aanvragen.
De server komt in `/opt/NZBstreamer/Server`, de losse client in `/opt/NZBstreamer/client` en de gegevens in
`/var/lib/nzbstreamer`. Bij serverinstallatie plaatst het script `7-Zip`, `par2`, `ffmpeg`, `ffprobe`, `unzip` en de
ASP.NET Core Runtime 10 voor plugins die later via de webclient worden toegevoegd.
## Eerste keer
1. Open http://localhost:5173 in je browser.
2. Ga naar **Instellingen → Verbindingen**.
3. Vul je newsserver in en klik op **Testen**.

Daarna haalt de server de spots vanzelf op. De eerste keer duurt dat enkele minuten.

## Problemen
- **"Server draait al op poort 8100"** (of webclient op 5173): er draait al een venster. `start.ps1` slaat die dan over.
  Sluit eerst dat venster als je opnieuw wilt starten.
- **ffmpeg ontbreekt**: afspelen van video's die de browser niet direct kan tonen lukt dan niet.
  Zet `ffmpeg` en `ffprobe` in `tools/` (of installeer ze, op Linux met apt).

## Alle instellingen meenemen
`POST /api/instellingen/export` met `{ wachtwoord }` (min. 8 tekens) geeft één versleuteld bestand met alle
serverinstellingen, wachtwoorden en API-sleutels, plugininstellingen en eigen blokkades.
`POST /api/instellingen/import` met `{ wachtwoord, bestand }` (base64) zet ze terug. Weergavevoorkeuren staan in de
browser en zitten er niet in. Plugins zelf (de programma's) installeer je apart.
