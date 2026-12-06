using NZBstreamer.Core.Nntp;
using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Tests;

public class SpotZoekReactieTests
{
    [TestCase("spider man", "\"spider\"* \"man\"*")]
    [TestCase("Spider-Man", "\"Spider\"* \"Man\"*")]
    [TestCase("x", "\"x\"*")]
    [TestCase("a b c d e f g h i j k l", "\"a\"* \"b\"* \"c\"* \"d\"* \"e\"* \"f\"* \"g\"* \"h\"* \"i\"* \"j\"*")]
    public void FtsVraag_MaaktPrefixVraag(string invoer, string verwacht)
        => Assert.That(SpotIndex.FtsVraag(invoer), Is.EqualTo(verwacht));

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("!!! ???")]
    public void FtsVraag_LeegGeeftNull(string? invoer)
        => Assert.That(SpotIndex.FtsVraag(invoer), Is.Null);

    private static OverzichtRegel Regel(string messageId, string van = "Jan <jan@spot.net>")
        => new(1, "onderwerp", van, "Tue, 14 Nov 2023 22:13:20 +0000", messageId);

    [Test]
    public void UitOverzicht_LeestSpotWaarderingEnAfzender()
    {
        var r = SpotReacties.UitOverzicht(Regel("<abc.7.1.2@spot.net>"));
        Assert.That(r, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(r!.Value.Spot, Is.EqualTo("abc@spot.net"));
            Assert.That(r.Value.Reactie.Waardering, Is.EqualTo(7));
            Assert.That(r.Value.Reactie.Poster, Is.EqualTo("Jan"));
            Assert.That(r.Value.Reactie.Tekst, Is.Null);
        });
    }

    [TestCase("<abc.12.1.2@spot.net>")]
    [TestCase("<abc.1@spot.net>")]
    public void UitOverzicht_OngeldigCijferIsNul(string messageId)
        => Assert.That(SpotReacties.UitOverzicht(Regel(messageId))!.Value.Reactie.Waardering, Is.EqualTo(0));

    [TestCase("<geenpunt@spot.net>")]
    [TestCase("<abc.7.1.2>")]
    public void UitOverzicht_OngeldigIsNull(string messageId)
        => Assert.That(SpotReacties.UitOverzicht(Regel(messageId)), Is.Null);

    [Test]
    public void UitOverzicht_AfzenderZonderAanhalingstekens()
        => Assert.That(SpotReacties.UitOverzicht(Regel("<abc.7.1.2@spot.net>", "\"Piet\" <p@x>"))!.Value.Reactie.Poster, Is.EqualTo("Piet"));
}
