# Verslag opdracht 063

## Generieke pluginpakketten

`plugins.ps1` maakt zonder RID één ZIP per plugin. De portable publish bevat native runtime-assets voor `win-x64`, `win-arm64`, `linux-x64` en `linux-arm64`; overige runtime-mappen zijn verwijderd. Gemeten ZIP-grootte is circa 4,1 MB voor plugins met SQLite en circa 0,16 MB voor Ondertitels.

`PluginBeheer` start bij aanwezigheid een native programma of apphost; anders start het `dotnet <programma>.dll`. Ontbrekende ASP.NET Core Runtime 10 geeft een duidelijke fout. De Windows x64 DLL-fallback is getest met de voorbeeldplugin tegen Kestrel; `/health`, instellingen en proxy-route slagen. Geen Linux- of ARM-doelmachine getest.

## Nog open

LXC-installatie met pluginselectie, SHA256-controle en behoud bij upgrades; Linux runtime-installatie; Docker multi-arch en compose; Plex/FUSE-beperkingen documenteren; geheugengebruik en starttijd per plugin, en licentiecontrole. Zie opdracht 063 voor de volledige eisen.

## Docker en LXC-voorbereiding

Beide Dockerfiles gebruiken nu ASP.NET Core Runtime 10 naast de AOT-server. De releaseworkflow bouwt en pusht amd64- en arm64-images voor de variant met webclient en de variant met alleen server. `docker-compose.yml` bindt standaard alleen aan localhost; `docker-compose.server.yml` kiest de server-only Dockerfile. In README staan de volume-, netwerk- en Plex/FUSE-uitleg.

De releaseworkflow en lokale release nemen generieke plugin-ZIP's mee in `plugins/`; de serverpakketten hebben checksums voor de LXC-installatie. `deploy/lxc/install.sh` vraagt lokaal om plugin-id's of accepteert een komma-lijst, controleert SHA256, installeert ASP.NET Core Runtime 10 indien plugins gekozen zijn en vervangt pluginbestanden zonder plugin-data te verwijderen. Bash syntaxcontrole slaagt. Er was geen Linux-container beschikbaar om de installer uit te voeren en Docker Desktop draaide niet, dus images zijn niet gebouwd.

Nog open: service en plugins op een echte LXC uitproberen, Linux x64/arm64 generieke ZIP's echt starten, plugin-starttijd/geheugen vergelijken, MSI-runtime installeren en licenties van Dockerhulpmiddelen controleren. Er is niets gepusht of gepubliceerd.

Lokale non-AOT-publish is ook op Windows gebouwd voor `linux-x64` (78.192 bytes apphost) en `linux-arm64` (77.480 bytes apphost); de bijbehorende runtimebestanden zitten naast de apphost. Deze Linux-binaries zijn niet gestart op deze machine. Regressies na de 063-wijzigingen: `dotnet test` 454/454; `npm run lint` 0 fouten (94 waarschuwingen); `npm run build` geslaagd; `npm test` 19/19.
