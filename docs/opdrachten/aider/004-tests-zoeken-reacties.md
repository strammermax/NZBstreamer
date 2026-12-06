# Aider-opdracht 004 — NUnit-tests voor zoekvraag en reactiekoppen (PvA 1.8)

Bewerk: tests/NZBstreamer.Tests/SpotZoekReactieTests.cs
Lees: src/NZBstreamer.Core/Spotnet/SpotIndex.cs src/NZBstreamer.Core/Spotnet/SpotReacties.cs tests/NZBstreamer.Tests/SpotFormaatTests.cs

Schrijf een NIEUW bestand `tests/NZBstreamer.Tests/SpotZoekReactieTests.cs`. Wijzig GEEN andere bestanden.

REGELS (NUnit 4):
- Alleen `Assert.That(waarde, Is.EqualTo(...))`, `Is.Null`, `Is.Not.Null`, `Is.True`, `Is.False`. NOOIT `Assert.AreEqual`, `Assert.IsTrue`, `Assert.IsNull`.
- Geen `async`, geen `await`. Geen arrays in `[TestCase(...)]`: gebruik alleen strings en getallen.
- Verzin geen verwachte waarden: gebruik precies de waarden hieronder.
- Volg precies deze vorm:
```csharp
using NZBstreamer.Core.Nntp;
using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Tests;

public class SpotZoekReactieTests
{
    [TestCase("spider man", "\"spider\"* \"man\"*")]
    public void FtsVraag_MaaktPrefixVraag(string invoer, string verwacht)
        => Assert.That(SpotIndex.FtsVraag(invoer), Is.EqualTo(verwacht));

    private static OverzichtRegel Regel(string messageId, string van = "Jan <jan@spot.net>")
        => new(1, "onderwerp", van, "Tue, 14 Nov 2023 22:13:20 +0000", messageId);
}
```

Test:
1. `SpotIndex.FtsVraag(string?)`:
   - "spider man" → `"spider"* "man"*`
   - "Spider-Man" → `"Spider"* "Man"*`
   - "x" → `"x"*`
   - null, "" en "   " → null
   - "!!! ???" → null
   - "a b c d e f g h i j k l" → alleen de eerste 10 woorden: `"a"* "b"* "c"* "d"* "e"* "f"* "g"* "h"* "i"* "j"*`
2. `SpotReacties.UitOverzicht(OverzichtRegel)` (gebruik de helper `Regel`):
   - "<abc.7.1.2@spot.net>" → niet null; `Spot` is "abc@spot.net"; `Reactie.Waardering` is 7; `Reactie.Poster` is "Jan"; `Reactie.Tekst` is null.
   - "<abc.12.1.2@spot.net>" → `Reactie.Waardering` is 0 (buiten 0–10).
   - "<abc.1@spot.net>" → `Reactie.Waardering` is 0 (minder dan 4 delen).
   - "<geenpunt@spot.net>" → null.
   - "<abc.7.1.2>" (geen @) → null.
   - Van `"\"Piet\" <p@x>"` → `Reactie.Poster` is "Piet".

Klaar = `dotnet test -c Debug` slaagt. Commit lokaal met "Tests: zoekvraag en reactiekoppen (Aider)". Niet pushen.
