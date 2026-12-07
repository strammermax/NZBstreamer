# Opdracht 045 — Ruwe NFO op de detailpagina (Codex, na 044)

Het tabblad "Ruwe NFO" op de detailpagina staat nu uit. Bedoeld is de onbewerkte tekst van het spotartikel zelf
(kopregels en inhoud, dus ook de XML), niet een los .nfo-bestand uit de NZB.

**Server**
- `GET /api/spots/{messageId}/nfo` → `text/plain; charset=utf-8`. Het artikel komt van de newsserver (zoals bij het
  openen van een spot; hergebruik de bestaande ophaal- en cachewijze). Onbekende tekens veilig omzetten, grootte
  begrenzen op 512 kB.
- Geen newsserver: 503; artikel niet meer aanwezig: 404; newsserverfout: 502 (met `Melding`).
- Zelfde toegang als de andere `/api/spots/{messageId}`-adressen (opdracht 044).
- Test met een nep-newsserver, zoals de bestaande spottests. Kort vermelden in `docs/api-spots.md`.

**Webclient** — alleen `web/src/views/detail/index.tsx`
- Tabblad "Ruwe NFO" aanzetten; pas ophalen als het tabblad open is. Tonen als platte tekst in een `<pre>`
  (nooit als HTML), met regelafbreking. De paneeltitel en meldingen in het Nederlands.

**Werkwijze:** eerst `git log` en `git status`: begin alleen als `web/` schoon is (Claude commit eerst).
Testen met `pwsh build.ps1 -Snel`. Lokaal committen, niet pushen of pullen.
