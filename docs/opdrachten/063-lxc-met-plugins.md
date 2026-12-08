# Opdracht 063 — Eén plugin voor alle platforms, en LXC met plugins (Codex)

Wens eigenaar: **generieke plugins** — dezelfde ZIP draait op Windows en Linux, op x64 en arm64. Wie op Linux (LXC)
installeert, kan zo ook de plugins installeren.

## Generieke plugins

- `plugins.ps1` maakt per plugin standaard **één** ZIP `plugin-<id>-<versie>.zip`: draagbare publish zonder RID en zonder
  AOT, met de native onderdelen voor alle vier platforms in `runtimes/` (bijv. SQLite).
- `PluginBeheer` start nu alleen een uitvoerbaar bestand (`programma` of `programma.exe`). Staat dat er niet maar wel
  `<programma>.dll`, start dan `dotnet <programma>.dll`. Bestaande platformgebonden ZIP's blijven werken.
- Op de doelmachine is dan de **ASP.NET Core Runtime 10** nodig (de AOT-server zelf niet). Zonder runtime: begrijpelijke
  melding bij de plugin. `install.sh`, de MSI en Docker zorgen voor de runtime of vragen erom; houd rekening met de
  licentie en de extra grootte.
- Meet geheugengebruik en starttijd per plugin tegenover de AOT-versie, ook voor een kleine ARM-machine, en meld dat.
- PlexStreamer: WinFsp en libfuse blijven apart te installeren; weiger op een platform dat niet ondersteund wordt met een
  duidelijke melding.
- Test dezelfde ZIP op Windows x64 en Linux x64; arm64 meld als niet getest als er geen machine of emulatie is.

## LXC

- Elke release bevat voor **linux-x64 en linux-arm64** de server met webclient, plus de generieke plugin-ZIP's
  (`release.ps1` en `release.yml`). Zonder draaiende Docker mag de server vanaf Windows een zelfstandige niet-AOT-versie
  zijn; zeg dat erbij.
- `deploy/lxc/install.sh` vraagt welke plugins mee moeten (of een lijst als argument, voor onbeheerd), kiest vanzelf de
  juiste serverarchitectuur, controleert `SHA256SUMS` en installeert ze zodat ze na de start actief zijn. Bijwerken behoudt
  data en plugininstellingen.
- Ook later te installeren via Plugins → Plugin installeren. Een oude ZIP voor het verkeerde besturingssysteem of de
  verkeerde architectuur wordt geweigerd met een begrijpelijke melding.
- De consolewizard (060) biedt dezelfde plugin-keuze.
- PlexStreamer heeft op Linux libfuse nodig en in LXC extra rechten voor FUSE; documenteer dat en installeer het niet
  ongevraagd.
- De repo is privé: het script mag niet vragen om een GitHub-token op de opdrachtregel; ondersteun installeren uit
  lokaal gedownloade bestanden.

Test in een Linux-container als die beschikbaar is; anders meld wat niet getest is. Niets op de Proxmox van de eigenaar
installeren, niet pushen of publiceren.

## Eén container voor alle machines (wens eigenaar)

- Eén Docker-imagenaam met server en webclient voor **linux/amd64 en linux/arm64** (multi-arch); Docker kiest zelf.
  Ook de variant zonder webclient.
- Met ASP.NET Core Runtime 10 en de hulpprogramma's erin, zodat de generieke plugins en uitpakken/herstellen direct
  werken (controleer de licenties).
- Alle gegevens in één volume; bijwerken = nieuw image, gegevens en plugins blijven staan.
- Een `docker-compose.yml` met uitleg voor gewone gebruikers. Accounts of alleen lokale toegang: beschrijf het risico.
- Werkt ook op Windows en macOS via Docker Desktop; beschrijf wat daar anders is (PlexStreamer/FUSE werkt niet zomaar).
- Bouwen via `release.yml` en lokaal via `release.ps1` als Docker draait. Niets publiceren zonder opdracht.
- Minimaal **64-bits** (x64 of arm64), besluit eigenaar: 32-bits ARM en x86 worden niet gebouwd of ondersteund; zeg dat in de uitleg.
