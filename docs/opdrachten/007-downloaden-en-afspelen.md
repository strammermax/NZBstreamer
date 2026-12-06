# Opdracht 007 — Webclient: eerst downloaden, dan afspelen (PvA 1.12, clientdeel)

## Doel
Releases die niet te streamen zijn (gecomprimeerde RAR, 7z, ZIP) toch kunnen kijken: de server downloadt en pakt
uit, de client toont de voortgang en speelt daarna af.

## Werkwijze (zie "Werkafspraak" in `docs/pva.md`)
- Na opdracht 006. Eerst `(bezig: codex 007)` achter 1.12 in het PvA zetten en lokaal committen.
- **Alleen in `web/`.** Lokaal committen op `main`, **niet pushen**. Klaar = `pwsh build.ps1 -Snel` groen; melden.
- Geen nieuwe npm-pakketten. Sober, zoals de bestaande schermen. Geen code van Start (Loek).

## Server-API (bestaat al, zie `src/NZBstreamer.Server/Program.cs`)
```ts
interface DownloadStatus {
  fase: 'wachten' | 'downloaden' | 'herstellen' | 'uitpakken' | 'klaar' | 'fout'
  procent: number; melding: string | null; wachtwoordNodig: boolean; video: string | null; grootte: number
}
// POST   /api/download/{id}[?wachtwoord=]  → 202 DownloadStatus (start, of geeft lopende/klare terug; na "fout" opnieuw)
//                                           503 { melding } geen newsserver, 404 onbekend
// GET    /api/download/{id}                → 200 DownloadStatus | 404 (nooit gestart)
// GET    /api/download/{id}/stream         → video met HTTP Range | 404 (niet klaar)
// DELETE /api/download/{id}                → 204 (stopt en wist alles)
```

## Wat bouwen
1. **Speler**: geeft `/api/stream/{id}` een 409 **zonder** `wachtwoordNodig` (bijv. "gecomprimeerd"), toon dan de
   knop **⬇ Eerst downloaden, dan afspelen**.
2. Klik → `POST /api/download/{id}` en daarna elke ~1,5 s `GET` (TanStack Query `refetchInterval`) tot `klaar`/`fout`.
   Toon fase in gewone taal (Downloaden… / Herstellen… / Uitpakken…) met `<progress>` en procent.
3. `klaar` → `<video src="/api/download/{id}/stream">`, VLC-knop kopieert die URL.
4. `fout` met `wachtwoordNodig` → hetzelfde wachtwoordformulier als in 006, opnieuw `POST ...?wachtwoord=`.
   Andere `fout` → melding + knop "Opnieuw proberen".
5. Knop **🗑 Download verwijderen** (`DELETE`) bij klaar of fout; daarna terug naar het NZB-scherm.
6. NZB-scherm: is er al een download (`GET` geeft 200), toon de status / "▶ Afspelen (gedownload)".
7. Tests (vitest): knop verschijnt bij 409, voortgang wordt getoond, bij `klaar` wordt de video-URL gezet, verwijderen roept DELETE.
