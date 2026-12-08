# Opdracht 061 — GitHub Actions die alle pakketten opleveren (Codex, samen met 058 punt 8)

Breid `.github/workflows/release.yml` uit zodat hij alles oplevert wat in "Release-pijplijn" van `docs/nog-te-doen.md`
staat: Windows-zip en MSI (059), Linux server x64/arm64, losse webclient, Docker met en zonder webclient, LXC-pakket met
script, elke plugin als eigen ZIP, `SHA256SUMS` en `LEESMIJ.txt` (op basis van `deploy/windows/LEESMIJ.txt`).

- Twee manieren starten: **handmatig** (`workflow_dispatch`) levert alleen downloadbare artefacten, zonder release en
  zonder image te publiceren; een **tag `v*`** maakt de release.
- Eerst tests en webbuild; bij een fout verschijnt er niets.
- Geen geheimen, datamap, `HTML-template/` of WinRAR in een pakket; controleer dat in de workflow.
- Bij een openbaar pakket mag SmartAdmin-bron niet mee; alleen de gebouwde webclient. Meld licentievragen.
- De repo is privé en Actions-minuten zijn beperkt (Windows telt dubbel): bouw niet bij elke push alle platforms.
- Geen tag maken, niet pushen en de workflow niet zelf starten. Meld wat pas na de eerste echte run zeker is.
- Besluit eigenaar: **artefacten na de build weggooien**. Verwijder ze in een laatste stap (ook na een fout) zodra de release of de handmatige download ze niet meer nodig heeft; bij een handmatige run hooguit 1 dag bewaren.
- De GitHub-betaling wordt voorlopig niet opgelost: niets mag van GitHub Actions afhangen. Overweeg `ci.yml` alleen handmatig te starten, zodat een push geen mislukte run geeft; meld dat in het verslag.
