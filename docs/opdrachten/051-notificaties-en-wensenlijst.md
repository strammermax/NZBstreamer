# Opdracht 051 — Notificaties en wensenlijst (Codex, na 050 en 048)

Gebruikers willen een belletje bij nieuws, en een film of serie kunnen opgeven die er **nog niet is**: komt hij, dan
krijgen ze bericht.

## Werkwijze

Alleen `src/`, `tests/` en `docs/`, **niet** `web/` (belletje en schermen maakt Claude). Geen `git add -A`, `stash`,
`clean` of `reset`; lokaal committen, niet pushen. Native AOT: alles registreren, server echt starten en routes aanroepen.

## Verdeling: kern en plugin

- **Kern**: meldingen en externe kanalen (deel 2 en 3). Bouw die eerst.
- **Plugin `wensenlijst`** (`src/Plugins/Wensenlijst`, naam "Wensenlijst"): alles van deel 1, met eigen database en
  instellingen. Zonder de plugin is er geen wensenlijst en werkt de rest gewoon. De routes hieronder staan onder
  `/api/plugin/wensenlijst/…` (lees `/api/wensen…` als `…/wensen…`). Ook `plugins.ps1` en de release.

Het platform mist hiervoor nog dingen; voeg ze algemeen toe (ook bruikbaar voor andere plugins) en beschrijf ze in
`docs/plugins.md`:

- pluginroutes die **gewone gebruikers** mogen aanroepen (in het manifest aangegeven; standaard blijft alleen
  beheerder), waarbij de kern de gebruiker doorgeeft en door de client meegestuurde identiteit weggooit;
- kern-API: melding plaatsen voor een gebruiker, zoeken in spots, releasevoorkeur, TMDB opvragen (de plugin krijgt de
  sleutel niet), eigen download starten, en een actie van een andere plugin uitvoeren namens die gebruiker, met
  dezelfde rolcontrole;
- bij verwijderen van een gebruiker hoort de plugin dat, zodat diens wensen verdwijnen.

## 1. Wensenlijst (plugin)

Per gebruiker (zonder accounts: één gedeelde lijst).

- Zoeken op TMDB: `GET /api/wensen/zoeken?tekst=` — titel, jaar, soort (film/serie), poster, TMDB-nummer.
- `GET/POST/DELETE /api/wensen`. Zonder TMDB-sleutel moet vrije tekst met optioneel jaar ook kunnen.
- Per wens: minimale resolutie en taal/ondertitel optioneel; bij series: elke nieuwe aflevering.
- Na elke ophaalronde nieuwe spots vergelijken (en bij het toevoegen ook de bestaande). Geen valse treffers op
  vervolgdelen of gelijknamige titels met een ander jaar.
- Film: één melding bij de eerste passende release; de wens staat daarna op "gevonden". Serie: één per aflevering.

### Vanuit het zoekveld

De webclient toont onder de spotresultaten (en vooral bij "Geen spots gevonden") de treffers van TMDB voor dezelfde
zoektekst; een klik geeft de details met de knop "Op wensenlijst". Daarvoor moet `wensen/zoeken`:

- ook per soort kunnen zoeken (film of serie, passend bij de gekozen categorie);
- per treffer omschrijving en releasedatum geven, en of hij al op de wensenlijst staat;
- aangeven welke treffers al als spot bestaan, zodat de client daarnaar kan linken.

### Sonarr light

Het doel is een eenvoudige Sonarr/Radarr: opgeven wat je wilt, de rest gaat vanzelf. Geen profielenbos, geen indexers
(de spots zijn de bron).

- **Actie bij een treffer**, per wens: alleen melden (standaard), downloaden, of een pluginactie (SABnzbd,
  streamerplugins). De actie draait met de rechten van de eigenaar; mislukt hij, dan een melding.
- **Beste versie** volgens de bestaande releasevoorkeur; ingepakte of onvolledige releases overslaan. Optioneel een
  korte wachttijd om een betere versie af te wachten.
- **Upgraden** (optioneel): later een betere versie dan de gekozen, tot de gewenste kwaliteit is bereikt.
- **Series**: seizoenen en afleveringen met uitzenddatum van TMDB, per aflevering status `verwacht`, `gezocht`,
  `gevonden` of `overgeslagen`. Kiezen: alles, alleen nieuwe, of vanaf seizoen X. Seizoenspakketten herkennen.
- `GET /api/wensen/{id}` (afleveringen met status) en `GET /api/wensen/agenda?dagen=` (wat wordt wanneer verwacht).
- Handmatig: nu zoeken, aflevering overslaan, andere versie kiezen.

Extra tests: actie wordt één keer uitgevoerd (ook na herstart), upgrade stopt bij de gewenste kwaliteit,
seizoenspakket, en ontbrekende afleveringen.

## 2. Meldingen

Opslag per gebruiker: soort, titel, tekst, link, tijd, gelezen. Na 90 dagen opruimen.

| Soort | Wanneer | Voor wie |
|---|---|---|
| `download` | eigen download klaar of mislukt | wie hem startte |
| `watchlist` | nieuwe spot die past bij een titel op de watchlist (andere/betere versie) | eigenaar |
| `wens` | wens gevonden | eigenaar |
| `server` | spots ophalen mislukt, newsserver weigert, plugin crasht of blijft herstarten | beheerders |
| `update` | nieuwe versie van server of plugin | beheerders |

Dezelfde oorzaak niet herhalen zolang hij voortduurt. Voor `update`: eerst in het verslag voorstellen waar de nieuwste
versie vandaan komt (de repo is privé); niets inbouwen dat een token nodig heeft zonder akkoord.

Routes: lijst (met aantal ongelezen), gelezen markeren (één of alles), verwijderen, testmelding, en een stroom
(`text/event-stream`) zodat de webclient direct een belletje en browsermelding kan tonen.

### Voor de pagina Meldingen

De webclient krijgt een volledige pagina met alle meldingen en de voorkeuren. De routes moeten daarom kunnen:
bladeren; filteren op soort, gelezen/ongelezen en periode; zoeken in titel en tekst; meerdere tegelijk gelezen of
ongelezen maken en verwijderen; alle gelezen meldingen wissen; per soort het aantal ongelezen geven. Per melding
ook de ernst (info, gelukt, waarschuwing, fout) en eventueel een poster. Voorkeuren per soort en per kanaal
(belletje, browsermelding, Telegram, e-mail, webhook) lezen en opslaan.

## 3. Extern

Per gebruiker per soort aan of uit, per kanaal:

- **Telegram** — bot-token door de beheerder, chat-id per gebruiker.
- **E-mail** — SMTP-server door de beheerder, adres per gebruiker.
- **Webhook** (ook ntfy, Discord) — alleen door de beheerder in te stellen, voor beheerdersmeldingen en zijn eigen.

Tokens en wachtwoorden zijn geheim: nooit terug naar de client, nooit in log of foutmelding. Verzenden blokkeert niets;
mislukken wordt gelogd (zonder geheimen) en beperkt opnieuw geprobeerd. Testknop per kanaal.

## Klaar wanneer

Tests voor: treffer en bewust géén treffer, geen dubbele meldingen, gebruikers zien alleen hun eigen meldingen,
gewone gebruiker krijgt geen beheerdersmeldingen, en nagebootste Telegram-, SMTP- en webhookontvangers.
