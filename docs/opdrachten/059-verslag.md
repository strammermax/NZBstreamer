# Verslag opdracht 059

- MSI-ProductVersion vertaalt nu datumversies naar drie numerieke delen, bijvoorbeeld `2026.12.08.2` → `26.12.802`.
- De MSI is gebouwd tegen de bestaande uitgepakte Windows-release; dit leverde 55.808.608 bytes op. Hij is niet geïnstalleerd.
- Nog open: installatietypen en service/tray-keuze, client-only variant, instelbare poort/firewall/accountmodus, behoud van gegevens bij verwijderen, MSI-upgrade vanaf dezelfde datum en juridische licentiecontrole.
- Handmatig testen op een schone Windows-machine blijft nodig; de eigenaar-machine is niet gewijzigd.

## Losse exe

De server is als self-contained single-file publish in een ZIP-resource van de WinForms-traylauncher ingebed. De launcher pakt hem uit naar een unieke map onder `%TEMP%`, controleert dat alle paden binnen die map vallen, start de server zonder console en verwijdert die map bij normaal afsluiten. De release rooktest start alleen de exe vanuit een lege map en controleert `/api/health` en de webpagina. Op deze machine slaagde dat in 1.061 ms; de exe is 157.558.938 bytes. De MSI-keuzes (service/client/accountmodus), upgrades en externe licenties blijven open.

## Opstarten en snelkoppelingen

Het systeemvakmenu kan automatisch starten bij aanmelden inschakelen of uitschakelen via de HKCU Run-sleutel (standaard uit). Dezelfde menuactie maakt snelkoppelingen op het bureaublad en in Start-menu; beide gebruiken de gekozen datamap. `dotnet build src/NZBstreamer.Desktop` slaagt. De menuacties en snelkoppelingen zijn niet uitgevoerd, zodat er niets aan deze Windows-installatie is toegevoegd; nog handmatig testen.
