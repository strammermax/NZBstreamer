# Overdracht NZBstreamer — 7 december 2026

Bedoeld om op een andere pc verder te werken, ook voor een nieuwe Claude- of Codex-sessie (lees dit eerst).

## 1. Op de nieuwe pc beginnen

1. Installeren: Git, PowerShell 7, .NET 10 SDK, Node 24. Voor omzetten in de speler: ffmpeg (zie `tools/README.md`).
2. `git clone https://github.com/strammermax/NZBstreamer.git` (privérepo, dus eerst aanmelden bij GitHub).
3. Controleren: `pwsh build.ps1 -Snel`.
4. Starten: `start.cmd` (server op poort 8100, webclient op 5173).
5. Plugin-ZIP's: `pwsh plugins.ps1` → `dist/plugins/`.

## 2. Staat niet in git — zelf meenemen van de oude pc

| Wat | Waar op de oude pc | Hoe meenemen |
|---|---|---|
| Instellingen, wachtwoorden, plugininstellingen, blokkades, bewaarde spots | `src/NZBstreamer.Server/bin/Release/net10.0/data` | In de app: Instellingen → Meenemen → exporteren (eigen wachtwoord), op de nieuwe pc importeren |
| Spotdatabase, NZB's, downloads | dezelfde `data`-map | Niet nodig (spots worden opnieuw opgehaald); anders de map kopiëren met de server uit |
| Weergavevoorkeuren | in de browser | Opnieuw instellen |
| SmartAdmin-template | `HTML-template/` | Map kopiëren; **nooit in git** |
| Externe programma's (ffmpeg e.d.) | `tools/windows/` | Kopiëren of opnieuw downloaden |
| Verslag van de functievergelijking door de lokale pc | `docs/functioneel/` | Kopiëren als je het wilt houden (bewust niet in git) |
| Geheugennotities van Claude | `%USERPROFILE%\.claude\projects\d--Project-Start-plugin\memory\` | Niet nodig: de afspraken staan hieronder |

## 3. Stand van zaken

- `main` op GitHub is bijgewerkt en gebouwd: 355 servertests en 137 webtests groen, drie lint-waarschuwingen.
- Fase 8 (must-haves) en fase 9 (SmartAdmin-opmaak) zijn af. Het actieve plan is `docs/PVA-verolg.md`
  (`docs/pva.md` is vastgelopen). Verschillen met Start: `docs/funct-verschillend.md`.
- Opdrachten 027–038 zijn gedaan.

**Open, in deze volgorde** (`docs/opdrachten/`):
1. `039-watchlist.md` — Codex was hiermee bezig. Het half-affe werk staat op de tak `wip/039-watchlist`
   (niet getest). Verder gaan op de nieuwe pc, op `main`:
   `git fetch && git cherry-pick --no-commit origin/wip/039-watchlist`
2. `040-trailer.md`
3. `041-subfilters-inklappen.md`

Is 039 op de oude pc intussen gecommit en gepusht, dan is de tak niet meer nodig.

**Nog niet in een opdracht:** documentlezer, plugin-updater, Plex-plugin, zoeken op acteur, RAR4-wachtwoord,
spot plaatsen, persoonlijke filterprofielen.

**Nog niet echt getest** (alleen met nepgegevens): een echte release afspelen, SABnzbd sturen/pauzeren/hervatten,
online ondertitels met een eigen API-sleutel, trailers van TMDB, centrale blacklist met een eigen bron, en de
release-workflow met plugin-ZIP's (draait pas bij een tag `v*`).

## 4. Werkafspraken

- Antwoorden in het Nederlands, eenvoudig uitgelegd; zelf testen vóór je iets meldt.
- Claude: `src/`, `tests/`, `docs/`, gedeelde API-typen, reviews, en **alleen Claude pusht**.
- Codex: `web/` en de opdrachten; commit lokaal, niet pullen of pushen. Geen PR's.
- Altijd minstens twee opdrachten klaar vooruit.
- Nooit Codex' niet-gecommitte werk stashen of overschrijven; bouwen in een aparte worktree.
- Pushen alleen als `build.ps1 -Snel` met exitcode 0 eindigt.
- Geen code van Start (Loek) overnemen, alleen als inspiratie; Start.py niet aanpassen. Spotweb is BSD-3: naam vermelden.
- Geheimen nooit lezen, loggen, in adressen of in de browseropslag zetten.
- Op de draaiende Start-site alleen kijken: nooit een NZB of spot plaatsen.
- SmartAdmin-licentie is gekocht; de code mag in `web/` gebruikt worden (besluit eigenaar).

## 5. Vóór de repo openbaar wordt

- Aankoopvoorwaarden van SmartAdmin nalopen.
- Screenshots met echte spotlijsten (`docs/op038-*.png`) verwijderen, ook uit de geschiedenis.
- Interne netwerkadressen uit `docs/` halen, ook uit de geschiedenis.
- De overgenomen lijst met providervoorinstellingen zelf opnieuw samenstellen.
- De verwijzing van pull request 1 op GitHub bevat nog een oud e-mailadres: opruimen.
