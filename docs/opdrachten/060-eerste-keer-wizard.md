# Opdracht 060 — Wizard bij de eerste keer (Codex, na 059)

Wens van de eigenaar: een nieuwe gebruiker loopt in eenvoudige stappen door de inrichting. Eigen code, Nederlands.

## Stappen

1. **Welkom**.
2. **Eén gebruiker of meerdere** (zie 059).
3. **Beheerdersaccount** (alleen bij meerdere).
4. **Nieuwsserver**: providerkeuze, adres, poort, TLS, gebruikersnaam, wachtwoord, verbindingen; knop **Testen**.
5. **Spots**: hoeveel dagen ophalen.
6. **Posters en cijfers** (overslaan mag): TMDB- en MDBList-sleutel, met testknop en uitleg waar je ze krijgt.
7. **Downloaden** (overslaan mag): downloadmap, SABnzbd.
8. **Plugins** (overslaan mag): kiezen en kort instellen.
9. **Overzicht en klaar**: eerste synchronisatie starten.

Terug en verder bij elke stap; overslaan kan alles behalve stap 2 en 3. Later opnieuw te starten vanuit de instellingen;
bestaande waarden en geheimen blijven staan als je niets invult.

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
