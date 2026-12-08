using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NZBstreamer.Core.Instellingen;
using NZBstreamer.Server;

namespace NZBstreamer.Tests;

public class WensMeldingenTests
{
    [Test]
    public async Task Instellingen_StaanStandaardUitEnGeheimenWordenNietTeruggestuurd()
    {
        var data = Directory.CreateTempSubdirectory("wens-kanalen-").FullName;
        try
        {
            var nep = new FakeWensMeldingenVerzender();
            await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => { b.UseSetting("Data", data).UseSetting("SpotSyncMinuten", "0"); b.ConfigureTestServices(s => { s.RemoveAll<IWensMeldingenVerzender>(); s.AddSingleton<IWensMeldingenVerzender>(nep); }); });
            using var client = factory.CreateClient();
            var standaard = await client.GetStringAsync("/api/instellingen/wensen-meldingen");
            Assert.That(standaard, Does.Contain("\"aan\":false"));
            using var opgeslagen = await client.PutAsJsonAsync("/api/instellingen/wensen-meldingen", new
            {
                email = new { aan = false, host = "smtp.invalid", poort = 587, gebruiker = "user", afzender = "a@example.invalid", geadresseerde = "b@example.invalid", tls = true },
                telegram = new { aan = true }, smtpWachtwoord = "fake-smtp-secret", telegramBotToken = "fake-telegram-secret", telegramChatId = "fake-chat"
            });
            Assert.That(opgeslagen.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            var opnieuw = await client.GetStringAsync("/api/instellingen/wensen-meldingen");
            Assert.Multiple(() =>
            {
                Assert.That(opnieuw, Does.Contain("\"sleutelIngesteld\":true"));
                Assert.That(opnieuw, Does.Contain("\"botTokenIngesteld\":true"));
                Assert.That(opnieuw, Does.Not.Contain("fake-smtp-secret"));
                Assert.That(opnieuw, Does.Not.Contain("fake-telegram-secret"));
                Assert.That(opnieuw, Does.Not.Contain("fake-chat"));
            });
            using var testmelding = await client.PostAsJsonAsync("/api/instellingen/wensen-meldingen/test", new { kanaal = "telegram" });
            Assert.That(testmelding.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(nep.Aantal, Is.EqualTo(1));
        }
        finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); Directory.Delete(data, true); }
    }

    [Test]
    public async Task InstellingenZijnAlleenVoorBeheerder()
    {
        var data = Directory.CreateTempSubdirectory("wens-kanalen-auth-").FullName;
        try
        {
            var users = new GebruikersOpslag(data);
            users.EersteGebruiker("beheer", "beheer-test-wachtwoord", IPAddress.Loopback, null, [], new ReleaseVoorkeur());
            users.VoegToe("kijker", "kijker-test-wachtwoord", "gebruiker");
            await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Data", data).UseSetting("SpotSyncMinuten", "0"));
            using var client = factory.CreateClient();
            await client.PostAsJsonAsync("/api/aanmelden", new { naam = "kijker", wachtwoord = "kijker-test-wachtwoord" });
            using var antwoord = await client.GetAsync("/api/instellingen/wensen-meldingen");
            Assert.That(antwoord.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        }
        finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); Directory.Delete(data, true); }
    }
}

sealed class FakeWensMeldingenVerzender : IWensMeldingenVerzender
{
    public int Aantal { get; private set; }
    public Task<bool> VerstuurAsync(string kanaal,string titel,string tekst,CancellationToken ct){Aantal++;return Task.FromResult(true);}
}
