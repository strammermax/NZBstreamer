# Opdracht 015 — Webclient: spotters blokkeren en verborgen spots (PvA 2.6, scherm)

## Doel
Een spotter met rommel (spam, nep, malware) met één klik wegwerken, en blokkades weer kunnen opheffen.
Eenvoudige opmaak; mooimaken komt later (3.8).

## Werkwijze
- Eerst `(bezig: codex 015)` in het PvA en lokaal committen. **Alleen `web/`**, lokaal committen, niet pushen.
- Klaar = `pwsh build.ps1 -Snel` groen; melden. Geen nieuwe npm-pakketten.
- Het type `Blokkade` staat al in `web/src/api/typen.ts` (Claude). Niet aanpassen; mis je iets, meld het.

## Server-API (bestaat)
```ts
// GET    /api/spots/geblokkeerd              → Blokkade[]  (nieuwste eerst)
// POST   /api/spots/geblokkeerd              body { spotterId, poster?, reden? } → 204 | 400 { melding }
// DELETE /api/spots/geblokkeerd/{spotterId}  → 204 | 404     (spotterId met encodeURIComponent)
interface Blokkade { spotterId: string; poster: string | null; reden: string | null; sinds: string }
// POST /api/spots/{messageId}/nzb kan nu ook 422 { melding } geven: de NZB bevat een programma (.exe e.d.).
//   De server heeft de spot dan verborgen; hij komt niet meer in /api/spots.
```
Blokkeren geldt voor spots én reacties van die spotter; ze verdwijnen uit `/api/spots` en `/api/spots/{id}/reacties`.

## Wat bouwen
1. **Spotdetail**: knop **Blokkeer spotter** (alleen als `spotterId` er is). Eerst bevestigen
   ("Alle spots en reacties van <poster> (<spotterId>) verbergen?") met een optioneel veld *reden*.
   Na blokkeren: terug naar de spotlijst en de spotlijst-query verversen (invalidate).
2. **Reacties** in het spotdetail: per reactie met `spotterId` een kleine knop *Blokkeer* (zelfde bevestiging);
   daarna reacties verversen.
3. **422 bij NZB openen/afspelen**: de `melding` duidelijk tonen (waarschuwing, geen "fout") en daarna terug naar
   de spotlijst met verversen.
4. **Instellingen**: derde tabblad **Geblokkeerd**: tabel met afzender, spotter-id, reden, sinds (datum) en
   per rij **Opheffen** (DELETE, daarna lijst verversen). Lege lijst: "Je hebt niemand geblokkeerd."

## Tests (vitest)
- Blokkeren vanuit het detail stuurt de juiste POST-body en gaat terug naar de lijst.
- Geen `spotterId` → geen blokkeerknop.
- Tabblad Geblokkeerd toont de lijst; Opheffen stuurt DELETE met ge-encode spotter-id.
- 422 bij afspelen toont de melding van de server.
