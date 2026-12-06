# Opdracht 006 — Webclient: wachtwoord vragen in de speler (PvA 5.7, clientdeel)

## Doel
Een release met een RAR-wachtwoord speelt af in de webclient. Weet de server het wachtwoord niet (niet in de
NZB, niet in de tekst), dan vraagt de speler het aan de gebruiker en probeert opnieuw.

## Werkwijze (zie "Werkafspraak" in `docs/pva.md`)
- Eerst `(bezig: codex 006)` in het PvA achter 5.7 zetten en lokaal committen.
- **Alleen in `web/`.** Lokaal committen op `main`, **niet pushen**. Klaar = `pwsh build.ps1 -Snel` groen; melden.
- Geen nieuwe npm-pakketten. Sober, zoals de bestaande schermen. Geen code van Start (Loek).

## Server-API (bestaat al)
```ts
interface NzbInfo { id: string; bestanden: {...}[]; video: string | null; wachtwoord: boolean }  // wachtwoord = NZB bevat er een
// GET /api/stream/{id}?wachtwoord=xxx     (of header X-Wachtwoord: xxx)
// 409 { melding: string, wachtwoordNodig: true }  → wachtwoord nodig, of het gegeven wachtwoord klopt niet
//     (melding bevat dan "klopt niet")
```
Let op: `<video src>` kan geen header sturen, dus de speler gebruikt `?wachtwoord=` in de stream-URL.

## Wat bouwen
1. `typen.ts`: `wachtwoord: boolean` in `NzbInfo`; `wachtwoordNodig?: boolean` in de foutmelding.
2. **NZB-scherm**: toon "🔑 Wachtwoord zit in de NZB" als `wachtwoord` true is.
3. **Speler**: bij een fout met `wachtwoordNodig: true` een klein formulier "Dit archief heeft een wachtwoord"
   (invoerveld type=password + knop Afspelen). Na invoer: video-`src` en VLC-URL worden
   `/api/stream/<id>?wachtwoord=<encodeURIComponent>`. Bij "klopt niet": melding tonen, veld leeg, opnieuw proberen.
4. Wachtwoord alleen in component-state; niet in `localStorage`, niet in de hash-route.
5. Tests (vitest): formulier verschijnt bij 409 met `wachtwoordNodig`, URL krijgt het wachtwoord, fout-melding bij "klopt niet".
