# Opdracht 039 — watchlist (bewaarde spots)

De server is klaar:
- `GET /api/spots/bewaard` → `string[]` met message-ids (laatst bewaarde eerst)
- `PUT /api/spots/{messageId}/bewaard` en `DELETE …/bewaard` → 204 (id met `encodeURIComponent`)
- `GET /api/spots?bewaard=true` → gewone `SpotLijst`; alle andere filters en sorteren werken mee

Maak in `web/`:
1. Sterknop (☆/★) op elke spotkaart en op het spotdetail, met `aria-pressed` en een duidelijk label. Een klik op de
   ster opent de spot niet.
2. Knop "★ Bewaard" bij de filters op de spotlijst, die `bewaard=true` zet; combineerbaar met categorie en zoeken.
3. Lege lijst: "Nog niets bewaard. Klik op ☆ bij een spot."
4. Mislukt opslaan: toon de fout en zet de ster terug.

Klaar als: Vitest-tests voor aan/uit, filter en fout, en `pwsh build.ps1 -Snel` groen. Lokaal committen, niet pushen.

**Resultaat (Codex):** Watchlist staat centraal op de server; ster op kaart, lijstregel en detail heeft een
duidelijk label en optimistische terugdraaiing met foutmelding. Het filter `bewaard=true` combineert met zoeken,
categorie en routeherstel; de lege toestand geeft uitleg. Posters/Detail-tests: 42 geslaagd.
