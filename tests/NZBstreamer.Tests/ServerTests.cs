using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using NZBstreamer.Server;
using NZBstreamer.Core.Instellingen;

namespace NZBstreamer.Tests;

public class ServerTests
{
    [Test]
    public async Task OpenApi_BevatBekendeRoutes()
    {
        await using var fabriek = new WebApplicationFactory<Program>();
        using var client = fabriek.CreateClient();
        using var antwoord = await client.GetAsync("/api/openapi.json");
        var tekst = await antwoord.Content.ReadAsStringAsync();
        Assert.Multiple(() =>
        {
            Assert.That(antwoord.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(tekst, Does.Contain("/api/spots"));
            Assert.That(tekst, Does.Contain("/api/aanmelden"));
        });
    }

    [Test]
    public async Task ApiTestpagina_GebruiktLokaalMeegeleverdeBestanden()
    {
        await using var fabriek = new WebApplicationFactory<Program>();
        using var client = fabriek.CreateClient();
        using var pagina = await client.GetAsync("/api/docs/index.html");
        using var script = await client.GetAsync("/api/docs/swagger-ui-bundle.js");
        var html = await pagina.Content.ReadAsStringAsync();
        Assert.Multiple(() =>
        {
            Assert.That(pagina.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(script.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(html, Does.Contain("/api/openapi.json"));
            Assert.That(html, Does.Not.Contain("src=\"https://"));
        });
    }

    [Test]
    public async Task OpenApi_AlleenVoorBeheerderAlsAccountsAanStaan()
    {
        var data=Directory.CreateTempSubdirectory("openapi-auth-").FullName;
        try
        {
            var users=new GebruikersOpslag(data);
            users.EersteGebruiker("beheer","beheer-test-wachtwoord",System.Net.IPAddress.Loopback,null,[],new ReleaseVoorkeur());
            users.VoegToe("kijker","kijker-test-wachtwoord","gebruiker");
            await using var fabriek=new WebApplicationFactory<Program>().WithWebHostBuilder(b=>b.UseSetting("Data",data).UseSetting("SpotSyncMinuten","0"));
            using var admin=fabriek.CreateClient();using var gebruiker=fabriek.CreateClient();
            await admin.PostAsJsonAsync("/api/aanmelden",new{naam="beheer",wachtwoord="beheer-test-wachtwoord"});
            await gebruiker.PostAsJsonAsync("/api/aanmelden",new{naam="kijker",wachtwoord="kijker-test-wachtwoord"});
            Assert.That((await admin.GetAsync("/api/openapi.json")).StatusCode,Is.EqualTo(HttpStatusCode.OK));
            Assert.That((await gebruiker.GetAsync("/api/openapi.json")).StatusCode,Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That((await gebruiker.GetAsync("/api/docs/index.html")).StatusCode,Is.EqualTo(HttpStatusCode.Forbidden));
        }
        finally{Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();Directory.Delete(data,true);}
    }

    [Test]
    public async Task Health_GeeftOk()
    {
        await using var fabriek = new WebApplicationFactory<Program>();
        using var client = fabriek.CreateClient();
        using var antwoord = await client.GetAsync("/api/health");
        var tekst = await antwoord.Content.ReadAsStringAsync();
        Assert.Multiple(() =>
        {
            Assert.That(antwoord.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(tekst, Does.Contain("\"status\":\"ok\""));
        });
    }

    [Test]
    public async Task InstallatieStatus_IsAlleenNodigBijNieuweLegeInstallatie()
    {
        var data = Directory.CreateTempSubdirectory("wizard-status-").FullName;
        try
        {
            await using var fabriek = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Data", data).UseSetting("SpotSyncMinuten", "0"));
            using var client = fabriek.CreateClient();
            var leeg = await client.GetFromJsonAsync<InstallatieStatus>("/api/instellen/status");
            Assert.That(leeg?.Nodig, Is.True);
            var opslag = new InstellingenOpslag(data);
            opslag.Bewaar(Instellingen.Standaard, new Geheimen());
            var bestaand = await client.GetFromJsonAsync<InstallatieStatus>("/api/instellen/status");
            Assert.That(bestaand?.Nodig, Is.False);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(data, true);
        }
    }

    private sealed record InstallatieStatus(bool Nodig, bool AccountsAan);

    [Test]
    public async Task EenGebruiker_WeigertVreemdeHostEnOrigin()
    {
        var data = Directory.CreateTempSubdirectory("desktop-host-").FullName;
        try
        {
            await using var fabriek = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Data", data).UseSetting("SpotSyncMinuten", "0"));
            using var client = fabriek.CreateClient();
            using var vreemdeHost = new HttpRequestMessage(HttpMethod.Get, "/api/health");
            vreemdeHost.Headers.Host = "aanvaller.example";
            using var hostAntwoord = await client.SendAsync(vreemdeHost);
            using var lokaal = new HttpRequestMessage(HttpMethod.Get, "/api/health");
            lokaal.Headers.Host = "localhost";
            using var lokaalAntwoord = await client.SendAsync(lokaal);
            using var vreemdeOrigin = new HttpRequestMessage(HttpMethod.Post, "/api/aanmelden")
            {
                Content = JsonContent.Create(new { naam = "x", wachtwoord = "ongeldig" })
            };
            vreemdeOrigin.Headers.TryAddWithoutValidation("Origin", "https://aanvaller.example");
            using var originAntwoord = await client.SendAsync(vreemdeOrigin);
            Assert.Multiple(() =>
            {
                Assert.That(hostAntwoord.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
                Assert.That(lokaalAntwoord.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(originAntwoord.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            });
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(data, true);
        }
    }
}
