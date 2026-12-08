# Verslag opdracht 061

- `release.yml` test nu eerst met `dotnet test`, `npm run lint`, `npm test` en `npm run build`; pakketjobs wachten op die groene stap.
- `workflow_dispatch` bouwt downloadbare artefacten met één dag bewaartijd. Alleen `v*`-tags maken GitHub Releases en publiceren beide Docker-images. Na een tagrun verwijdert een laatste job de interne workflowartefacten.
- Pakketten bevatten de gebouwde webclient, platformserver, generieke plugin-ZIP's, checksums, LXC-installatiescript en `LEESMIJ.txt`; de Windowsmatrix maakt ook de MSI. Er is een losse Linux-webclient-archive toegevoegd.
- De pakketstap faalt bij `secrets.json`, `test.json`, datamappen, `HTML-template`, WinRAR of debugbestanden. `.dockerignore` sluit `test.json` uit.
- Lokaal na de wijzigingen: ESLint 0 fouten (94 waarschuwingen), webbuild geslaagd, 19 webtests geslaagd, 454 servertests geslaagd. YAML syntaxiscontrole en `git diff --check` slagen.
- Geen workflow gestart (zoals gevraagd). De eerste echte run moet Actions-hosts, WiX/MSI, Linux ARM, Docker multiarch, artifactoverdracht en release-assets nog bevestigen. SmartAdmin-verspreidingslicentie blijft eigenaarcontrole.
- Nog niet af: het losse Linux-webclientpakket heeft geen meegeleverde reverse-proxyconfiguratie of invulbare serveradresinstelling; Range/auth moeten daardoor nog op een echte proxy worden gevalideerd. Docker, LXC en MSI zijn niet op hun doelomgeving uitgevoerd.
- `ci.yml` blijft bij pushes en PR's draaien: de optie om die alleen handmatig te starten is niet gekozen, omdat dat regressiecontrole bij wijzigingen uitschakelt. GitHub-betalingslimieten blijven een externe beperking.
