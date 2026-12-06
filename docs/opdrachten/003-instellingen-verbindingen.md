# Opdracht 003 — Webclient: Instellingen-scherm, tabblad Verbindingen (PvA 1.9)

## Doel
Een Instellingen-scherm in de webclient met als eerste tabblad **Verbindingen** (newsserver). Dit is het eerste
scherm dat de **echte server-API** gebruikt (geen nepdata). Eisen: `docs/instellingen.md` §1.

## Werkwijze
- **Geen branch of PR**: direct committen en pushen naar `main`. Vóór elke push `pwsh build.ps1 -Snel` groen; daarna CI controleren.
- Alleen in `web/`. De server-endpoints bouwt Claude tegelijk (zelfde contract hieronder); tot die er zijn kun je
  in de tests `fetch` mocken.
- Geen nieuwe npm-pakketten. Stijl: sober, zoals de bestaande schermen (CSS modules, donker).
- Geen code of teksten van Start (Loek) overnemen.

## Scherm
- Route `/instellingen` (tandwiel ⚙ rechtsboven in de bovenbalk). Tabbladen: **Verbindingen** (nu), de andere
  (Synchroniseren, Filters, Weergave, Downloaden, Server, Plugins) als uitgeschakelde tabs met "komt later".
- Velden: Host, Poort (standaard 563), SSL (vinkje), Gebruikersnaam, Wachtwoord, Maximum verbindingen,
  Verbindingen voor synchroniseren (1–4), Retentie in jaren (leeg = onbekend).
- Toon afgeleid: "Streamen/downloaden: N verbindingen" = max − sync.
- **Wachtwoord**: de server stuurt het nooit terug. Toon "•••••• (ingesteld)" + knop "Wijzigen" als
  `wachtwoordIngesteld`; anders een leeg veld. Niet aangeraakt → `wachtwoord: null` sturen (blijft zoals het is).
  Knop "Wissen" → `""`.
- Knop **Test verbinding**: stuurt het formulier (ook niet-opgeslagen waarden) naar het test-endpoint; toon
  ✓ ok + tijd, of ✗ melding + code (bijv. 481 = inloggen mislukt, 502 = toegang geweigerd). Knop uit tijdens testen.
- Knop **Opslaan**: PUT; fouten per veld onder het veld (`fouten` uit het 400-antwoord). Na opslaan: melding
  "Opgeslagen", formulier opnieuw laden.
- Waarschuwing bij SSL uit: "Alleen voor tests op deze computer".

## API-contract (camelCase JSON)
```ts
// GET /api/instellingen/verbindingen  → 200
interface Verbindingen {
  host: string; poort: number; ssl: boolean; gebruiker: string | null
  wachtwoordIngesteld: boolean
  maxVerbindingen: number; syncVerbindingen: number; streamVerbindingen: number   // stream = max - sync
  retentieJaren: number | null
}
// PUT /api/instellingen/verbindingen  → 204, of 400 { fouten: Record<string, string> }  (sleutel = veldnaam)
interface VerbindingenWijziging {
  host: string; poort: number; ssl: boolean; gebruiker: string | null
  wachtwoord: string | null          // null = ongewijzigd, "" = wissen
  maxVerbindingen: number; syncVerbindingen: number; retentieJaren: number | null
}
// POST /api/instellingen/verbindingen/test  (body = VerbindingenWijziging; wachtwoord null = opgeslagen gebruiken)
//   → 200 { ok: boolean; code: number | null; melding: string; ms: number }   (ook bij mislukte test 200)
//   → 400 { fouten } bij ongeldige invoer
```

## Tests (Vitest + Testing Library)
- Laden toont de waarden; wachtwoord wordt niet getoond, wel "(ingesteld)".
- Opslaan zonder wachtwoord aan te raken stuurt `wachtwoord: null`.
- 400-antwoord toont de fout onder het juiste veld.
- Test-knop toont ok/fout met code.
- Streamverbindingen = max − sync wordt live bijgewerkt.
