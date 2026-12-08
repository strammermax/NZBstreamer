# Verslag opdracht 063

## Generieke pluginpakketten

`plugins.ps1` maakt zonder RID één ZIP per plugin. De portable publish bevat native runtime-assets voor `win-x64`, `win-arm64`, `linux-x64` en `linux-arm64`; overige runtime-mappen zijn verwijderd. Gemeten ZIP-grootte is circa 4,1 MB voor plugins met SQLite en circa 0,16 MB voor Ondertitels.

`PluginBeheer` start bij aanwezigheid een native programma of apphost; anders start het `dotnet <programma>.dll`. Ontbrekende ASP.NET Core Runtime 10 geeft een duidelijke fout. De Windows x64 DLL-fallback is getest met de voorbeeldplugin tegen Kestrel; `/health`, instellingen en proxy-route slagen. Geen Linux- of ARM-doelmachine getest.

## Nog open

LXC-installatie met pluginselectie, SHA256-controle en behoud bij upgrades; Linux runtime-installatie; Docker multi-arch en compose; Plex/FUSE-beperkingen documenteren; geheugengebruik en starttijd per plugin, en licentiecontrole. Zie opdracht 063 voor de volledige eisen.
