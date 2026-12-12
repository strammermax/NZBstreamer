# Overdracht NZBstreamer LXC-release

## Doel

Publiceer een Linux-release waarmee Camiel een schone installatie kan testen op `pve-nas`. De losse `NZBstreamer-lxc.sh` moet de nieuwe Linux-pakketten ophalen. De webwizard hoort bij de eerste ingebruikname direct om een gebruikersnaam en wachtwoord voor de beheerder te vragen. Een server in LXC vereist accounts.

## Stand van zaken op 12 december 2026

- Werkmap `D:\Project\NZBstreamer`. GitHub-repo `strammermax/NZBstreamer`.
- GitHub-`main` staat op [cf7d42e](https://github.com/strammermax/NZBstreamer/commit/cf7d42ef4a9a2e8707d9c725bcd781dc5035653b). Die commit bevat de LXC-accountinstelling, de serverstatus voor de eerste inrichting en de aangepaste webwizard. De lokale checkout loopt achter. Dezelfde bronwijzigingen staan daar nog in de werkboom. Behoud ook de overige lokale wijzigingen en ongetrackte bestanden. Gebruik bij voorkeur een aparte, schone checkout van de GitHub-commit voor de release.
- De nieuwste gepubliceerde `pc-v`-release is `pc-v2026.12.09.5`. Daardoor haalt de reeds gepubliceerde launcher bij een herinstallatie nog een server en webclient zonder de nieuwe wizard op.
- De serverbuild, TypeScript-controle, productiebuild van de webclient en lokale self-contained Linux-x64-publish zijn geslaagd. De Linux-publish gaf `NU1900` omdat de sessie de NuGet-kwetsbaarheidsgegevens niet kon ophalen. Voor die testbuild is alleen `NU1900` teruggezet naar een waarschuwing.
- [CI-run 48963358556](https://github.com/strammermax/NZBstreamer/actions/runs/48963358556) is afgerond. Web, tests en de drie AOT-builds zijn geslaagd. De Docker-job is mislukt bij `docker build -t nzbstreamer:ci .`. De precieze fout uit die job is nog niet onderzocht.
- Lokaal testpakket `D:\workspace\NZBstreamer-lxc-test-cf7d42e-linux-x64.tar.gz`. Dit pakket bevat een Linux-x64-server, webclient en LXC-installatiebestanden. Het bevat geen pluginbundel en is niet geschikt als volledige release.
- Camiel heeft in zijn eigen PowerShell succesvol ingelogd met `gh auth login --hostname github.com --web` als `strammermax`. Vanuit de grafische Codex-sessie gaf `gh api user` daarna nog HTTP 401. Verifieer de API-toegang in ChatGPT CLI met `gh api user --jq .login`. Er hoeven geen tokens gedeeld te worden.

## Release uitvoeren

1. Verifieer de remote head en GitHub-toegang. Werk vanuit een schone `main` die de wizardcommit bevat. Behoud de huidige vuile werkboom.
2. Gebruik het bestaande `release.ps1` vanuit die checkout voor een volledige `pc-v`-release. Gebruik een nieuw versienummer. Publiceer met de ingebouwde publicatiemodus of bouw eerst en upload de gecontroleerde bestanden via de werkende GitHub CLI. Controleer dat de losse launcher, Linux-x64 en Linux-arm64, pluginbundels, catalogus en checksums aanwezig zijn. Bouw vanaf de wizardcommit of een nieuwere commit die deze wijziging bevat.
3. Controleer op GitHub dat de nieuwe release zichtbaar is, dat beide Linux-assets een SHA-256-digest hebben en dat de losse launcher naar dezelfde versie verwijst bij het ophalen. De launcher bepaalt de nieuwste passende release via de GitHub Releases API.
4. Test een schone LXC naast de bestaande installatie. Kies **Allebei**, selecteer enkele serverplugins en kies **Default**. Controleer de healthcheck, de aanmeld-API via Nginx en de webwizard vanaf een andere computer. Maak een beheerder aan, rond de wizard af en controleer daarna de normale aanmelding. Verifieer ook dat de gekozen plugins starten en dat de console bij inloggen beide actuele adressen toont.

## Lokale optie voor toekomstige LXC-releases

`.github/workflows/lxc-release.yml` is een lokaal, ongecommit concept dat met GitHub Actions een aparte `lxc-v`-release bouwt. In `deploy/lxc/NZBstreamer-lxc.sh` staat lokaal de bijbehorende detectie van `lxc-v` naast `pc-v`. Deze twee wijzigingen zijn niet getest of gepubliceerd. Ze zijn geen vereiste voor de eerstvolgende volledige release via `release.ps1`. Beoordeel ze samen als je de losstaande LXC-release verder wilt uitwerken.

## Proxmox

De laatst waargenomen NZBstreamer-container was **139** op `pve-nas`, toen op `192.168.20.215`. Het IP kan door DHCP veranderen. SSH vanuit de grafische Codex-sessie kreeg op `192.168.1.97:22` een verbindingsfout. Camiel kon vanuit zijn eigen terminal wel via SSH op de host. Controleer vóór een test het actuele CTID en IP. Verwijder de bestaande container niet voor de test.
