using NZBstreamer.Core.Nntp;
using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Tests;

public class SpotZoekReactieTests
{
    [TestCase("spider man", "\"spider\"* \"man\"*")]
    [TestCase("Spider-Man", "\"Spider\"* \"Man\"*")]
    [TestCase("x", "\"x\"*")]
    [TestCase(null, null)]
    [TestCase("", null)]
    [TestCase("   ", null)]
    [TestCase("!!! ???", null)]
    [TestCase("a b c d e f g h i j k l", "\"a\"* \"b\"* \"c\"* \"d\"* \"e\"* \"f\"* \"g\"* \"h\"* \"i\"* \"j\"*")]
    public void FtsVraag_MaaktPrefixVraag(string invoer, string verwacht)
        => Assert.That(SpotIndex.FtsVraag(invoer), Is.EqualTo(verwacht));

    [TestCase("<abc.7.1.2@spot.net>", "abc@spot.net", 7, "Jan")]
    [TestCase("<abc.12.1.2@spot.net>", "abc@spot.net", 0, "Jan")]
    [TestCase("<abc.1@spot.net>", "abc@spot.net", 0, "Jan")]
    [TestCase("<geenpunt@spot.net>", null, 0, null)]
    [TestCase("<abc.7.1.2>", null, 0, null)]
    [TestCase("\"Piet\" <p@x>", "abc@spot.net", 7, "Piet")]
    public void UitOverzicht_ReturnsCorrectReactie(string messageId, string spot, int waardering, string poster)
    {
        var regel = Regel(messageId);
        if (spot == null)
        {
            Assert.That(SpotReacties.UitOverzicht(regel), Is.Null);
        }
        else
        {
            var result = SpotReacties.UitOverzicht(regel);
            Assert.That(result, Is.Not.Null);
            Assert.That(result.Value.Reactie.Spot, Is.EqualTo(spot));
            Assert.That(result.Value.Reactie.Waardering, Is.EqualTo(waardering));
            Assert.That(result.Value.Reactie.Poster, Is.EqualTo(poster));
            Assert.That(result.Value.Reactie.Tekst, Is.Null);
        }
    }

    private static OverzichtRegel Regel(string messageId, string van = "Jan <jan@spot.net>")
        => new(1, "onderwerp", van, "Tue, 14 Nov 2023 22:13:20 +0000", messageId);
}
