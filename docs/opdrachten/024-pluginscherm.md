# Opdracht 024 — Webclient: pluginscherm met instellingen uit het schema (PvA 3.1, 5.12-client)

## Doel
Per plugin zien of hij draait, en zijn instellingen invullen in een formulier dat automatisch uit `plugin.json` komt.

## Werkwijze
- Na 023. Eerst `(bezig: codex 024)` bij 3.1 in het PvA en lokaal committen. **Alleen `web/`**, lokaal committen, niet pushen.
- Klaar = `pwsh build.ps1 -Snel` groen; melden. Geen nieuwe npm-pakketten. Typen in `typen.ts` (Claude):
  `PluginManifest` (nu met `instellingen`), `PluginInstelling`, `PluginSoort`, `PluginWaarden`, `PluginStatus`.

## Server-API (bestaat)
- `GET /api/plugins` → `PluginManifest[]` (met `instellingen`: het schema).
- `GET /api/plugins/status` → `PluginStatus[]` (`draait`, `herstarts`, `fout`).
- `GET /api/plugins/{id}/instellingen` → `{ waarden, geheimen }`; `geheimen[sleutel]` = alleen of het is ingevuld.
- `PUT /api/plugins/{id}/instellingen` `{ sleutel: waarde }` → 204 | 400 `{ fouten: { sleutel: melding } }` | 404.
  Alleen gewijzigde sleutels sturen. `null` = terug naar de standaard. Geheim: `""` = wissen, weglaten = houden.

## Wat bouwen
1. Het bestaande pluginscherm uitbreiden: per plugin naam, versie, omschrijving en een status-chip
   (*draait* / *gestopt: <fout>* / *herstart x keer*). Status elke 10 s verversen zolang het scherm open is.
2. **Instellingenformulier per plugin**, gebouwd uit `instellingen`:
   - `tekst` → tekstveld; `getal` → getalveld met `min`/`max`; `aan` → schakelaar; `keuze` → keuzelijst (`keuzes`);
   - `geheim` → wachtwoordveld, leeg = houden; toon "ingevuld" als `geheimen[sleutel]`, met knop **Wissen** (stuurt `""`);
   - `label` als label, `uitleg` als hulptekst; knop **Standaard** per veld (stuurt `null`).
   - Opslaan stuurt alleen wat veranderd is; fouten per veld uit `fouten`.
3. Plugin zonder `instellingen`: geen formulier, alleen de status.

## Tests (Vitest)
- Formulier bouwt de vijf soorten goed op; keuze toont de keuzes; getal respecteert min/max.
- Geheim wordt nooit getoond of in `localStorage`/console gezet; leeg laten stuurt niets mee; Wissen stuurt `""`.
- Alleen gewijzigde velden in de PUT; fouten per veld zichtbaar.

## Niet doen
- Geen wijzigingen buiten `web/`; `typen.ts` alleen lezen.
