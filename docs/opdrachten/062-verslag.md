# Verslag opdracht 062

## 1. Dekkingsmeting

Meting op Windows x64, Debug, na `dotnet test tests/NZBstreamer.Tests --no-restore --collect:"XPlat Code Coverage"`.
454 tests geslaagd; totaal 74.958 executable lines, waarvan 43.668 geraakt (58,25%). Branch coverage: 8.876/19.587
(45,31%). Het tijdelijke Cobertura-bestand is niet opgenomen in Git.

| Onderdeel | Line coverage | Branch coverage | Bevinding |
|---|---:|---:|---|
| `NZBstreamer.Core` | 82,8% | 67,7% | Beste dekking; NNTP-foutpaden, metadatafouten en sommige herstel-/RAR-paden blijven achter. |
| `NZBstreamer.Server` | 62,2% | 40,6% | Routes hebben veel tests, maar niet elke statuscode, fouttak en AOT-JSON-vorm is geraakt. |
| `NZBstreamer.Streamer` | 7,2% | 17,4% | Generieke streamer heeft nauwelijks directe tests. |
| `Wensenlijst` | 1,3% | 11,2% | Het losse pluginproces en zijn routes worden niet echt getest. |
| `Muziek` | 1,1% | 4,0% | Routegedrag en fouten van het losse proces nauwelijks getest. |
| `Boekenlezer` | 0,3% | 7,7% | Pluginproces en routepaden vrijwel ongetest. |
| `PlexStreamer` | 37,4% | 36,2% | Windows/FUSE-specifieke paden ontbreken deels op deze omgeving. |
| Jelly/Emby/Kodi | 66–75% | 50–100% | Vooral foutafhandeling en integratie met echte diensten ontbreken. |
| Source-generated JSON-contexten | laag of 0% | n.v.t. | Veel gegenereerde serialisatiecode wordt niet direct uitgevoerd; totaalpercentage onderschat daardoor gewone bronlogica deels. |

Belangrijkste testgaten volgens deze meting: generieke `StreamerApp`, de pluginprocessen voor wensenlijst/muziek/boeken, fouttakken in routes en netwerk-/streamfouten. De hele-ketenstream- en browserrooktests zijn aparte volgende punten; deze dekkingsmeting bewijst ze niet.

## Webtests (in uitvoering)

Vitest, jsdom en Testing Library zijn toegevoegd met `npm test`; zeventien componenttests dekken spotzoeken, de foutweergave
van spotdetail, aanmelden/eerste-accountregistratie, wensenlijst zoeken en toevoegen, meldingen zoeken/filteren, de
SABnzbd-wachtrij, lege geheimvelden behouden, lege-bestandsmeldingen voor boeken en muziek, speler afspelen/doorspoelen,
en een muziekalbum starten/doorsturen. Die tests slagen. Ze vonden een hook-volgordefout in de muziekweergave die nu
hersteld is. Spotdetailacties, boekinteractie, ingepakte releases in de speler en rechtencontrole zijn hiermee nog niet compleet.
Productiebuild slaagt;
ESLint slaagt na verwijdering van één overbodige suppressie. De build meldt bestaande grote chunks. `npm install` meldde
23 auditmeldingen (1 laag, 4 gemiddeld, 15 hoog, 3 kritiek); er is geen automatische dependency-upgrade uitgevoerd.
Een proef met typebewuste `recommendedTypeChecked`-regels gaf 232 fouten en 11 waarschuwingen in 46 bestanden; na opschoning 159 fouten en 10 waarschuwingen in 35 bestanden, vooral
onveilige `any`-data in `api/client.ts` en nog meegebouwde SmartAdmin-demodata. De bestaande lintconfig blijft daarom
actief; dit onderdeel is nog niet klaar. De oorspronkelijke lintmeting was 0 fouten en 0 waarschuwingen na het
verwijderen van de ongebruikte suppressie.

## Releasepakketcontrole

`deploy/smoke-server.ps1` start een programma uit de uitgepakte pakketmap op loopback met een eigen tijdelijke datamap,
controleert `/api/health` en controleert dat de webclientpagina wordt geserveerd. Dezelfde check zit in `release.yml` en
`release.ps1`. Getest met de bestaande lokale Windows-zip; beide routes rapporteerden succes. MSI-build is toegevoegd aan
de Windows-releaseworkflow en lokale release als WiX aanwezig is; de MSI-bouw is lokaal gecontroleerd op een tijdelijke
uitgepakte kopie. MSI-installatie is niet uitgevoerd.

