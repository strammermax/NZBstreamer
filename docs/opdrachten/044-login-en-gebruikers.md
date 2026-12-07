# Opdracht 044 — Aanmelden, gebruikersbeheer en eigen instellingen: serverkant (Codex)

Nu kan iedereen die de server bereikt alles. Deze opdracht voegt accounts toe. **Alleen de server**; de schermen
(aanmelden, gebruikersbeheer, gebruikersmenu rechtsboven) maakt Claude daarna.

## Werkwijze

- Alleen `src/`, `tests/` en `docs/`. **Niet aankomen: `web/` en `web-old/`.** Daar staat niet-gecommit werk.
- Geen `git add -A`, `git stash`, `git clean`, `git checkout .` of `git reset`. Voeg alleen je eigen bestanden toe.
- Testen met `dotnet test -c Release`. `build.ps1` bouwt ook de webclient en faalt daar op dit moment.
- Lokaal committen, niet pushen of pullen; Claude pusht na controle.
- Native AOT: elke DTO in `ServerJson`, geen reflectie, geen ASP.NET Identity.

## Rollen

| | Beheerder | Gebruiker |
|---|---|---|
| Spots bekijken, afspelen, NZB, SABnzbd, bibliotheek | ja | ja |
| Eigen wachtwoord en eigen instellingen | ja | ja |
| Newsservers, sleutels, plugins, achtergrondtaken, export/import, overige serverinstellingen | ja | nee (403) |
| Gebruikers toevoegen, wijzigen, verwijderen | ja | nee (403) |
| Spotters blokkeren (geldt voor iedereen) | ja | nee (403) |

Per gebruiker: bewaarde spots (en de watchlist als die op de server staat), weergavevoorkeuren en
releasevoorkeur. Al het andere blijft gedeeld.

## Aan en uit

- **Zolang er geen account bestaat, werkt alles zoals nu.** Zo breekt een bestaande installatie niet.
- Het eerste account is altijd beheerder. Aanmaken mag vanaf localhost; vanaf een ander adres alleen met een
  eenmalige instelcode die de server in een bestand in de datamap zet (niet in het logboek). Daarna vervalt de code.
- Bij het eerste account gaan de bestaande bewaarde spots en voorkeuren naar die beheerder.
- De laatste beheerder kan niet verwijderd of gedegradeerd worden.
- Noodgeval (wachtwoord kwijt): een opstartoptie op de server waarmee een beheerder een nieuw wachtwoord krijgt.

## Beveiliging

- Wachtwoorden: `Rfc2898DeriveBytes.Pbkdf2` (SHA-256, minstens 600.000 rondes, eigen salt), vergelijken met
  `CryptographicOperations.FixedTimeEquals`. Minstens 10 tekens.
- Sessie: willekeurig token van 32 bytes in een cookie (`HttpOnly`, `SameSite=Strict`, `Secure` bij https);
  op de server alleen de hash. Verloopt na 30 dagen niet gebruiken. Uitloggen en wachtwoord wijzigen trekken
  sessies in.
- Alles onder `/api` vraagt een sessie, behalve aanmelden, de status en het eerste account. Standaard dicht:
  een nieuw endpoint is vanzelf beschermd.
- Wijzigende verzoeken met een vreemde `Origin` weigeren.
- Na 5 mislukte pogingen per naam en adres een oplopende wachttijd (429). Zelfde melding bij onbekende naam en fout
  wachtwoord.
- Nooit wachtwoorden, hashes of tokens loggen of teruggeven.
- Geheimen zitten niet in de export tenzij die al versleuteld is; accounts gaan alleen in de versleutelde export mee.

## Spelers zonder cookie

Jellyfin, `.strm`-bestanden, externe spelers en plugins kunnen niet aanmelden. Zoek eerst uit welke adressen zij
gebruiken en zet die lijst in `docs/api-spots.md` (of een nieuw `docs/aanmelden.md`). Geef alleen die adressen toegang
met een eigen sleutel per bestand of per gebruiker, die in te trekken is. Bestaande `.strm`-bestanden moeten na het
aanzetten van aanmelden opnieuw gemaakt kunnen worden. Kan iets hier niet veilig, meld dat in plaats van het open te laten.

## API (voorstel; wijk je af, leg het vast in `docs/aanmelden.md`)

- `GET /api/aanmelden/status` → `{ accountsAan, aangemeld, naam, rol }`
- `POST /api/aanmelden` `{ naam, wachtwoord }` · `DELETE /api/aanmelden`
- `POST /api/gebruikers/eerste` `{ naam, wachtwoord, instelcode? }`
- `GET|POST /api/gebruikers` · `PUT|DELETE /api/gebruikers/{id}` (beheerder)
- `PUT /api/ik/wachtwoord` `{ oud, nieuw }` · `GET|PUT /api/ik/instellingen`

## Klaar als

- Tests dekken: zonder accounts alles open; eerste account (localhost en code); aanmelden goed, fout en te vaak;
  401 zonder sessie op een steekproef van elke endpointgroep **en een test die alle `/api`-routes afloopt**;
  403 voor een gewone gebruiker op beheeradressen; bewaarde spots gescheiden per gebruiker; laatste beheerder
  blijft; spelersleutel werkt en intrekken werkt; `Origin`-controle.
- `dotnet test -c Release` groen, geen nieuwe AOT-waarschuwingen.
- Kort verslag: wat gedaan is, welke keuzes je maakte en wat de webclient moet weten.

## Schermen (Claude, na deze opdracht — niet voor Codex)

De opmaak bestaat al in de template; die gebruiken we: `web/src/views/auth/login`, `views/auth/register`
(alleen voor het eerste account), `views/auth/lockscreen` en `views/user-profile` (eigen account en instellingen).
`views/landing` staat ook klaar; of die gebruikt wordt, is nog niet besloten.
