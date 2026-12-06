# Opdracht 023 — Webclient: streamingbibliotheek (PvA 5.4)

## Doel
Films en afleveringen met één klik in de bibliotheek zetten, zodat Jellyfin/Kodi/Emby ze zien en via deze server streamen.

## Werkwijze
- Na 022. Eerst `(bezig: codex 023)` bij 5.4 in het PvA en lokaal committen. **Alleen `web/`**, lokaal committen, niet pushen.
- Klaar = `pwsh build.ps1 -Snel` groen; melden. Geen nieuwe npm-pakketten. Typen in `typen.ts` (Claude):
  `BibliotheekInstellingen`, `BibliotheekItem`.

## Server-API (bestaat)
- `GET/PUT /api/instellingen/bibliotheek` `{ map, basisUrl }` → 204; 400 `{ fouten: { map?, basisUrl? } }`. Leeg = `null`.
- `GET /api/bibliotheek` → `BibliotheekItem[]` (nieuwste eerst).
- `POST /api/bibliotheek` `{ nzbId }` → `BibliotheekItem`; 409 = map/adres nog niet ingesteld (`{ melding }`), 404, 500 (schrijven mislukt).
  Een spot heeft eerst een NZB nodig: `POST /api/spots/{messageId}/nzb` geeft `id`.
- `DELETE /api/bibliotheek/{nzbId}` → 204 | 404.

## Wat bouwen
1. **Instellingen → Bibliotheek**: map (tekst) en serveradres, met uitleg: "Voeg deze map in Jellyfin toe als bibliotheek
   (Films en Series apart). Het serveradres moet bereikbaar zijn vanaf Jellyfin, dus geen localhost als Jellyfin op een
   ander apparaat draait." Fouten per veld tonen.
2. **Knop "In bibliotheek"** op de spotdetailpagina (en bij een geopende NZB): haalt zo nodig eerst de NZB op, dan POST.
   Daarna "In bibliotheek ✓" met knop **Verwijderen**. Bij 409: link naar Instellingen → Bibliotheek.
3. **Scherm Bibliotheek** (in het menu): lijst met titel, pad en datum, knop Verwijderen per regel, leeg-melding.

## Tests (Vitest)
- 409 toont de link naar de instellingen; 200 toont "In bibliotheek ✓".
- Verwijderen haalt de regel weg; fouten per veld bij de instellingen.

## Niet doen
- Geen wijzigingen buiten `web/`; `typen.ts` alleen lezen.
