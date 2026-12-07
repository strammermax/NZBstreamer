# Voorstel PlexStreamer

PlexStreamer wordt een gewone .NET-plugin boven op `NZBstreamer.Streamer`; de Plex-specifieke laag levert alleen een alleen-lezen virtuele map en een verversactie. De virtuele map toont de filmmappen, posters, ondertitels en NFO-bestanden uit de bronmap, plus per direct-streambare film een videobestand met vooraf bekende lengte. Releases die ingepakt zijn of geen betrouwbare lengte hebben, komen niet in Plex te staan.

Bij het meten vraagt de plugin de kern om metadata en de exacte bestandsgrootte. Bij lezen haalt de filesystem-adapter alleen de gevraagde bytebereiken op, in blokken van 8 MiB met een begrensde cache; zo wordt geen volledige film lokaal opgeslagen. De streamkey blijft plugingebonden en wordt ingetrokken wanneer het item of de plugin wordt verwijderd.

De .NET-code blijft gedeeld; alleen de mount-adapter verschilt per platform: FUSE 3 op Linux en WinFsp op Windows, via een kleine native interop-laag die geschikt moet zijn voor Native AOT. Op Linux zijn `libfuse3`, `/dev/fuse` en toestemming om te mounten nodig; op Windows moet WinFsp geïnstalleerd zijn. Voor implementatie bouw ik eerst een minimale AOT-proef die op beide systemen mount, een bestand met vaste lengte toont en range-reads correct afhandelt; daarna pas voeg ik de adapters aan de plugin toe.

De tests gebruiken een nagebootste byte-rangebron en filesystem-adapter om bestandsgrootte, cache, afgebroken reads, verborgen ingepakte releases en opruimen te controleren. Voor de eerste echte proef moeten Linux FUSE en Windows WinFsp elk eenmaal op een machine met Plex getest worden. Dit voorstel vraagt nog geen wijziging aan de bestaande Jellyfin-, Emby- of Kodi-plugins.
