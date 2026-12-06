# Opdracht 008 — Webclient: omgezette stream als de browser het formaat niet kan (PvA 5.2, clientdeel)

## Doel
MKV met DTS/AC3 enz. speelt in de browser af via de server-omzetting naar MP4, zonder dat de gebruiker iets hoeft te doen.

## Werkwijze (zie "Werkafspraak" in `docs/pva.md`)
- Eerst `(bezig: codex 008)` achter 5.2 in het PvA en lokaal committen. **Alleen `web/`**, lokaal committen, niet pushen.
- Klaar = `pwsh build.ps1 -Snel` groen; melden. Geen nieuwe npm-pakketten.

## Server-API (bestaat al)
```ts
// GET /api/stream/{id}/mp4[?bestand=&wachtwoord=&start=<seconden>]
//   → 200 video/mp4 (fragmented, GEEN Range, GEEN duur bekend; doorspoelen = nieuwe aanvraag met start=)
//   → 409 { melding, wachtwoordNodig? } zoals /api/stream; 501 { melding } = ffmpeg ontbreekt; 503 geen newsserver
```

## Wat bouwen
1. Speler: geeft de `<video>` een fout terwijl `/api/stream` zelf 200/206 geeft (browser kan het formaat niet),
   schakel dan automatisch over naar `/api/stream/{id}/mp4` (met hetzelfde wachtwoord). Toon klein "Omgezet voor de browser".
2. Doorspoelen in omzet-modus: eigen tijdbalk is NIET nodig. Wel: knoppen **−30 s / +30 s / +5 min** die `start=` aanpassen
   (huidige positie = `start + video.currentTime`) en de `src` vervangen.
3. 501 → melding "ffmpeg ontbreekt op de server — gebruik Open in VLC".
4. De VLC-knop blijft de originele `/api/stream`-URL kopiëren (VLC kan alles).
5. Tests (vitest): overschakelen naar `/mp4` bij videofout, `start=` na +5 min, melding bij 501.
