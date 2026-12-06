# Opdracht 017 — Webclient: één poster per film, versie kiezen en releasevoorkeur (PvA 5.1, 5.5, 5.17)

## Doel
Geen tien keer dezelfde film in de lijst: één poster per film/aflevering, en bij openen de beste versie
volgens de voorkeuren, met de andere versies ernaast om zelf te kiezen. Eenvoudige opmaak (mooimaken = 3.8).

## Werkwijze
- Na 016. Eerst `(bezig: codex 017)` in het PvA en lokaal committen. **Alleen `web/`**, lokaal committen, niet pushen.
- Klaar = `pwsh build.ps1 -Snel` groen; melden. Geen nieuwe npm-pakketten.
- `web/src/api/typen.ts` is van Claude: `Spot` (met `groep`, `versies`), `SpotVraag` (met `gegroepeerd`, `groep`) en
  `ReleaseVoorkeur` staan er al. Mis je iets: melden.

## Server-API (bestaat)
```ts
// GET /api/spots?…&gegroepeerd=true → SpotLijst: per groep alleen de nieuwste versie; spot.versies = aantal versies
// GET /api/spots?groep=<groep>       → alle versies van die film/aflevering (nieuwste eerst)
// GET /api/spots/beste?groep=<groep> → Spot (beste versie volgens de voorkeur) | 404 { melding } (niets past)
// GET/PUT /api/instellingen/release  → ReleaseVoorkeur | PUT: 204 of 400 { fouten: { veld: tekst } }
interface ReleaseVoorkeur { maxResolutie: 480|576|720|1080|2160; codec: 'H.264'|'H.265'|'AV1'|null; maxGrootteGb: number|null }
// groep altijd met encodeURIComponent (bevat "|"). groep = null bij muziek/spellen/apps: dan gewoon de spot zelf.
```

## Wat bouwen
1. **Spotlijst**: schakelaar "Versies samenvoegen" (standaard aan, onthouden in localStorage) → `gegroepeerd=true`.
   Poster met `versies > 1` toont een label "4 versies".
2. **Openen van een poster met `groep` en `versies > 1`**: vraag `/api/spots/beste?groep=` en open het detail van die spot.
   Bij 404: open de aangeklikte spot en toon de melding.
3. **Spotdetail**: als de spot een `groep` heeft met meer versies: lijst "Andere versies" (`/api/spots?groep=`) met
   titel, grootte, datum, waardering; de huidige gemarkeerd; klikken opent die versie.
4. **Instellingen**: tabblad **Releasekeuze**: max. resolutie (keuzelijst), codec (Geen voorkeur/H.264/H.265/AV1),
   max. grootte in GB (leeg = geen grens). Opslaan zoals bij Achtergrond; 400 → per veld de tekst uit `fouten`.

## Tests (vitest)
- Schakelaar aan → `api.spots` met `gegroepeerd: true`; label "4 versies".
- Poster met versies → `beste` wordt gevraagd en dat detail opent; 404 → aangeklikte spot + melding.
- Detail toont de andere versies; klik opent een andere spot.
- Releasekeuze: "Geen voorkeur" stuurt `codec: null`; 400 toont de veldmelding.
