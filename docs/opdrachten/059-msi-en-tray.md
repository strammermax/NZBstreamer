# Opdracht 059 — Windows-installer (MSI) met tray-icoon (Codex, na 058 punt 6)

Wens van de eigenaar. Eigen code; niets uit Start (Loek) overnemen, alleen de bediening als voorbeeld.

## Keuze tijdens de installatie

1. **Alles in één programma**: één exe met server en webclient. Sluit je het programma, dan werkt niets meer; zeg dat bij
   de keuze.
2. **Service + tray** (aanbevolen): de server draait als Windows-service (ook zonder aangemelde gebruiker); een los
   tray-programma bedient hem.
3. **Plugins** (bij 1 en 2): per plugin aanvinken welke mee geïnstalleerd worden.
4. **Alleen client**: een exe zonder server, voor een server op een andere pc. Het adres van die server vul je in (en is
   later te wijzigen); tray-menu zonder serverknoppen. De exe toont de webclient van die server of van zichzelf; kies de
   eenvoudigste veilige manier, en controleer aanmelden, streamen en doorspoelen.

## Keuze 1 is voor één gebruiker (besluit eigenaar)

De server is hier een onderdeel van de app:

- Geen aanmelden en geen gebruikersbeheer: het scherm Gebruikers en alles rond accounts is niet zichtbaar.
- De server luistert **alleen op 127.0.0.1**, met een vrije poort, en is niet vanaf andere apparaten bereikbaar. Omdat er
  geen aanmelden is, mag dat niet instelbaar zijn; wil iemand toegang vanaf het netwerk, dan is keuze 2 bedoeld.
- Controleer ook dat andere websites in de browser de lokale server niet kunnen bedienen (Host- en Origin-controle).
- Geen adres of poort om in te vullen; starten van de app start alles, sluiten stopt alles.

## Eén gebruiker of meerdere (besluit eigenaar, vervangt het "niet instelbaar" hierboven)

De keuze **Eén gebruiker** / **Meerdere gebruikers** zit in de installatie (keuze 1 en 2) en is later te wijzigen in de
instellingen:

- **Eén gebruiker** (standaard bij keuze 1): geen aanmelden, geen gebruikersbeheer, alleen op 127.0.0.1.
- **Meerdere gebruikers** (standaard bij keuze 2): aanmelden en gebruikersbeheer aan; pas dan mag de server vanaf het
  netwerk bereikbaar zijn.
- Overschakelen naar meerdere gebruikers vraagt eerst een beheerdersaccount, vóórdat de server op het netwerk luistert.
- Terugschakelen vraagt een beheerder en een bevestiging, zet de server weer op 127.0.0.1 en bewaart de accounts en hun
  gegevens.
- Docker en LXC houden hun huidige gedrag; beschrijf daar het risico van netwerktoegang zonder accounts.

## Tray-icoon

Menu: **Openen** (standaard, ook bij dubbelklik), **Openen in browser**, **Terminal** (logboek meekijken), **Sluiten**.
Bij keuze 2 ook **Server starten**, **Server stoppen** en **Server herstarten**, met zichtbaar of de server draait.
"Sluiten" stopt bij keuze 1 de server, bij keuze 2 alleen het tray-icoon.

## Geen zwart venster (eigenaar, na de eerste test)

- Een gewone gebruiker ziet **nooit een consolevenster**: niet bij de desktop-exe, de service, de client-exe of de
  plugins en hulpprogramma's die de server start.
- Starten toont alleen het tray-icoon en opent de webpagina in de browser (nogmaals starten opent alleen de pagina,
  geen tweede server). Het adres hoeft de gebruiker niet te kennen.
- Meekijken kan via **Terminal** in het tray-menu; fouten bij het starten komen als gewone melding in beeld.
- De zip zonder installer krijgt hetzelfde: een programma om op te dubbelklikken zonder venster. De consoleversie blijft
  voor Linux, Docker en LXC.

## Eisen

- Starten en stoppen werkt zonder telkens beheerdersrechten te vragen; geef alleen rechten op deze ene service en
  alleen aan de aangewezen gebruiker of groep. De service draait niet als LocalSystem als een beperkter account volstaat.
- Gegevensmap (instellingen en geheimen) blijft bij upgrade en verwijderen behouden; verwijderen vraagt of hij weg mag.
- De poort is instelbaar; de firewall wordt alleen na een uitdrukkelijke keuze opengezet.
- Externe programma's alleen meeleveren als hun licentie dat toestaat (geen WinRAR). Controleer ook de voorwaarden van
  het gekozen installergereedschap en meld ze.
- Het MSI wordt door `release.yml` gebouwd. Geen tag maken, niets publiceren.
- Niet installeren op de machine van de eigenaar; meld wat nog handmatig getest moet worden. Niet in `web/` werken.

## Versienummer (besluit eigenaar)

Releases heten `jjjj.mm.dd`, een tweede of latere op dezelfde dag `jjjj.mm.dd.2`, `.3` (zie `release.ps1`). Gebruik dit ook in
`release.yml`. Een MSI-`ProductVersion` mag niet met 2026 beginnen (eerste twee delen hooguit 255, vierde deel telt niet
bij upgrades): reken om naar `jj.m.(dag*100+volgnummer)`, bijvoorbeeld 2026.12.08.2 → 26.12.802, en toon overal elders
de datumversie. Test dat een tweede release op dezelfde dag als upgrade werkt.

## Echt één exe (eigenaar mist dit nog, MVP-punt 2)

Lever naast de zip één los bestand `NZBstreamer-<versie>.exe`: server, webclient en tray-programma in dat ene bestand.
Downloaden, dubbelklikken, klaar: geen uitpakken, geen `wwwroot`-map of tweede exe ernaast. Gegevens blijven in
`%LOCALAPPDATA%\NZBstreamer\data`. Voeg het toe aan `release.ps1` en `release.yml`, test het in een lege map en meld
grootte, starttijd en wat het eventueel tijdelijk uitpakt (en dat dat veilig en opgeruimd gebeurt).
