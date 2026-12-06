# Opdracht 009 — Webclient: scherm Plugins en Over (PvA 3.x / 5.12, eerste stap)

## Doel
De gebruiker ziet welke plugins de server kent en welke versie de server draait. Basis voor pluginbeheer (5.12) later.

## Werkwijze (zie "Werkafspraak" in `docs/pva.md`)
- Na 008. Lokaal committen, **niet pushen**, **alleen `web/`**. Klaar = `pwsh build.ps1 -Snel` groen; melden.
- Geen nieuwe npm-pakketten. Sober, zoals Instellingen.

## Server-API (bestaat al)
```ts
// GET /api/health  → { status: 'ok', versie: string }
// GET /api/plugins → PluginManifest[]
interface PluginManifest { id: string; naam: string; versie: string; programma: string; gebeurtenissen?: string[] | null; omschrijving?: string | null }
```
Zonder plugins geeft de server `[]`.

## Wat bouwen
1. Route `#/plugins`, bereikbaar via de bovenbalk (bij Instellingen).
2. Bovenaan "Server: versie X" (uit `/api/health`); bij een fout: "Server niet bereikbaar".
3. Lijst/kaarten per plugin: naam, versie, omschrijving, gebeurtenissen als kleine labels.
4. Lege toestand: "Nog geen plugins. Zet een map met `plugin.json` in `data/plugins/`." met een link naar
   `docs/plugins.md` (bestaat later; gewone tekst is genoeg).
5. Nog **geen** knoppen voor installeren/verwijderen (komt bij 5.12; dan volgt een server-API).
6. Tests (vitest): lijst toont plugins, lege toestand, versie zichtbaar, foutmelding als health faalt.
