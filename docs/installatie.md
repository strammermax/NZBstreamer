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
Bij iedere GitHub-release (tag `pc-v…`) staan Windows- en Linux-pakketten met de server en webclient. Linux-pakketten zijn
beschikbaar voor x64 en arm64; Windows voor x64. De Proxmox-LXC-installer haalt de passende Linux-release automatisch op.
Bij handmatig uitpakken op Linux kan het uitvoerrecht ontbreken; zet dat zo nodig eerst:
```sh
chmod +x ./nzbstreamer
./nzbstreamer --urls http://0.0.0.0:8100
```
De webclient luistert standaard mee op poort 8100. Zet de hulpprogramma's ernaast in `tools/` of installeer ze (zie hierboven).

## Proxmox LXC

Gebruik de nieuwste `NZBstreamer-lxc.sh` uit [GitHub Releases](https://github.com/strammermax/NZBstreamer/releases).
De README bevat het actuele terminalcommando, de keuzes Server/Client/Allebei, de standaardpoorten **8100** en **8080**,
en de netwerk- en resource-instellingen: [Proxmox-LXC installeren](../README.md#proxmox-een-nieuwe-lxc-maken).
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
