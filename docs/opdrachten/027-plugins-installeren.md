# Opdracht 027: plugins installeren en verwijderen (pluginscherm)

**Voor:** Codex (alleen `web/`). **Hangt af van:** 024 (pluginscherm). **Server:** klaar (5.12), zie `docs/plugins.md`.

## Wat
Op het pluginscherm uit 024:
1. Knop **"Plugin installeren"**: bestandskiezer (alleen `.zip`). Stuur het bestand als body naar `POST /api/plugins`
   met `Content-Type: application/zip`. Toon tijdens het uploaden "Installeren…".
   - Gelukt: melding "<naam> <versie> geïnstalleerd", of bij `vorigeVersie` "bijgewerkt van X naar Y"
     (lager = "teruggezet naar"). Ververs `plugins` en `plugins/status`.
   - 400: toon `melding` uit het antwoord.
2. Per plugin een knop **"Verwijderen"** met een bevestiging (dialoog) en een vinkje
   **"Ook instellingen en gegevens wissen"** (standaard uit). `DELETE /api/plugins/{id}` met `?gegevens=true` als het
   vinkje aan staat. Daarna lijst verversen.

## Typen
`PluginInstallatie` staat in `web/src/api/typen.ts` (niet aanpassen; vraag Claude als er iets mist).

## Tests (Vitest)
- installeren: fetch krijgt POST met de ZIP als body en het juiste Content-Type; succesmelding met versie;
- upgrade-melding met vorige versie; foutmelding bij 400;
- verwijderen: zonder vinkje geen `?gegevens`, met vinkje wel; annuleren in de dialoog doet niets.

## Klaar als
`pwsh build.ps1 -Snel` groen; lokaal committen, niet pushen.
