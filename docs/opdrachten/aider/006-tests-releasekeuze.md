# Aider-opdracht 006 — NUnit-tests voor ReleaseKeuze.Resolutie (PvA 5.1)

Bewerk: tests/NZBstreamer.Tests/ReleaseResolutieTests.cs
Lees: src/NZBstreamer.Core/Spotnet/ReleaseKeuze.cs

Schrijf een NIEUW bestand `tests/NZBstreamer.Tests/ReleaseResolutieTests.cs`. Wijzig GEEN andere bestanden.

REGELS (NUnit 4):
- Alleen `Assert.That(waarde, Is.EqualTo(...))`. NOOIT `Assert.AreEqual`.
- Geen `async`, geen `await`. In `[TestCase(...)]` alleen strings en getallen.
- Verzin geen verwachte waarden: gebruik precies de waarden hieronder.
- Volg precies deze vorm:
```csharp
using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Tests;

public class ReleaseResolutieTests
{
    [TestCase("Dune 2021 1080p BluRay", 1080)]
    public void Resolutie_UitTitel(string titel, int verwacht)
        => Assert.That(ReleaseKeuze.Resolutie(titel), Is.EqualTo(verwacht));
}
```

Voeg deze TestCase-regels toe (zelfde methode):
- "Dune 2021 1080p BluRay" → 1080
- "Dune.2021.2160p.WEB-DL" → 2160
- "Dune 2021 4K HDR" → 2160
- "Dune 2021 UHD" → 2160
- "Oude film 1999 720p" → 720
- "Serie S01E01 480p" → 480
- "Geen resolutie 2020" → 0
- "" → 0

Klaar = `dotnet test -c Debug --filter FullyQualifiedName~ReleaseResolutie` slaagt.
Commit lokaal met "Tests: releaseresolutie (Aider)". Niet pushen.
