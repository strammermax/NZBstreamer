# Opdracht 001 — NZB-parser (voor Codex)

## Doel
Een snelle, zuinige NZB-parser in `NZBstreamer.Core`, als basis voor live streamen: uit een NZB moet de server per bestand
weten welke Usenet-artikelen (segmenten) in welke volgorde horen en hoe groot ze zijn.

## Werkwijze
- Branch: `codex/nzb-parser` vanaf `main`. Eén pull request naar `main`.
- Lees eerst `README.md` (architectuur, Ports & Adapters licht) en kijk naar `src/NZBstreamer.Core/Yenc` voor stijl.
- Klaar = `pwsh build.ps1 -Snel` groen lokaal **en** CI groen op de PR.
- Neem **geen** code over uit Start (Loek): die heeft geen licentie. Zelf schrijven.

## Eisen
1. Namespace `NZBstreamer.Core.Nzb`. Publieke types:
   - `NzbDocument` (Bestanden, Metadata zoals `password`/`title` uit `<head><meta type=...>`)
   - `NzbBestand` (Onderwerp, Poster, Datum (`DateTimeOffset` uit unix-tijd), Groepen, Segmenten, **Bestandsnaam**, TotaleGrootte)
   - `NzbSegment` (Nummer, Bytes, MessageId — zonder `<` `>`)
   - `NzbParser.Lees(Stream)` → `NzbDocument`; ongeldige invoer → `NzbFout` (eigen exception) met duidelijke Nederlandse melding.
2. **Zuinig en AOT-vriendelijk**: `XmlReader` (streaming), geen `XDocument`/`XmlSerializer`/reflectie. Moet een NZB van
   ~75.000 segmenten (50 GB) in < 1 s parsen met weinig geheugen. `DtdProcessing.Prohibit`, `XmlResolver = null` (geen XXE).
3. Namespace `http://www.newzbin.com/DTD/2003/nzb` én NZB's zonder namespace accepteren.
4. Segmenten **gesorteerd op nummer**; dubbele nummers: eerste houden. Ontbrekende nummers (gaten) melden via
   `NzbBestand.OntbrekendeSegmenten` (lijst nummers), niet als fout.
5. **Bestandsnaam uit het onderwerp**: eerst de tekst tussen aanhalingstekens (`"film.part01.rar"`), anders het laatste
   woord dat op een bestandsextensie lijkt; HTML-entiteiten (`&quot;`) zijn al door XmlReader gedecodeerd.
6. Hulp: `NzbDocument.Sorteer()` — bestanden in logische volgorde: `.par2` achteraan, `.partNN.rar`/`.rNN`/`.7z.NNN`
   op volgnummer (part01 < part02 < part10).

## Tests (NUnit, in `tests/NZBstreamer.Tests/NzbParserTests.cs`)
- Gewone NZB met 2 bestanden, meta-velden, groepen.
- Zonder namespace.
- Segmenten door elkaar + dubbel + gat (OntbrekendeSegmenten klopt).
- Bestandsnaam: met aanhalingstekens, zonder, met `&quot;`, yEnc-onderwerp `"x.mkv" yEnc (1/50)`.
- Sorteer: par2 achteraan, part2 vóór part10, `.r00` na `.rar`.
- Kapotte XML en DTD/entity-aanval → `NzbFout`.
- Prestatie: gegenereerde NZB met 75.000 segmenten parsen < 1 s (ruime marge, `[Category("Prestatie")]`).

## Niet doen
- Geen NNTP/downloaden, geen RAR. Alleen parsen. Geen nieuwe NuGet-pakketten.
