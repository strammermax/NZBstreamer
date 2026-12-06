# Aider-opdracht 002 — NUnit-tests voor de hulpfuncties van DownloadBeheer (PvA 1.8)

Bewerk: tests/NZBstreamer.Tests/DownloadHulpTests.cs
Lees: src/NZBstreamer.Core/Downloaden/DownloadBeheer.cs src/NZBstreamer.Core/Nzb/NzbBestand.cs tests/NZBstreamer.Tests/NzbOpslagTests.cs

Schrijf een NIEUW bestand `tests/NZBstreamer.Tests/DownloadHulpTests.cs` (namespace `NZBstreamer.Tests`,
`public class DownloadHulpTests`, `using NZBstreamer.Core.Downloaden; using NZBstreamer.Core.Nzb;`).
Wijzig GEEN andere bestanden. Geen nieuwe NuGet-pakketten.

LET OP: alle functies hier zijn gewoon (synchroon). Gebruik GEEN `async` en GEEN `await`.

Maak een NzbBestand met precies deze hulpfunctie (kopieer letterlijk):
```csharp
private static NzbBestand B(string naam) => new(naam, "p", DateTimeOffset.UnixEpoch, ["a.b.test"], [new NzbSegment(1, 100, naam + "@t")], naam, 100, []);
```

Test:
1. `DownloadBeheer.IsPar2(string)` met `[TestCase]`: true voor "a.par2", "A.PAR2", "a.vol00+01.par2"; false voor "a.rar", "a.par", "par2.txt".
2. `DownloadBeheer.EersteArchief(IEnumerable<NzbBestand>)` geeft het bestand terug waar uitpakken mee begint.
   Controleer `Bestandsnaam` van het resultaat:
   - ["x.part2.rar", "x.part1.rar", "x.part3.rar"] → "x.part1.rar"
   - ["x.part02.rar", "x.part01.rar"] → "x.part01.rar"
   - ["x.r00", "x.r01", "x.rar"] → "x.rar"
   - ["x.7z.002", "x.7z.001"] → "x.7z.001"
   - ["film.zip", "x.nfo"] → "film.zip"
   - ["film.mkv", "x.nfo"] → null (gebruik `Is.Null` op het resultaat zelf)

Klaar = `dotnet test -c Debug` slaagt. Commit lokaal met boodschap "Tests: DownloadBeheer-hulpfuncties (Aider)". Niet pushen.