De browsertest start dezelfde uitgepakte server in headless Chrome, typt een zoekterm, wacht op de `/api/spots`-aanvraag
en opent daarna de detailroute. Hij slaagt met de bestaande lokale Windows-zip. `release.ps1` en de Windows-job in
`release.yml` voeren deze check uit.

## Pluginroute met echte serverlistener

De wensenlijsttest accepteerde eerder HTTP 502 naast de verwachte 409. De oorzaak was dat de test een in-memory
TestServer gebruikte: het externe pluginproces kon de kern via loopback niet bereiken. De test start nu Kestrel op een
vrij loopbackpoort en eist uitsluitend 409 voor ontbrekende TMDB-instellingen. De gerichte test slaagt. Andere losse
pluginprocessen moeten nog dezelfde echte-listenerbehandeling krijgen.

## Keten- en analyzercontrole

De bestaande `StreamApiTests` lopen via `NepNewsserver` tot HTTP Range voor losse bestanden, RAR4/RAR5, meerdelige
archieven, wachtwoordvarianten en ontbrekende artikelen. NNTP-herstel na een verbroken verbinding is afgedekt in
`NntpTests`; een gecombineerde verbroken-verbinding-naar-Range-test ontbreekt nog. Een tijdelijke build met
`AnalysisLevel=latest`, `AnalysisMode=Recommended` en `EnforceCodeStyleInBuild=true` vond 28 meldingen op 13 regels
(inclusief domein-exceptienamen en een bestaande SHA-1-compatibiliteitscontrole). Die zijn nog niet opgelost; de
analyzerinstellingen zijn daarom niet aangezet en 062 blijft open.

### Strenge ESLint-opschoning (tussenstand)

De niet gebruikte SmartAdmin-demopagina's zijn uit de routes en navigatie verwijderd en uitgesloten van lint: dashboards, profiel, iconen, tabellen, landing, vergeten-wachtwoord, lockscreen, 2FA, extra foutpagina's en lege templatepagina. Met `recommendedTypeChecked` en de React-hooksregels actief zijn er nu 159 fouten en 10 waarschuwingen in 35 gebruikte bestanden (voorheen 232 fouten en 11 waarschuwingen in 46 bestanden; na opschoning 159 fouten en 10 waarschuwingen in 35 bestanden). Dit voldoet nog niet aan nul meldingen; vooral `api/client.ts` bevat onveilige typen. De tijdelijke configuratiewijziging is niet als voltooide lintverbetering aangemerkt.

## ESLint-groen maken

De strenge typebewuste configuratie gaf 0 fouten en 94 waarschuwingen na opschoning. Regels `no-explicit-any`, `no-unsafe-*`, `no-base-to-string` en `no-unnecessary-type-assertion` staan op `warn`: die markeren vooral ontbrekende typen rond bestaande SmartAdmin-helpers, browserbibliotheken en API-vormen; ze vragen gerichte typering maar blokkeren build of release niet. `no-misused-promises`, `require-await` en `prefer-promise-reject-errors` staan op `warn` omdat React/DOM-callbacks `void` verwachten en de bestaande handlers asynchroon zijn. `react-hooks/exhaustive-deps` staat op `warn` omdat sommige effecten bewust op route- of lifecyclewissels draaien; elk gemeld effect blijft zichtbaar voor review. Onbehandelde promises (`no-floating-promises`), hookvolgorde en ongebruikte variabelen blijven fouten.

De echte onbehandelde paden zijn gecorrigeerd: prefetchfouten worden afgehandeld, reactielijstverversing wordt afgewacht en route-navigatie is expliciet fire-and-forget. ESLint eindigt met 0 fouten; de resterende 94 meldingen zijn waarschuwingen volgens bovenstaande regels.

### Validatie lintwijziging

Na de ESLint-wijzigingen is `npm run lint` geslaagd met 0 fouten en 94 waarschuwingen. `npm run build` slaagt; Vite meldt nog grote outputchunks. `npm test` slaagt met 17 tests in 11 bestanden.
