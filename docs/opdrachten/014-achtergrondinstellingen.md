# Opdracht 014 — Webclient: achtergrondinstellingen (PvA 2.8, scherm)

## Doel
Instellen hoeveel spotgeschiedenis de server ophaalt, wat er vooraf geladen wordt en hoe vaak er gesynchroniseerd wordt.
Voorbeeld: het scherm "Achtergrond Pre-cache & Geschiedenis" van Start. Eenvoudige opmaak: het mooimaken komt later (3.8).

## Werkwijze
- Eerst `(bezig: codex 014)` in het PvA en lokaal committen. **Alleen `web/`**, lokaal committen, niet pushen.
- Klaar = `pwsh build.ps1 -Snel` groen; melden. Geen nieuwe npm-pakketten.
- Het type `AchtergrondInstellingen` staat al in `web/src/api/typen.ts` (Claude). Niet aanpassen; mis je iets, meld het.

## Server-API (bestaat)
```ts
// GET /api/instellingen/achtergrond → AchtergrondInstellingen
// PUT /api/instellingen/achtergrond (body: AchtergrondInstellingen) → AchtergrondInstellingen | 400 { melding }
interface AchtergrondInstellingen {
  periodeDagen: number | null   // 1–36500; null = alles wat de server heeft
  afbeeldingen: boolean         // afbeeldingen vooraf laden
  beschrijvingen: boolean       // beschrijvingen vooraf laden
  reacties: boolean             // reactieteksten vooraf laden
  syncMinuten: number           // 0–1440; 0 = niet automatisch
}
```

## Wat bouwen
1. In het instellingenscherm een kopje **Achtergrond** (naast Verbindingen).
2. **Periode**: keuzelijst 1 week, 1 maand, 3 maanden, 6 maanden, 1 jaar, 2 jaar, 5 jaar, Alles (`null`).
   Komt de opgeslagen waarde niet in de lijst voor, toon die dan als "N dagen".
   Uitleg eronder: "Geldt voor de eerste synchronisatie; een langere periode haalt geen oudere spots alsnog op."
3. Drie vinkjes: Afbeeldingen, Beschrijvingen, Reacties (met korte uitleg: kost schijfruimte en verbindingen).
4. **Synchroniseren elke** N minuten (getal, 0–1440; 0 = "alleen handmatig").
5. Knop **Opslaan**: PUT; bij 400 de `melding` tonen; bij succes "Opgeslagen".
   Knop uit zolang er niets gewijzigd is of tijdens opslaan.
6. Laden en fouten netjes tonen (zelfde stijl als de verbindingeninstellingen).

## Tests (vitest)
- Laadt de instellingen en toont periode, vinkjes en minuten.
- "Alles" stuurt `periodeDagen: null`; een vinkje en de minuten komen in de PUT-body.
- 400 toont de melding van de server.
