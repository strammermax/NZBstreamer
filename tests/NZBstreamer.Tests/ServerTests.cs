using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using NZBstreamer.Server;
using NZBstreamer.Core.Instellingen;
using NZBstreamer.Core.Downloaden;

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
            Assert.That(tekst, Does.Contain("/api/ik/steam-sleutel"));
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
    public async Task DownloadOverzicht_IsBeheerderOnlyMaarIndividueleDownloadRouteBlijftGedeeld()
    {
        var data=Directory.CreateTempSubdirectory("download-overzicht-auth-").FullName;
        try
        {
            var users=new GebruikersOpslag(data);
            users.EersteGebruiker("beheer","beheer-test-wachtwoord",IPAddress.Loopback,null,[],new ReleaseVoorkeur());
            users.VoegToe("kijker","kijker-test-wachtwoord","gebruiker");
            await using var fabriek=new WebApplicationFactory<Program>().WithWebHostBuilder(b=>b.UseSetting("Data",data).UseSetting("SpotSyncMinuten","0"));
            using var admin=fabriek.CreateClient();using var kijker=fabriek.CreateClient();
            await admin.PostAsJsonAsync("/api/aanmelden",new{naam="beheer",wachtwoord="beheer-test-wachtwoord"});
            await kijker.PostAsJsonAsync("/api/aanmelden",new{naam="kijker",wachtwoord="kijker-test-wachtwoord"});
            using var adminOverzicht=await admin.GetAsync("/api/download");
            using var kijkerOverzicht=await kijker.GetAsync("/api/download");
            using var eigenDownload=await kijker.GetAsync("/api/download/not-a-valid-id");
            Assert.Multiple(() =>
            {
                Assert.That(adminOverzicht.StatusCode,Is.EqualTo(HttpStatusCode.OK));
                Assert.That(kijkerOverzicht.StatusCode,Is.EqualTo(HttpStatusCode.Forbidden));
                Assert.That(eigenDownload.StatusCode,Is.EqualTo(HttpStatusCode.NotFound));
            });
        }
        finally{Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();Directory.Delete(data,true);}
    }

    [Test]
    public async Task SteamSleutel_WordtAlleenAlsIngesteldTeruggegeven()
    {
        var data=Directory.CreateTempSubdirectory("steam-secret-").FullName;
        try
        {
            await using var fabriek=new WebApplicationFactory<Program>().WithWebHostBuilder(b=>b.UseSetting("Data",data).UseSetting("SpotSyncMinuten","0"));
            using var client=fabriek.CreateClient();
            using var save=await client.PutAsJsonAsync("/api/instellingen/metadata",new{aan=true,taal="nl-NL",steamSleutel="steam-test-geheim"});
            using var get=await client.GetAsync("/api/instellingen/metadata");var body=await get.Content.ReadAsStringAsync();
            Assert.Multiple(()=>{Assert.That(save.StatusCode,Is.EqualTo(HttpStatusCode.NoContent));Assert.That(get.StatusCode,Is.EqualTo(HttpStatusCode.OK));Assert.That(body,Does.Contain("steamSleutelIngesteld").And.Contain("true"));Assert.That(body,Does.Not.Contain("steam-test-geheim"));});
            Assert.That(await File.ReadAllTextAsync(Path.Combine(data,"secrets.json")),Does.Contain("steam-test-geheim"));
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
        var bestaandData = Directory.CreateTempSubdirectory("wizard-existing-status-").FullName;
        try
        {
            await using var fabriek = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Data", data).UseSetting("SpotSyncMinuten", "0"));
            using var client = fabriek.CreateClient();
            var leeg = await client.GetFromJsonAsync<InstallatieStatus>("/api/instellen/status");
            Assert.That(leeg?.Nodig, Is.True);
            Assert.That(File.Exists(Path.Combine(data, "installatie-wizard-open")), Is.True);
            var opslag = new InstellingenOpslag(bestaandData);
            opslag.Bewaar(Instellingen.Standaard, new Geheimen());
            await using var bestaandFabriek = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Data", bestaandData).UseSetting("SpotSyncMinuten", "0"));
            using var bestaandClient = bestaandFabriek.CreateClient();
            var bestaand = await bestaandClient.GetFromJsonAsync<InstallatieStatus>("/api/instellen/status");
            Assert.That(bestaand?.Nodig, Is.False);
            Assert.That(bestaand?.HeeftGebruikers, Is.False);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(data, true);
            Directory.Delete(bestaandData, true);
        }
    }

    [Test]
    public async Task DownloadMap_WeigertNietEnBewaartDeKeuze()
    {
        var data = Directory.CreateTempSubdirectory("download-map-").FullName;
        var gekozen = Path.Combine(data, "eigen-downloads");
        try
        {
            await using var fabriek = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Data", data).UseSetting("SpotSyncMinuten", "0"));
            using var client = fabriek.CreateClient();
            using var save = await client.PutAsJsonAsync("/api/instellingen/downloadmap", new { map = gekozen });
            using var leeg = await client.PutAsJsonAsync("/api/instellingen/downloadmap", new { map = (string?)null });
            var status = await client.GetFromJsonAsync<DownloadMapStatus>("/api/instellingen/downloadmap");
            var manager = fabriek.Services.GetRequiredService<DownloadBeheer>();
            Assert.Multiple(() =>
            {
                Assert.That(save.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(leeg.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(status?.EigenMap, Is.True);
                Assert.That(status?.Map, Is.EqualTo(Path.GetFullPath(gekozen)));
                Assert.That(Directory.Exists(gekozen), Is.True);
                Assert.That(manager.DownloadMap, Is.EqualTo(Path.GetFullPath(gekozen)));
            });
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(data, true);
        }
    }

    [Test]
    public async Task WizardKanAlleenDoorBeheerderOpnieuwGestartEnAfgerondWorden()
    {
        var data = Directory.CreateTempSubdirectory("wizard-repeat-").FullName;
        try
        {
            var users = new GebruikersOpslag(data);
            users.EersteGebruiker("beheer", "beheer-wachtwoord-lang", IPAddress.Loopback, null, [], new ReleaseVoorkeur());
            users.VoegToe("kijker", "kijker-wachtwoord-lang", "gebruiker");
            await using var fabriek = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Data", data).UseSetting("SpotSyncMinuten", "0"));
            using var admin = fabriek.CreateClient();
            using var kijker = fabriek.CreateClient();
            await admin.PostAsJsonAsync("/api/aanmelden", new { naam = "beheer", wachtwoord = "beheer-wachtwoord-lang" });
            await kijker.PostAsJsonAsync("/api/aanmelden", new { naam = "kijker", wachtwoord = "kijker-wachtwoord-lang" });

            using var geweigerd = await kijker.PostAsync("/api/instellen/start", content: null);
            using var gestart = await admin.PostAsync("/api/instellen/start", content: null);
            var status = await admin.GetFromJsonAsync<InstallatieStatus>("/api/instellen/status");
            using var afgerond = await admin.PostAsync("/api/instellen/voltooien", content: null);
            var klaar = await admin.GetFromJsonAsync<InstallatieStatus>("/api/instellen/status");
            Assert.Multiple(() =>
            {
                Assert.That(geweigerd.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
                Assert.That(gestart.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
                Assert.That(status?.Nodig, Is.True);
                Assert.That(afgerond.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
                Assert.That(klaar?.Nodig, Is.False);
            });
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(data, true);
        }
    }

    [Test]
    public async Task Gebruikersmodus_SluitNetwerkEnSchakeltTerugMetBewaardBeheerderaccount()
    {
        var data = Directory.CreateTempSubdirectory("account-mode-api-").FullName;
        try
        {
            var users = new GebruikersOpslag(data);
            users.EersteGebruiker("beheer", "beheer-wachtwoord-lang", IPAddress.Loopback, null, [], new ReleaseVoorkeur());
            users.VoegToe("kijker", "kijker-wachtwoord-lang", "gebruiker");
            await using var fabriek = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Data", data).UseSetting("SpotSyncMinuten", "0")
                .ConfigureServices(services => services.AddSingleton<IStartupFilter>(new TestRemoteIpFilter())));
            using var admin = fabriek.CreateClient();
            using var kijker = fabriek.CreateClient();
            await admin.PostAsJsonAsync("/api/aanmelden", new { naam = "beheer", wachtwoord = "beheer-wachtwoord-lang" });
            await kijker.PostAsJsonAsync("/api/aanmelden", new { naam = "kijker", wachtwoord = "kijker-wachtwoord-lang" });

            using var userWijziging = await kijker.PutAsJsonAsync("/api/instellingen/modus", new { modus = "een", bevestiging = "EEN GEBRUIKER" });
            using var nietBevestigd = await admin.PutAsJsonAsync("/api/instellingen/modus", new { modus = "een" });
            using var een = await admin.PutAsJsonAsync("/api/instellingen/modus", new { modus = "een", bevestiging = "EEN GEBRUIKER" });
            var statusEen = await admin.GetFromJsonAsync<GebruikersStatus>("/api/aanmelden/status");
            var wizardStatusEen = await admin.GetFromJsonAsync<InstallatieStatus>("/api/instellen/status");
            using var externVerzoek = new HttpRequestMessage(HttpMethod.Get, "/api/health");
            externVerzoek.Headers.Host = "streamer.example";
            externVerzoek.Headers.TryAddWithoutValidation("X-Test-Remote", "192.0.2.10");
            using var netwerk = await admin.SendAsync(externVerzoek);
            using var meerdere = await admin.PutAsJsonAsync("/api/instellingen/modus", new { modus = "meerdere", naam = "beheer", wachtwoord = "beheer-wachtwoord-lang" });
            var statusMeerdere = await admin.GetFromJsonAsync<GebruikersStatus>("/api/aanmelden/status");
            var statusKijker = await kijker.GetFromJsonAsync<GebruikersStatus>("/api/aanmelden/status");

            Assert.Multiple(() =>
            {
                Assert.That(userWijziging.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
                Assert.That(nietBevestigd.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
                Assert.That(een.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(statusEen?.AccountsAan, Is.False);
                Assert.That(wizardStatusEen?.HeeftGebruikers, Is.True, "de wizard herkent accounts die in één-gebruikermodus bewaard zijn");
                Assert.That(netwerk.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
                Assert.That(meerdere.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(statusMeerdere?.Aangemeld, Is.True);
                Assert.That(statusKijker?.Aangemeld, Is.False, "oude sessies zijn ingetrokken bij de moduswissel");
                Assert.That(users.LijstGebruikers(), Has.Count.EqualTo(2));
            });
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(data, true);
        }
    }

    [Test]
    public async Task EersteGebruiker_OpAfstandVereistInstallatiecodeInHeader()
    {
        var data = Directory.CreateTempSubdirectory("wizard-code-remote-").FullName;
        try
        {
            _ = new GebruikersOpslag(data);
            var code = File.ReadAllText(Path.Combine(data, "gebruikers-instelcode.txt")).Trim();
            await using var fabriek = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Data", data).UseSetting("SpotSyncMinuten", "0")
                .ConfigureServices(services => services.AddSingleton<IStartupFilter>(new TestRemoteIpFilter())));
            async Task<HttpResponseMessage> Verstuur(string? installatiecode)
            {
                using var client = fabriek.CreateClient();
                using var request = new HttpRequestMessage(HttpMethod.Post, "/api/gebruikers/eerste")
                {
                    Content = JsonContent.Create(new { naam = "beheer", wachtwoord = "een-lang-wachtwoord" })
                };
                request.Headers.Host = "streamer.example";
                request.Headers.TryAddWithoutValidation("X-Test-Remote", "192.0.2.10");
                if (installatiecode is not null) request.Headers.TryAddWithoutValidation("X-Installatiecode", installatiecode);
                return await client.SendAsync(request);
            }

            using var geweigerd = await Verstuur("foute-code");
            using var toegestaan = await Verstuur(code);
            Assert.Multiple(() =>
            {
                Assert.That(geweigerd.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
                Assert.That(toegestaan.StatusCode, Is.EqualTo(HttpStatusCode.Created));
            });
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(data, true);
        }
    }

    private sealed record InstallatieStatus(bool Nodig, bool AccountsAan, bool HeeftGebruikers = false);
    private sealed record DownloadMapStatus(string? Map, bool EigenMap);

    private sealed class TestRemoteIpFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (ctx, vervolg) =>
            {
                if (IPAddress.TryParse(ctx.Request.Headers["X-Test-Remote"], out var adres)) ctx.Connection.RemoteIpAddress = adres;
                await vervolg();
            });
            next(app);
        };
    }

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
