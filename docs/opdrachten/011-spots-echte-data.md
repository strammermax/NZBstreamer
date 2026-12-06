# Opdracht 011 — Webclient: spotlijst op echte data (PvA 2.4, eerste deel)

## Doel
De posters/lijst tonen echte spots van de server in plaats van nepdata, met zoeken, categorie en paginering.

## Werkwijze (zie "Werkafspraak" in `docs/pva.md`)
- Eerst `(bezig: codex 011)` achter 2.4 in het PvA en lokaal committen. **Alleen `web/`**, lokaal committen, niet pushen.
- Klaar = `pwsh build.ps1 -Snel` groen; melden. Geen nieuwe npm-pakketten.
- Nepdata (`nep.ts`) blijft voor wat de server nog niet heeft (detail, reacties, posters/IMDb).

## Server-API (bestaat)
```ts
// GET /api/spots?q=&categorie=&sub=a9,d15&poster=&pagina=1&perPagina=50   → SpotLijst (nieuwste eerst)
interface SpotLijst { totaal: number; spots: Spot[] }
interface Spot {
  messageId: string; titel: string; tag: string; poster: string
  categorie: number            // 0 beeld, 1 geluid, 2 spellen, 3 applicaties
  subCats: string[]            // bijv. ["a9","b4","d15","z0"] — letter = soort, getal = waarde (Spotnet-codes)
  grootte: number; datum: string; spotterId: string | null
}
// q: woorden, prefix (spid → spider); filters worden gecombineerd (EN).
// GET  /api/spots/sync → { bezig, laatste, hoogste, spots, nieuwLaatsteRonde, laatsteRonde, fout }
// POST /api/spots/sync → 202 (start een ronde; de server doet dit ook elke 5 min zelf); 503 geen newsserver
```

## Wat bouwen
1. `api.spots(vraag)` in client.ts + typen. Het posterscherm gebruikt dit (TanStack Query, `keepPreviousData`).
2. Zoekveld (debounce 300 ms) → `q`; zijbalk-categorie → `categorie`/`sub` (map de bestaande `categorieen.ts` op
   Spotnet-codes: Film = categorie 0 met `z0`, Serie = 0 met `z1`, Boek = 0 met `z2`, Erotiek = 0 met `z3`;
   Muziek = 1, Spellen = 2, Applicaties = 3).
3. Kaart per spot: titel, tag, afzender, grootte (MB/GB), datum ("3 uur geleden"). Nog **geen** poster-afbeelding
   (komt bij 2.5): toon een sobere plaatshouder met de eerste letter.
4. Paginering: "Meer laden" (volgende pagina erbij) en totaal "1.234 spots".
5. Statusregel bovenaan uit `/api/spots/sync`: "Spots bijgewerkt 2 min geleden" / "Bezig met ophalen…" / fout;
   knop **↻ Nu ophalen** (POST). Lege database: uitleg "Nog geen spots — eerste keer ophalen duurt enkele minuten".
6. Klik op een spot → bestaand detailscherm mag nog nepdata tonen (detail-API volgt), maar geef `messageId` mee.
7. Tests (vitest): lijst toont spots, zoeken stuurt `q`, categorie stuurt `categorie`+`sub`, meer laden, lege toestand.
