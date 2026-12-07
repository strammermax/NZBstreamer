# Opdracht 051 — Notificaties en wensenlijst (Codex, na 050 en 048)

Gebruikers willen een belletje bij nieuws, en een film of serie kunnen opgeven die er **nog niet is**: komt hij, dan
krijgen ze bericht.

## Werkwijze

Alleen `src/`, `tests/` en `docs/`, **niet** `web/` (belletje en schermen maakt Claude). Geen `git add -A`, `stash`,
`clean` of `reset`; lokaal committen, niet pushen. Native AOT: alles registreren, server echt starten en routes aanroepen.

## 1. Wensenlijst

Per gebruiker (zonder accounts: één gedeelde lijst).

- Zoeken op TMDB: `GET /api/wensen/zoeken?tekst=` — titel, jaar, soort (film/serie), poster, TMDB-nummer.
- `GET/POST/DELETE /api/wensen`. Zonder TMDB-sleutel moet vrije tekst met optioneel jaar ook kunnen.
- Per wens: minimale resolutie en taal/ondertitel optioneel; bij series: elke nieuwe aflevering.
- Na elke ophaalronde nieuwe spots vergelijken (en bij het toevoegen ook de bestaande). Geen valse treffers op
  vervolgdelen of gelijknamige titels met een ander jaar.
- Film: één melding bij de eerste passende release; de wens staat daarna op "gevonden". Serie: één per aflevering.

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
