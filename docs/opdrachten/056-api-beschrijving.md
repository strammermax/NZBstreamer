# Opdracht 056 — API-beschrijving (Swagger/OpenAPI) (Codex, lage prioriteit)

Leuk om te hebben, niet dringend: pas oppakken na 051, 053, 054 en 055.

Doel: een beheerder of scriptschrijver kan zien welke routes de server heeft en ze uitproberen.

## Werkwijze

Alleen `src/`, `tests/` en `docs/`, niet `web/`. Geen `git add -A`, `stash`, `clean` of `reset`; lokaal committen, niet
pushen.

## Eerst een proef

Controleer of OpenAPI-generatie samengaat met onze Native AOT-build (`Microsoft.AspNetCore.OpenApi`). Rapporteer
waarschuwingen, de groei van de uitvoer en welke testpagina je voorstelt (met licentie) voordat je verder bouwt.

## Daarna

- `GET /api/openapi.json` met alle routes, aanvragen en antwoorden.
- Een testpagina die zonder internet werkt (geen bestanden van een extern CDN).
- Beide alleen voor beheerders als accounts aan staan; niet voor plugin- of spelerssleutels.
- Geen wachtwoorden, sleutels of echte waarden in voorbeelden.
- `docs/` uitleggen hoe een script als beheerder aanmeldt (`POST /api/aanmelden`).

## Klaar wanneer

Tests voor: de beschrijving bevat de bekende routes, 403 voor een gewone gebruiker, en de AOT-build draait en de
routes antwoorden.
