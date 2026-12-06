# Aider-opdracht 003 — NUnit-tests voor SpotFormaat (PvA 1.8)

Bewerk: tests/NZBstreamer.Tests/SpotFormaatTests.cs
Lees: src/NZBstreamer.Core/Spotnet/SpotFormaat.cs tests/NZBstreamer.Tests/DownloadHulpTests.cs

Schrijf een NIEUW bestand `tests/NZBstreamer.Tests/SpotFormaatTests.cs`. Wijzig GEEN andere bestanden.

REGELS (NUnit 4):
- Alleen `Assert.That(waarde, Is.EqualTo(...))`, `Is.Null`, `Is.True`, `Is.False`. NOOIT `Assert.AreEqual`, `Assert.IsTrue`, `Assert.IsNull`.
- Geen `async`, geen `await`.
- Volg precies deze vorm (voorbeeld, zo moet elke test eruitzien):
```csharp
using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Tests;

public class SpotFormaatTests
{
    [TestCase("a=Cb", "a\nb")]
    public void Ontsnap_GeeftTekst(string invoer, string verwacht)
        => Assert.That(SpotFormaat.Ontsnap(invoer), Is.EqualTo(verwacht));
}
```

Test:
1. `SpotFormaat.Ontsnap(string)`: "=C"→"\n", "=B"→"\r", "=A"→"\0", "=D"→"=", "geen codes"→"geen codes", "x=Dy=Cz"→"x=y\nz".
2. `SpotFormaat.NaarBase64(string)`: "ab-sc"→"ab/c", "ab-pc"→"ab+c", "abc"→"abc=", "ab"→"ab==", "abcd"→"abcd".
3. `SpotFormaat.Base64Bytes(string)`: "AQAB" geeft bytes {1, 0, 1}; "!!!" geeft null.
4. `SpotFormaat.SpotterId(byte[])`: resultaat bevat nooit '/', '+' of '=' (test met `new byte[] { 1, 2, 3, 4, 5 }` en
   `new byte[48]`), en twee keer dezelfde invoer geeft hetzelfde resultaat.

Klaar = `dotnet test -c Debug` slaagt. Commit lokaal met "Tests: SpotFormaat (Aider)". Niet pushen.
