# Opdracht 053 — Ondertitels uitbreiden en een trailer tijdens het wachten (Codex, na 048 en 051)

## Werkwijze

Alleen `src/`, `tests/`, `docs/` en `plugins.ps1`, **niet** `web/` (de speler past Claude aan). Geen `git add -A`,
`stash`, `clean` of `reset`; lokaal committen, niet pushen. Native AOT: alles registreren, server echt starten.

Onze eigen Start-plugins (`D:\Project\Start-plugin\src\Start\Start\Plugins`: `movieserieswebspeler`, `ondertitels`,
`_gedeeld/videostroom.py`, `_gedeeld/dvdocr.py`) zijn van onszelf en mogen als voorbeeld of 1-op-1 worden
overgenomen. Niets uit de rest van Start overnemen.

## 1. Ondertitels

Wat er al is: losse `.srt`/`.vtt` in de NZB, en de plugin `ondertitels` (online). Voeg toe:

- **Sporen in het videobestand** (MKV/MP4, tekstsporen): lijst met taal en titel, per spoor als WebVTT ophalen.
- **In een archief en na downloaden**: `Film.nl.srt` naast de video en in `Subs/`-mappen; keuzevolgorde zoals
  `_beste_srt` (geforceerde sporen niet als gewone kiezen).
- **Eén lijst** voor de webclient met alle bronnen: bron (`ingebouwd`, `los`, `online`), taal, label, adres; voorkeur
  Nederlands ingebouwd, Nederlands los, Engels ingebouwd, Engels los.
- **Externe spelers**: de gekozen ondertitel ook bereikbaar met dezelfde beperkte streamsleutel, zodat hij in de
  `.m3u` mee kan.
- Beeldondertitels (DVD/VobSub) via OCR: alleen een voorstel in het verslag (wat is er nodig op de machine).

## 2. Plugin `trailer` (`src/Plugins/Trailer`, naam "Trailer")

Terwijl een release wordt opgehaald, hersteld of uitgepakt, kan de speler een trailer tonen.

- Trailers via TMDB door de kern (de plugin krijgt de sleutel niet): Nederlands, anders Engels; officiële trailer eerst.
- Route die per NZB of spot `{ gevonden, titel, aanbieder, videoId }` geeft; niets gevonden is geen fout.
- Instellingen: automatisch starten (aan/uit), geluid standaard uit, taalvoorkeur.
- De webclient speelt hem af in een ingesloten YouTube-speler zonder cookies (`youtube-nocookie.com`). Meld in de
  instellingen dat daarbij verbinding met YouTube wordt gemaakt.
- Zonder plugin verandert er niets aan de speler.

## Klaar wanneer

Tests voor elke ondertitelbron en de keuzevolgorde, de beperkte sleutel (alleen die release), en trailer wel/niet
gevonden met een nagebootst TMDB.
