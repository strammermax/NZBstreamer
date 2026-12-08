# 068 - Echte installatiewizard in de MSI, en een eigen icoon

## Aanleiding
De MSI (`src/NZBstreamer.Setup`) kopieert nu alleen bestanden; er is geen enkel keuzescherm. De 059-keuzes
(installatietype, service/tray, client-only, plugins kiezen, accountmodus) staan nog open. Daarnaast heeft
NZBstreamer nergens een eigen icoon: de tray-app, de exe en de MSI tonen de kale standaard-placeholder van
Windows/.NET.

## Deel 1: wizard in de MSI

Bouw een echte WiX-wizard, met eigen dialoogschermen bovenop de standaard WixUI-reeks (zoals we dat eerder
voor het Start-installatieproject hebben opgezet: een eigen keuzescherm na Welcome, met custom actions in C#
voor de logica, en Back/Next-koppelingen tussen de schermen). Geen code van dat project overnemen, dit is
alleen de aanpak (eigen dialogen toevoegen aan WixUI, condities op een MSI-property sturen de dialoogvolgorde).

Schermen, in volgorde:
1. **Welkom** (standaard WiX).
2. **Wat wil je installeren?** — keuze: (a) alles-in-één (server + webclient + tray, één proces), (b) server
   als achtergrondservice met een los tray-programma om te starten/stoppen, (c) alleen een client-exe voor een
   server op een andere pc. Zie `opdrachten/059-msi-en-tray.md` voor de exacte varianten.
3. **Installatiemap** (standaard WiX `InstallDirDlg`).
4. **Gebruikersmodus** — één gebruiker, of meerdere gebruikers (zie `opdrachten/064-aanmelden-met-google.md`
   voor wat "meerdere" betekent voor latere functies; hier alleen de keuze zelf opslaan).
5. **Plugins kiezen** — lijst met vinkjes uit de meegeleverde plugin-zips (niet van internet tijdens de
   installatie; dat is de webwizard uit 060, niet dit scherm).
6. **Opstarten** — automatisch starten bij aanmelden: aan/uit; bureaublad- en startmenu-snelkoppeling: aan/uit.
7. **Bevestigen** (standaard `VerifyReadyDlg`), dan voortgang, dan **Klaar**, met een aankruisvakje
   "NZBstreamer nu openen" (alleen tonen bij installatietype a of b, niet bij client-only).

Technisch:
- Custom actions in C# (los .csproj, zoals het voorbeeldproject deed), aangeroepen vanuit de WXS.
- Bij upgrade (zelfde dag, hogere `.nr`) de eerder gekozen antwoorden hergebruiken in plaats van opnieuw te
  vragen, als dat zonder te veel werk kan; anders gewoon opnieuw vragen en noteren als bekende beperking.
- Niets van dit scherm overschrijft een bestaande `data`-map of gebruikersinstellingen.

## Deel 2: een eigen icoon

Geen enkel bestaand plaatje overnemen (niet uit `HTML-template/`, dat gaat nooit mee met de app, en niet van
Start/Loek). Maak een eigen, simpel icoon:
- Vectorbasis (SVG), omgezet naar een multi-size `.ico` (16/32/48/256px) via een los buildscript of NuGet-taak,
  zodat het reproduceerbaar is en niet een los binair bestand dat niemand kan aanpassen.
- Stijl: donkere achtergrond, simpel symbool dat met streamen/afspelen te maken heeft (bijvoorbeeld een
  afspeel-driehoek binnen een cirkel of wolkvorm), kleur die bij de bestaande kaartkleuren in de webclient past
  (zie `web/src/views/spots/soort.ts` voor het bestaande kleurenpalet). Geen tekst/letters in het icoon nodig.
- Toepassen op: `NZBstreamer.Desktop` (tray-icoon en exe-icoon), `NZBstreamer.Server`-exe, de MSI zelf
  (Add/Remove Programs), en de bureaublad-/startmenu-snelkoppelingen die 059 al aanmaakt.
- Lever ook een los `favicon`/web-icoon voor de webclient op basis van hetzelfde ontwerp (aparte, kleine klus,
  mag in dezelfde opdracht).

## Testen
- MSI bouwen en **handmatig** doorlopen door de eigenaar (een MSI-wizard is niet geautomatiseerd te testen);
  noteer in het verslag welke stappen gecontroleerd zijn.
- Controleer dat het icoon op alle genoemde plekken verschijnt (taakbalk, systeemvak, Verkenner,
  Programma's en onderdelen, snelkoppelingen).
