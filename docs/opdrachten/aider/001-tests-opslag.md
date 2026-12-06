# Aider-opdracht 001 — Extra NUnit-tests voor NzbOpslag en hulpfuncties (PvA 1.8)

Bewerk: tests/NZBstreamer.Tests/NzbOpslagTests.cs
Lees: src/NZBstreamer.Core/Streamen/NzbOpslag.cs src/NZBstreamer.Core/Streamen/StreamSessies.cs tests/NZBstreamer.Tests/NzbParserTests.cs

Schrijf een NIEUW bestand `tests/NZBstreamer.Tests/NzbOpslagTests.cs` met NUnit 4-tests (namespace `NZBstreamer.Tests`,
`public class NzbOpslagTests`, Nederlandse testnamen zoals in de andere testbestanden, `Assert.That(...)`-stijl).
Wijzig GEEN andere bestanden. Geen nieuwe NuGet-pakketten.

Test deze publieke functies:
1. `NzbOpslag.GeldigId(string)`: true voor 16 kleine hex-tekens (bijv. "0123456789abcdef");
   false voor: "", "0123456789ABCDEF" (hoofdletters), 15 en 17 tekens, "../../secrets.json", "0123456789abcdeg".
   Gebruik `[TestCase]`.
2. `NzbOpslag.IsVideo(string)`: true voor "film.mkv", "FILM.MP4", "a.b.m2ts"; false voor "film.rar", "film.nfo", "film".
3. `NzbOpslag.ContentType(string)`: "film.mkv" → "video/x-matroska", "x.mp4" → "video/mp4", "x.webm" → "video/webm",
   "x.onbekend" → "application/octet-stream".
4. `StreamSessies.IsRarVolume(string)`: true voor "a.rar", "a.part01.rar", "a.r00", "a.r123"; false voor "a.par2",
   "a.vol000+01.par2", "a.mkv", "a.rar.txt".
5. `NzbOpslag.Bewaar(byte[])` met een tijdelijke map (`Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))`,
   opruimen in `[TearDown]`):
   - twee keer dezelfde NZB-bytes geeft hetzelfde id; `Lees(id)` geeft daarna een document met 1 bestand;
   - lege NZB `<nzb xmlns="http://www.newzbin.com/DTD/2003/nzb"/>` geeft `NzbFout` (namespace `NZBstreamer.Core.Nzb`);
   - `Lees("onbekend")` geeft null.
   Gebruik als geldige NZB een kleine string zoals in `NzbParserTests` (één file met één segment).

Klaar = `dotnet test -c Debug` slaagt. Commit lokaal met boodschap "Tests: NzbOpslag en hulpfuncties (Aider)". Niet pushen.
