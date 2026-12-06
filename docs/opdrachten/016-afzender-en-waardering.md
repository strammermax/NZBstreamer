# Opdracht 016 — Webclient: spots per afzender, waardering en reacties in de lijst (PvA 2.4)

## Doel
Sneller zien wat goed is: waardering en aantal reacties op elke poster, en met één klik alle spots van dezelfde afzender.
Eenvoudige opmaak; mooimaken komt later (3.8).

## Werkwijze
- Na 015. Eerst `(bezig: codex 016)` in het PvA en lokaal committen. **Alleen `web/`**, lokaal committen, niet pushen.
- Klaar = `pwsh build.ps1 -Snel` groen; melden. Geen nieuwe npm-pakketten.
- **`web/src/api/typen.ts` is van Claude.** Mis je een veld, meld het; niet zelf aanpassen. (Bij 015 stonden er
  niet-gecommitte wijzigingen in `typen.ts`: haal die eruit of meld ze, dan zet Claude ze erin.)

## Server-API (bestaat)
```ts
// GET /api/spots?q=&categorie=&sub=&poster=&pagina=&perPagina=  → SpotLijst
// poster = exacte afzendernaam (zoals in SpotRij.poster).
// Elke SpotRij heeft al: reacties: number; waardering: number | null  (gemiddelde 1–10, 1 decimaal; null = geen cijfers)
//   en spotterId: string | null.
```

## Wat bouwen
1. **Poster/lijst**: toon per spot het aantal reacties (💬 3) en de waardering (★ 7,5) als die er is.
   Geen waardering → niets tonen. Getallen met komma (nl-NL).
2. **Afzender-filter**: in het spotdetail is de afzendernaam een link "Alle spots van <poster>".
   Die opent de spotlijst met `poster=<naam>` (in de route, zodat terug/vooruit werkt), met bovenaan een
   label "Afzender: <naam> ✕"; ✕ haalt het filter weg. Combineerbaar met zoektekst en categorie.
3. Lege uitkomst met afzenderfilter: "Geen spots van <naam> gevonden."

## Tests (vitest)
- Reacties en waardering worden getoond; `waardering: null` toont geen ster.
- Klik op de afzenderlink → `api.spots` wordt aangeroepen met `poster`.
- ✕ haalt `poster` weg uit de vraag.
