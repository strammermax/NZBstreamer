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

### Online zoeken zoals onze plugin `ondertitels`

De plugin kan nu alleen drie sleutels, een volgorde en talen. Neem uit onze Start-plugin over:

- Per dienst aan/uit en prioriteit. Per taal (eerst Nederlands, dan Engels) de diensten op volgorde; de eerste met een
  resultaat wint (spaart het dagquotum). Binnen een dienst wint de best passende releasenaam; OpenSubtitles ook op
  moviehash.
- OpenSubtitles.com met API-sleutel **en** gebruikersnaam en wachtwoord (geheim): downloaden vraagt een login.
- Dienst Bazarr: adres, API-sleutel (geheim) en padvertaling naar de gedeelde mediamap.
- Alleen online zoeken als de release zelf geen Nederlandse ondertitel heeft.
- Gevonden ondertitels bewaren; "niets gevonden" 12 uur onthouden, maar niet als een dienst een storing gaf. Eén
  zoektocht tegelijk per film of aflevering.
- Bij een aflevering op de achtergrond de volgende alvast zoeken (aan/uit, standaard aan).
- Optioneel (standaard uit): zoeken vóór het uitpakken, en bij nieuwe spots (hooguit 20 per dag, geen erotiek).

## 2. Plugin `trailer` (`src/Plugins/Trailer`, naam "Bioscooptrailers")

Terwijl een release wordt opgehaald, hersteld of uitgepakt, spelen **trailers van films die nu of binnenkort in de
Nederlandse bioscoop draaien**. Niet de trailer van de film die je klaarzet. Neem het gedrag over van onze eigen
`movieserieswebspeler` (`api_bioscoop_trailers` in `__init__.py` en het trailerdeel van `speler.js`):

- TMDB `now_playing` en `upcoming` (regio NL), eerst hetzelfde genre als de film, dan populariteit; 6 uur bewaren;
  trailer Nederlands, anders Engels; hooguit 3 per keer; al getoonde overslaan.
- Zonder TMDB-sleutel: KinoCheck (populair en nieuw).
- Route: `{ trailers: [{ youtube, titel, soort }] }` met `soort` "Nu in de bioscoop" of "Binnenkort in de bioscoop";
  invoer: NZB of spot, en de al getoonde nummers. Geen resultaat of een storing is een lege lijst, geen fout.
- TMDB loopt via de kern; de plugin krijgt de sleutel niet.
- Een volgende trailer start alleen bij nog minstens 2 minuten verwachte wachttijd; is de film eerder klaar, dan eerst
  de trailer afmaken. Al getoonde trailers onthoudt de webclient. De downloadstatus moet een schatting van de wachttijd
  geven (downloaden plus uitpakken).
- Instellingen: aan/uit. Vermeld dat er verbinding met YouTube (`youtube-nocookie.com`), TMDB of KinoCheck wordt
  gemaakt.
- Zonder plugin verandert er niets aan de speler. Het afspelen zelf maakt Claude in de webclient.

## 3. Wachtstatus

Het wachtscherm van onze webspeler toont de stappen Downloaden, Repareren, Uitpakken, Afspelen. Controleer of de
downloadstatus daarvoor alles geeft en vul aan: fase, bytes binnen en totaal, snelheid, resterende tijd, ontbrekende
stukjes, PAR2-stap en procent, uitpakken (archief x van y, bytes, snelheid, resterende tijd). Noem in het verslag de
veldnamen; het scherm maakt Claude.

## Klaar wanneer

Tests voor elke ondertitelbron en de keuzevolgorde, de beperkte sleutel (alleen die release), en bij de trailers: genrevoorkeur, al getoonde
overslaan, zonder sleutel, en een storing geeft een lege lijst (nagebootst TMDB en KinoCheck).
