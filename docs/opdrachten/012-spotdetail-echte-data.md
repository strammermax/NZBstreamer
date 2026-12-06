# Opdracht 012 — Webclient: spotdetail op echte data + afspelen (PvA 2.4, tweede deel)

## Doel
Klik op een spot → echte gegevens, afbeelding, en met één klik afspelen (of eerst downloaden) via de bestaande speler.

## Werkwijze
- Na 011. Eerst `(bezig: codex 012)` in het PvA en lokaal committen. **Alleen `web/`**, lokaal committen, niet pushen.
- Klaar = `pwsh build.ps1 -Snel` groen; melden. Geen nieuwe npm-pakketten.

## Server-API (bestaat; `{messageId}` altijd met `encodeURIComponent`)
```ts
// GET  /api/spots/{messageId}            → SpotVolledig | 404 | 503 { melding } | 502 { melding }  (haalt live op: ~0,2–1 s)
interface SpotVolledig {
  messageId: string; titel: string; beschrijving: string /* platte tekst met \n */; tag: string; poster: string
  website: string | null; categorie: number; subCats: string[]; grootte: number; bestandsnaam: string | null
  nzb: string[]; afbeelding: string[]; afbeeldingUrl: string | null; afbeeldingBreedte: number | null; afbeeldingHoogte: number | null
  geverifieerd: boolean; spotterId: string | null; datum: string
}
// GET  /api/spots/{messageId}/afbeelding → image/jpeg|png|gif|webp | 404
// POST /api/spots/{messageId}/nzb        → NzbInfo (zelfde als POST /api/nzb) | 404 { melding } | 502 { melding }
```

## Wat bouwen
1. Detailscherm (`#/detail/<messageId>`): titel, afzender (+ spotter-id klein), datum, grootte, tag, subcategorieën als labels,
   beschrijving als **tekst** (`white-space: pre-wrap`, NOOIT `dangerouslySetInnerHTML`), website als link met
   `rel="noopener noreferrer"`.
2. Afbeelding: `<img src="/api/spots/<id>/afbeelding" loading="lazy">` met breedte/hoogte uit de API (geen verspringen);
   bij fout of `afbeelding.length === 0` en geen `afbeeldingUrl` een plaatshouder. `afbeeldingUrl` (oude spots, externe link):
   **niet** automatisch laden (privacy); knop "Externe afbeelding tonen".
3. Knop **▶ Afspelen**: POST `/nzb` → met `id` naar `#/afspelen/<id>` (de speler regelt stream/omzetten/downloaden al).
   Knop **📄 NZB-bestanden**: naar `#/nzb/<id>`.
4. Postersvoorbeeld (011) mag nu de echte afbeelding tonen: `/api/spots/<id>/afbeelding?breedte=200` (verkleind, server-cache,
   browser-cache 1 week), `loading="lazy"`. Het detailscherm gebruikt `?breedte=400`; klik = origineel zonder `breedte`.
5. Tests (vitest): gegevens tonen, beschrijving als tekst (een `<script>` in de tekst wordt niet uitgevoerd), afspelen navigeert,
   502 toont melding.
