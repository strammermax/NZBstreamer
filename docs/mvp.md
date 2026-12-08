# MVP: de eerste versie (afgesproken met de eigenaar, 8 december 2026)

## Pakketten

1. Windows MSI (`opdrachten/059-msi-en-tray.md`).
2. Windows: alles in één exe, voor één gebruiker.
3. Docker: alleen server.
4. Docker: server + webclient.
5. Linux/LXC: installatiescript.
6. Client voor een server elders: **voorstel, nog niet bevestigd** (Windows client-exe in de MVP, Docker met alleen de
   webclient later).

Plugins zijn generiek: één ZIP voor alle platforms (`opdrachten/063-lxc-met-plugins.md`).

## Processor en besturingssysteem

Minimaal 64-bits. 32-bits valt buiten de MVP.

| Pakket | Windows x64 | Windows arm64 | Linux x64 | Linux arm64 | macOS |
|---|---|---|---|---|---|
| MSI en alles-in-één exe | ja | later | – | – | – |
| Docker (server, server+client) | Docker Desktop | Docker Desktop | ja | ja | Docker Desktop |
| Linux-pakket / LXC | – | – | ja | ja | – |
| Plugins (generiek) | ja | ja | ja | ja | later |
| Webclient in de browser | ja | ja | ja | ja | ja |

## Linux-installatiescript

Het script stelt **alleen** de vraag wat geïnstalleerd wordt: server + webclient, alleen server, of alleen webclient
(dan ook het serveradres). Het toont daarna het adres en de installatiecode. Al het andere gaat via de wizard bij het
eerste opstarten. Zonder vragen kan ook (opties); opnieuw draaien is bijwerken.

## Openbaar maken: pas als de versie goed genoeg is

- [ ] Een film, een boek en een album werken van begin tot eind met een echte nieuwsserver.
- [ ] Wizard, MSI en Docker getest op een schone machine.
- [ ] Servertests en webtests groen, analyzers en ESLint zonder waarschuwingen.
- [ ] GitHub-controles draaien (betaling/limiet van het account oplossen) en zijn groen.
- [ ] Plugins ondertekend.
- [ ] Openbare repo met een schone eerste commit (geen oude geschiedenis of privé-e-mailadres), controle op geheimen.
- [ ] Projectlicentie gekozen; licenties van WinFsp en andere onderdelen nagelopen.

## SmartAdmin (besluit eigenaar)

De eigenaar gebruikt delen van de gekochte SmartAdmin-code, zet die in GitHub en neemt het risico. Maatregelen:
alleen gebruikte delen meenemen (demopagina's eruit), `HTML-template/` en het zip-pakket nooit in git of een release, en
in `THIRD-PARTY.md` vermelden dat de opmaak op SmartAdmin is gebaseerd en niet onder de projectlicentie valt.

## Splitsing bij openbaar maken (eigenaar: SmartAdmin-broncode mag niet openbaar)

Dit vervangt "zet die in GitHub" hierboven voor een **openbare** repo; zolang alles privé is verandert er niets.

- Openbare repo `NZBstreamer` (schone eerste commit, zonder de huidige geschiedenis): server, plugins, tests, documentatie,
  scripts. Privé repo `NZBstreamer-web`: de webclient.
- De **gebouwde** webclient zit wel in elke release van `NZBstreamer`: `release.ps1` haalt de privé webrepo op, bouwt hem
  en zet het resultaat in de zip, exe, MSI en Docker-image. Geen bronbestanden of sourcemaps mee; controleer dat.
- Zonder toegang tot de webrepo bouwt de openbare code een server zonder webpagina, met een duidelijke melding.
- GitHub Actions heeft voor de webrepo een alleen-lezen sleutel nodig; tot die tijd alleen lokaal uitbrengen.
- Nog na te kijken door de eigenaar: mag de gebouwde webclient aan anderen verspreid worden?
- Uitvoeren pas wanneer de eigenaar openbaar wil gaan.
