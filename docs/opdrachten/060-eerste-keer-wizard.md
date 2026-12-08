# Opdracht 060 — Wizard bij de eerste keer (Codex, na 059)

Wens van de eigenaar: een nieuwe gebruiker loopt in eenvoudige stappen door de inrichting. Eigen code, Nederlands.

## Stappen

| # | Inhoud | Overslaan |
|---|---|---|
| 1 | Welkom en taal | – |
| 2 | Alleen ik, of meerdere gebruikers (dan beheerdersaccount), zie 059 | nee |
| 3 | Nieuwsserver met testknop | nee |
| 4 | **Wat wil je doen?** films en series, muziek, boeken, ondertitels, wensenlijst, Jellyfin, Plex, Kodi, Emby, SABnzbd | ja |
| 5 | Per bijbehorende plugin: installeren, instellen, testen | ja |
| 6 | Alleen wat de keuzes nodig hebben (TMDB/MDBList, downloadmap, aantal dagen spots) | ja |
| 7 | Overzicht en starten (eerste synchronisatie) | – |

De gebruiker kiest wat die wil doen, niet welke plugin; de wizard zoekt de plugins erbij. Terug en verder bij elke stap.
Later opnieuw te starten; bestaande waarden en geheimen blijven staan als je niets invult.

## Plugins ophalen

- De server leest een **catalogus** (naam, uitleg, versie, bij welk doel, controlegetal, handtekening) en downloadt alleen
  wat gekozen is. Bron instelbaar; standaard straks GitHub-releases van de openbare repo.
- Alleen ondertekende en kloppende bestanden installeren (zie het voorstel voor de plugin-updater; dezelfde catalogus).
- Zolang de repo privé is: plugins meegeleverd in de installatie of zelf een ZIP kiezen. Nooit een GitHub-token in het
  programma. Bouw het downloaden nu al en test het met een nagebootste catalogus.
- Zonder internet werkt de wizard ook.

## Twee versies, dezelfde stappen en dezelfde controles

- **Webversie** (`web/`): verschijnt vanzelf zolang de inrichting niet is afgerond.
- **Consoleversie**: bijvoorbeeld `nzbstreamer --wizard`, voor een server zonder scherm. Wachtwoorden worden niet getoond
  en niet als opdrachtregelargument gevraagd. `deploy/lxc/install.sh` biedt hem na de installatie aan en werkt ook
  zonder vragen (onbeheerde installatie).

## Veiligheid

- Een bestaande installatie (instellingen of accounts aanwezig) krijgt de wizard niet vanzelf.
- Zolang de inrichting open staat, mag niet de eerste de beste op het netwerk de beheerder worden: vanaf een andere
  machine vraagt de webversie een eenmalige **installatiecode** die in de console en het logboek van de server staat.
  Na afronden vervalt de code en zijn de wizardroutes alleen voor beheerders.
- Geheimen nooit loggen, teruggeven of in de browser bewaren.

## Klaar wanneer

Tests voor: eerste keer tegenover bestaande installatie, installatiecode, opnieuw starten zonder gegevensverlies en de
consoleversie met nagebootste invoer. Webchecks groen. Niets op deze machine installeren.
