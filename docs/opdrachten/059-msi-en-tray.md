# Opdracht 059 — Windows-installer (MSI) met tray-icoon (Codex, na 058 punt 6)

Wens van de eigenaar. Eigen code; niets uit Start (Loek) overnemen, alleen de bediening als voorbeeld.

## Keuze tijdens de installatie

1. **Alles in één programma**: één exe met server en webclient. Sluit je het programma, dan werkt niets meer; zeg dat bij
   de keuze.
2. **Service + tray** (aanbevolen): de server draait als Windows-service (ook zonder aangemelde gebruiker); een los
   tray-programma bedient hem.
3. **Plugins** (bij 1 en 2): per plugin aanvinken welke mee geïnstalleerd worden.

## Tray-icoon

Menu: **Openen** (standaard, ook bij dubbelklik), **Openen in browser**, **Terminal** (logboek meekijken), **Sluiten**.
Bij keuze 2 ook **Server starten**, **Server stoppen** en **Server herstarten**, met zichtbaar of de server draait.
"Sluiten" stopt bij keuze 1 de server, bij keuze 2 alleen het tray-icoon.

## Eisen

- Starten en stoppen werkt zonder telkens beheerdersrechten te vragen; geef alleen rechten op deze ene service en
  alleen aan de aangewezen gebruiker of groep. De service draait niet als LocalSystem als een beperkter account volstaat.
- Gegevensmap (instellingen en geheimen) blijft bij upgrade en verwijderen behouden; verwijderen vraagt of hij weg mag.
- De poort is instelbaar; de firewall wordt alleen na een uitdrukkelijke keuze opengezet.
- Externe programma's alleen meeleveren als hun licentie dat toestaat (geen WinRAR). Controleer ook de voorwaarden van
  het gekozen installergereedschap en meld ze.
- Het MSI wordt door `release.yml` gebouwd. Geen tag maken, niets publiceren.
- Niet installeren op de machine van de eigenaar; meld wat nog handmatig getest moet worden. Niet in `web/` werken.
