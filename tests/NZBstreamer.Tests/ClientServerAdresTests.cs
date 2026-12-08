using NZBstreamer.Core.Instellingen;

namespace NZBstreamer.Tests;

public sealed class ClientServerAdresTests
{
    [TestCase("http://localhost:8100", true)]
    [TestCase("https://media.example.test/nzbstreamer", true)]
    [TestCase("ftp://localhost", false)]
    [TestCase("javascript:alert(1)", false)]
    [TestCase("http://user:pass@example.test", false)]
    [TestCase("not a url", false)]
    [TestCase(null, false)]
    public void AccepteertAlleenHttpAdresZonderIngebouwdeLogin(string? adres, bool verwacht)
    {
        Assert.That(ClientServerAdres.IsGeldig(adres), Is.EqualTo(verwacht));
    }
}
