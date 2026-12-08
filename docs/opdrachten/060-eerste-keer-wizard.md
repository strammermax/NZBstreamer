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

**Besluit eigenaar (8 december):** de bron is de releases van de openbare repo `strammermax/NZBstreamer`. Daar staan ook de plugins. Alleen de broncode van de webclient komt in de privérepo `NZBstreamer-web`. Haal de plugins uit de release die bij de eigen versie hoort (tag `pc-v<versie>`, ook als het een pre-release is).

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

## Inrichting uit een bestand (wens eigenaar, voorrang: testen zonder 5x per dag de wizard)

- Staat er bij een open inrichting een `test.json` **naast de exe** (of is een pad opgegeven met `--inrichting <bestand>`
  of `NZBSTREAMER_INRICHTING`), lees die in, sla alles op zoals de wizard zou doen en sluit de wizard af.
- Inhoud: gebruikersmodus (en beheerder), nieuwsserver, TMDB/MDBList-sleutel, downloadmap, SABnzbd, aantal dagen spots,
  gekozen plugins met hun instellingen. Lever `test.voorbeeld.json` met nepwaarden en uitleg mee.
- Alleen bij een nog niet ingerichte installatie; bestaande instellingen worden nooit overschreven.
- Het bestand bevat wachtwoorden: zet `test.json` in `.gitignore` en `.dockerignore`, neem hem nooit op in een pakket,
  log geen waarden en zeg in de uitleg dat de gebruiker het bestand zelf veilig bewaart. Het wordt niet verwijderd.
- Ongeldige inhoud: begrijpelijke melding met de veldnaam (zonder de waarde); de wizard blijft dan gewoon beschikbaar.
- Onderzoek ook waarom bij de eigenaar `installatie-wizard-open` bleef staan en er in
  `%LOCALAPPDATA%\NZBstreamer\data` geen `settings.json` was na het doorlopen van de wizard.

## Eerste stap: instellingen importeren (besluit eigenaar)

Stap 1 (Welkom) biedt twee keuzes: **Nieuw instellen** of **Instellingen importeren**.

- Importeren neemt het bestand van de bestaande "alles exporteren" (versleuteld, met wachtwoord) en ook een `test.json`
  zoals hierboven; gebruik dezelfde controles en dezelfde importcode als de instellingenpagina.
- Toon vooraf wat teruggezet en wat overgeslagen wordt. Na een geslaagde import: naar het overzicht, alleen de
  ontbrekende verplichte stappen worden nog gevraagd.
- Fout wachtwoord of ongeldig bestand: melding, niets gedeeltelijk opgeslagen.
- Ook in de consolewizard. Vanaf een andere machine pas na de installatiecode. Plugins uit de export die niet
  geïnstalleerd zijn: aanbieden om te installeren.

## Pluginstap: aanvinken in plaats van bestanden zoeken (eigenaar, na eigen test)

- Toon een **lijst** van beschikbare plugins met naam, uitleg, versie en grootte, met vinkjes; "Verder" haalt de gekozen
  plugins op, installeert ze, toont voortgang en vraagt daarna de korte instellingen.
- Bron van de lijst: de online catalogus (zie "Plugins ophalen"). Zolang die er niet is of er geen internet is: de
  plugins uit een map `plugins` naast de exe (door `release.ps1`, de MSI en Docker meegeleverd). Toon waar de lijst
  vandaan komt.
- "Zelf een ZIP kiezen" blijft als kleine extra mogelijkheid.
- `release.ps1` maakt bij elke release ook het catalogusbestand (namen, versies, controlegetallen).
