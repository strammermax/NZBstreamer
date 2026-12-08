# PlexStreamer: licenties en plaatsing

PlexStreamer maakt een virtuele map met mediabestanden. Plex Media Server moet die map op het eigen bestandssysteem
kunnen lezen. Dit is anders dan Jellyfin/Kodi/Emby: Plex scant geen `.strm`-bestanden als gewone mediabestanden.

## Waar de onderdelen draaien

- NZBstreamer-server en Plex Media Server kunnen op aparte machines staan.
- De PlexStreamer-mount moet zichtbaar zijn op de machine waar Plex Media Server draait. Een FUSE-mount op alleen de
  NZBstreamer-machine helpt niet als Plex die map niet via een gedeelde mount kan lezen.
- De plugin communiceert met de lokale filesysteminterface; hij gebruikt geen Plex-private API of Plex-code.
- Containergebruik vereist expliciete FUSE-device- en mountconfiguratie; dit is niet standaard veilig beschikbaar.

## Filesystemopties

### Linux: libfuse

De upstream libfuse-licentietekst onderscheidt bestanden: `include/` en `lib/` vallen onder LGPL 2.1; andere
projectbestanden kunnen een andere licentie hebben. Beoordeel de exacte gebruikte library, headers en meegeleverde
bestanden op de gekozen libfuse-release. Een dynamische link met de LGPL-library vraagt onder meer behoud van notices
en gebruikersmogelijkheid om de library te vervangen; distributie van gewijzigde librarycode heeft aanvullende
broncodeverplichtingen. Geen libfuse-code wordt hier gekopieerd of gebundeld.

Bron: [libfuse LICENSE](https://github.com/libfuse/libfuse/blob/master/LICENSE),
[LGPL 2.1](https://www.gnu.org/licenses/old-licenses/lgpl-2.1.html).

### Windows: WinFsp

WinFsp biedt een open-source GPLv3-route en een commerciële licentieroute. Meebundelen van WinFsp of een eigen
WinFsp-driver kan daarom distributieverplichtingen opleveren; voor een gesloten/proprietary Windows-uitgave moet de
commerciële licentie en distributietoestemming worden geregeld. De huidige PlexStreamer is Linux-only, dus WinFsp is
geen dependency en wordt niet meegeleverd.

Bronnen: [WinFsp project en licenties](https://github.com/winfsp/winfsp),
[GPLv3](https://www.gnu.org/licenses/gpl-3.0.html). Controleer de licentiebestanden van de exacte WinFsp-release
opnieuw vóór een Windows-port of installer.

## Plex

Plex Media Server is propriëtair. De PlexStreamer-plugin distribueert geen Plex-programma, SDK of merkbestand en
mag niet worden voorgesteld als Plex-product of -partner. Gebruik van Plex gebeurt door de beheerder volgens de
Plex Terms of Service en de voorwaarden van de Plex Media Server-download. De plugin moet geen private Plex API,
reverse-engineering of accountcredentials nodig hebben: Plex scant alleen een lokaal leesbare map.

Bronnen: [Plex Terms of Service](https://www.plex.tv/about/privacy-legal/plex-terms-of-service/),
[Plex Media Server](https://www.plex.tv/media-server-downloads/).

## Distributiebesluit

- De distributie kan de NZBstreamer-plugincode aanbieden onder de later gekozen projectlicentie.
- Linux: documenteer libfuse als systeemeis; bundel geen libfuse zonder notices en compatibiliteitscontrole.
- Windows: niet bouwen of bundelen totdat WinFsp-licentieroute en installerrechten expliciet zijn vastgesteld.
- Plex blijft een aparte, door de gebruiker geïnstalleerde dienst; geen Plex-component wordt meegeleverd.
- Laat de uiteindelijke combinatie beoordelen zodra de NZBstreamer-projectlicentie is gekozen. Dit document is een
  technische inventarisatie, geen juridisch advies of licentiekeuze.
