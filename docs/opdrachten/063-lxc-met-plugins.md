# Opdracht 063 — LXC: server, webclient én plugins (Codex)

Wens eigenaar: wie op Linux (LXC) installeert, kan ook de plugins installeren.

- Elke release bevat voor **linux-x64 en linux-arm64**: server met webclient en elke plugin als ZIP (`release.ps1` en
  `release.yml`). Zonder draaiende Docker mag dat vanaf Windows een zelfstandige niet-AOT-versie zijn; zeg dat erbij.
- `deploy/lxc/install.sh` vraagt welke plugins mee moeten (of een lijst als argument, voor onbeheerd), kiest vanzelf de
  juiste architectuur, controleert `SHA256SUMS` en installeert ze zodat ze na de start actief zijn. Bijwerken behoudt
  data en plugininstellingen.
- Ook later te installeren via Plugins → Plugin installeren. Een ZIP voor het verkeerde besturingssysteem of de
  verkeerde architectuur wordt geweigerd met een begrijpelijke melding.
- De consolewizard (060) biedt dezelfde plugin-keuze.
- PlexStreamer heeft op Linux libfuse nodig en in LXC extra rechten voor FUSE; documenteer dat en installeer het niet
  ongevraagd.
- De repo is privé: het script mag niet vragen om een GitHub-token op de opdrachtregel; ondersteun installeren uit
  lokaal gedownloade bestanden.

Test in een Linux-container als die beschikbaar is; anders meld wat niet getest is. Niets op de Proxmox van de eigenaar
installeren, niet pushen of publiceren.
