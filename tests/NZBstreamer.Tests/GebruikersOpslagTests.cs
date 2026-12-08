using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using NZBstreamer.Core.Instellingen;
using NZBstreamer.Server;

namespace NZBstreamer.Tests;

public sealed class GebruikersOpslagTests
{
    [Test]
    public void MeerdereGebruikersmodusVraagtEerstEenLokaalBeheerdersaccount()
    {
        var map = Directory.CreateTempSubdirectory("nzbstreamer-setup-account-mode-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(map, "gebruikers-modus.txt"), "meerdere");
            var opslag = new GebruikersOpslag(map);
            Assert.That(opslag.AccountsAan, Is.False);
            var eerste = opslag.EersteGebruiker("beheer", "een-lang-wachtwoord", IPAddress.Loopback, null, [], new ReleaseVoorkeur());
            Assert.That(eerste.Gebruiker?.Rol, Is.EqualTo("beheerder"));
            Assert.That(opslag.AccountsAan, Is.True);
            Assert.That(new GebruikersOpslag(map).AccountsAan, Is.True);
        }
        finally { if (Directory.Exists(map)) Directory.Delete(map, recursive: true); }
    }

    [Test]
    public async Task SteamSleutelsZijnPerGebruikerEnGeheim()
    {
        var map = Directory.CreateTempSubdirectory("nzbstreamer-steam-user-key-").FullName;
        try
        {
            await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
            { b.UseSetting("Data", map); b.UseSetting("SpotSyncMinuten", "0"); });
            using var admin = factory.CreateClient();
            Assert.That((await admin.PostAsJsonAsync("/api/gebruikers/eerste", new { naam = "beheer", wachtwoord = "een-lang-wachtwoord" })).StatusCode, Is.EqualTo(HttpStatusCode.Created));
            Assert.That((await admin.PostAsJsonAsync("/api/aanmelden", new { naam = "beheer", wachtwoord = "een-lang-wachtwoord" })).StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That((await admin.PostAsJsonAsync("/api/gebruikers", new { naam = "kijker", wachtwoord = "nog-een-lang-wachtwoord", rol = "gebruiker" })).StatusCode, Is.EqualTo(HttpStatusCode.Created));
            using var user = factory.CreateClient();
            Assert.That((await user.PostAsJsonAsync("/api/aanmelden", new { naam = "kijker", wachtwoord = "nog-een-lang-wachtwoord" })).StatusCode, Is.EqualTo(HttpStatusCode.OK));

            using var save = await admin.PutAsJsonAsync("/api/ik/steam-sleutel", new { sleutel = "steam-geheim-beheer" });
            using var own = await admin.GetAsync("/api/ik/steam-sleutel");
            using var other = await user.GetAsync("/api/ik/steam-sleutel");
            var ownBody = await own.Content.ReadAsStringAsync();
            Assert.Multiple(() =>
            {
                Assert.That(save.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
                Assert.That(own.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(ownBody, Does.Contain("true").And.Not.Contain("steam-geheim-beheer"));
                Assert.That(other.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            });
            Assert.That(await other.Content.ReadAsStringAsync(), Does.Contain("false"));
            using var tooLong = await user.PutAsJsonAsync("/api/ik/steam-sleutel", new { sleutel = new string('x', 201) });
            Assert.That(tooLong.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        }
        finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); try { Directory.Delete(map, recursive: true); } catch (IOException) { } }
    }

    [Test]
    public async Task ApiBlijftOpenTotEersteAccount_DaarnaVraagtSessieEnControleertOrigin()
    {
        var map = Directory.CreateTempSubdirectory("nzbstreamer-auth-api-").FullName;
        try
        {
            await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
            { b.UseSetting("Data", map); b.UseSetting("SpotSyncMinuten", "0"); });
            using var client = factory.CreateClient();
            Assert.That((await client.GetAsync("/api/health")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
            var first = await client.PostAsJsonAsync("/api/gebruikers/eerste", new { naam = "beheer", wachtwoord = "een-lang-wachtwoord" });
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Created));
            Assert.That((await client.GetAsync("/api/health")).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            var login = await client.PostAsJsonAsync("/api/aanmelden", new { naam = "beheer", wachtwoord = "een-lang-wachtwoord" });
            Assert.That(login.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That((await client.GetAsync("/api/health")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
            using var foreign = new HttpRequestMessage(HttpMethod.Post, "/api/gebruikers") { Content = JsonContent.Create(new { naam = "user", wachtwoord = "een-lang-wachtwoord", rol = "gebruiker" }) };
            foreign.Headers.Add("Origin", "https://evil.example");
            Assert.That((await client.SendAsync(foreign)).StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            var toegevoegd = await client.PostAsJsonAsync("/api/gebruikers", new { naam = "kijker", wachtwoord = "nog-een-lang-wachtwoord", rol = "gebruiker" });
            Assert.That(toegevoegd.StatusCode, Is.EqualTo(HttpStatusCode.Created));
            using var userClient = factory.CreateClient();
            Assert.That((await userClient.PostAsJsonAsync("/api/aanmelden", new { naam = "kijker", wachtwoord = "nog-een-lang-wachtwoord" })).StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That((await userClient.GetAsync("/api/gebruikers")).StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That((await userClient.GetAsync("/api/verbruik")).StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That((await userClient.GetAsync("/api/logboek")).StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That((await userClient.GetAsync("/api/spots")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        }
        finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); try { Directory.Delete(map, recursive: true); } catch (IOException) { } }
    }

    [Test]
    public async Task AlleGeregistreerdeApiRoutesZijnBeschermdNaEersteAccount()
    {
        var map = Directory.CreateTempSubdirectory("nzbstreamer-auth-routes-").FullName;
        try
        {
            await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
            { b.UseSetting("Data", map); b.UseSetting("SpotSyncMinuten", "0"); });
            using var client = factory.CreateClient();
            var setup = await client.PostAsJsonAsync("/api/gebruikers/eerste", new { naam = "beheer", wachtwoord = "een-lang-wachtwoord" });
            Assert.That(setup.StatusCode, Is.EqualTo(HttpStatusCode.Created));
            var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>();
            foreach (var endpoint in endpoints)
            {
                var template = endpoint.RoutePattern.RawText;
                if (template is null || !template.StartsWith("/api", StringComparison.Ordinal)) continue;
                var route = string.Join('/', template.Split('/').Select(segment =>
                {
                    if (!segment.StartsWith('{') || !segment.EndsWith('}')) return segment;
                    var parameter = segment[1..^1].TrimStart('*');
                    if (parameter.StartsWith("**", StringComparison.Ordinal)) parameter = parameter[2..];
                    var naam = parameter.Split(':', '?')[0];
                    return naam is "id" or "nzbId" or "messageId" or "nr" ? "1" : "sample";
                }));
                var methods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["GET"];
                foreach (var method in methods)
                {
                    using var request = new HttpRequestMessage(new HttpMethod(method), route);
                    if (method is "POST" or "PUT" or "PATCH") request.Content = new StringContent("{}");
                    var response = await client.SendAsync(request);
                    var isPublic = route == "/api/aanmelden/status" && method == "GET"
                        || route == "/api/aanmelden" && method == "POST"
                        || route == "/api/gebruikers/eerste" && method == "POST";
                    if (route == "/api/aanmelden/status" && method == "GET") Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"{method} {route}");
                    else if (isPublic) Assert.That(response.StatusCode, Is.Not.EqualTo(HttpStatusCode.Unauthorized), $"{method} {route}");
                    else Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), $"{method} {route}");
                }
            }
            Assert.That((await client.GetAsync("/api/plugin/sample/pad")).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }
        finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); try { Directory.Delete(map, recursive: true); } catch (IOException) { } }
    }

    [Test]
    public async Task VolledigeExportVersleuteltAccountsEnHersteltZe()
    {
        var bron = Directory.CreateTempSubdirectory("nzbstreamer-export-auth-a-").FullName;
        var doel = Directory.CreateTempSubdirectory("nzbstreamer-export-auth-b-").FullName;
        try
        {
            byte[] bestand;
            await using (var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => { b.UseSetting("Data", bron); b.UseSetting("SpotSyncMinuten", "0"); }))
            {
                using var client = factory.CreateClient();
                await client.PostAsJsonAsync("/api/gebruikers/eerste", new { naam = "beheer-privaat", wachtwoord = "een-lang-wachtwoord" });
                await client.PostAsJsonAsync("/api/aanmelden", new { naam = "beheer-privaat", wachtwoord = "een-lang-wachtwoord" });
                var response = await client.PostAsJsonAsync("/api/instellingen/export", new { wachtwoord = "export-wachtwoord" });
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                bestand = await response.Content.ReadAsByteArrayAsync();
            }
            Assert.That(System.Text.Encoding.Latin1.GetString(bestand), Does.Not.Contain("beheer-privaat"));
            await using (var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => { b.UseSetting("Data", doel); b.UseSetting("SpotSyncMinuten", "0"); }))
            {
                using var client = factory.CreateClient();
                var response = await client.PostAsJsonAsync("/api/instellingen/import", new { wachtwoord = "export-wachtwoord", bestand = Convert.ToBase64String(bestand) });
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), await response.Content.ReadAsStringAsync());
                var status = await client.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/aanmelden/status");
                Assert.That(status.GetProperty("accountsAan").GetBoolean(), Is.True);
                Assert.That((await client.PostAsJsonAsync("/api/aanmelden", new { naam = "beheer-privaat", wachtwoord = "een-lang-wachtwoord" })).StatusCode, Is.EqualTo(HttpStatusCode.OK));
            }
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            foreach (var map in new[] { bron, doel }) try { Directory.Delete(map, recursive: true); } catch (IOException) { }
        }
    }

    [Test]
    public void EersteAccount_Aanmelden_LaatsteBeheerderEnEigenWatchlist()
    {
        var map = Path.Combine(Path.GetTempPath(), "nzbstreamer-gebruikers-" + Guid.NewGuid().ToString("N"));
        try
        {
            var opslag = new GebruikersOpslag(map);
            var eerste = opslag.EersteGebruiker("beheer", "een-lang-wachtwoord", IPAddress.Loopback, null, ["<spot-a>"], new ReleaseVoorkeur());
            Assert.That(eerste.Gebruiker?.Rol, Is.EqualTo("beheerder"));
            Assert.That(opslag.AccountsAan, Is.True);
            Assert.That(opslag.BewaardeIds(eerste.Gebruiker!.Id), Is.EqualTo(["<spot-a>"]));
            Assert.That(opslag.VerwijderGebruiker(eerste.Gebruiker.Id), Is.Not.Null);

            var login = opslag.Aanmelden("beheer", "een-lang-wachtwoord", IPAddress.Loopback);
            Assert.That(login.Gebruiker?.Id, Is.EqualTo(eerste.Gebruiker.Id));
            Assert.That(login.Token, Is.Not.Null);
            Assert.That(opslag.Aanmelden("beheer", "verkeerd-wachtwoord", IPAddress.Loopback).Gebruiker, Is.Null);
            AanmeldResultaat laatste = default!;
            for (var poging = 0; poging < 5; poging++) laatste = opslag.Aanmelden("beheer", "verkeerd-wachtwoord", IPAddress.Parse("198.51.100.1"));
            Assert.That(laatste.WachttijdSeconden, Is.GreaterThan(0));
            Assert.That(opslag.VerifieerAanvraag(login.Token, null)?.Gebruiker.Id, Is.EqualTo(eerste.Gebruiker.Id));

            var user = opslag.VoegToe("kijker", "nog-een-lang-wachtwoord", "gebruiker").Gebruiker!;
            opslag.ZetBewaard(user.Id, "<spot-b>", true);
            Assert.That(opslag.BewaardeIds(user.Id), Is.EqualTo(["<spot-b>"]));
            Assert.That(opslag.BewaardeIds(eerste.Gebruiker.Id), Is.EqualTo(["<spot-a>"]));
            var sleutel = opslag.VervangBibliotheekSleutel(user.Id, "nzb-123");
            Assert.That(opslag.VerifieerAanvraag(null, sleutel.Sleutel)?.Scope, Is.EqualTo("bibliotheek:nzb-123"));
            Assert.That(opslag.TrekSleutelIn(user.Id, sleutel.Id), Is.True);
            Assert.That(opslag.VerifieerAanvraag(null, sleutel.Sleutel), Is.Null);
            var userLogin = opslag.Aanmelden("kijker", "nog-een-lang-wachtwoord", IPAddress.Loopback);
            Assert.That(opslag.WachtwoordWijzigen(user.Id, "nog-een-lang-wachtwoord", "vervangend-wachtwoord"), Is.True);
            Assert.That(opslag.VerifieerAanvraag(userLogin.Token, null), Is.Null);
        }
        finally { if (Directory.Exists(map)) Directory.Delete(map, recursive: true); }
    }

    [Test]
    public void Instelcode_IsVereistVoorExternEersteAccount()
    {
        var map = Path.Combine(Path.GetTempPath(), "nzbstreamer-gebruikers-" + Guid.NewGuid().ToString("N"));
        try
        {
            var opslag = new GebruikersOpslag(map);
            Assert.That(opslag.EersteGebruiker("beheer", "een-lang-wachtwoord", IPAddress.Parse("192.0.2.1"), null, [], new ReleaseVoorkeur()).Gebruiker, Is.Null);
            var code = File.ReadAllText(Path.Combine(map, "gebruikers-instelcode.txt")).Trim();
            Assert.That(opslag.EersteGebruiker("beheer", "een-lang-wachtwoord", IPAddress.Parse("192.0.2.1"), code, [], new ReleaseVoorkeur()).Gebruiker, Is.Not.Null);
            Assert.That(File.Exists(Path.Combine(map, "gebruikers-instelcode.txt")), Is.False);
        }
        finally { if (Directory.Exists(map)) Directory.Delete(map, recursive: true); }
    }

    [Test]
    public void ModusEenGebruiker_BewaartAccountsEnIsPersistent()
    {
        var map = Path.Combine(Path.GetTempPath(), "nzbstreamer-modus-" + Guid.NewGuid().ToString("N"));
        try
        {
            var opslag = new GebruikersOpslag(map);
            var admin = opslag.EersteGebruiker("beheer", "een-lang-wachtwoord", IPAddress.Loopback, null, [], new ReleaseVoorkeur()).Gebruiker!;
            opslag.VoegToe("kijker", "nog-een-lang-wachtwoord", "gebruiker");
            opslag.ZetAccountsAan(false);

            var opnieuw = new GebruikersOpslag(map);
            Assert.Multiple(() =>
            {
                Assert.That(opnieuw.AccountsAan, Is.False);
                Assert.That(opnieuw.LijstGebruikers(), Has.Count.EqualTo(2));
                Assert.That(opnieuw.Aanmelden("beheer", "een-lang-wachtwoord", IPAddress.Loopback).Gebruiker?.Id, Is.EqualTo(admin.Id));
            });
            opnieuw.ZetAccountsAan(true);
            Assert.That(new GebruikersOpslag(map).AccountsAan, Is.True);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(map)) Directory.Delete(map, true);
        }
    }

    [Test]
    public void AccountgegevensKunnenAlleenAlsVersleuteldeExportInhoudWordenOvergedragen()
    {
        var bron = Path.Combine(Path.GetTempPath(), "nzbstreamer-export-bron-" + Guid.NewGuid().ToString("N"));
        var doel = Path.Combine(Path.GetTempPath(), "nzbstreamer-export-doel-" + Guid.NewGuid().ToString("N"));
        try
        {
            var origineel = new GebruikersOpslag(bron);
            var admin = origineel.EersteGebruiker("beheer", "een-lang-wachtwoord", IPAddress.Loopback, null, ["<spot-x>"], new ReleaseVoorkeur()).Gebruiker!;
            origineel.VoegToe("kijker", "nog-een-lang-wachtwoord", "gebruiker");
            var bestanddeel = origineel.ExporteerAccounts();
            Assert.That(bestanddeel, Is.Not.Null);

            var herstel = new GebruikersOpslag(doel);
            herstel.ImporteerAccounts(bestanddeel);
            Assert.That(herstel.LijstGebruikers().Count, Is.EqualTo(2));
            Assert.That(herstel.BewaardeIds(admin.Id), Is.EqualTo(["<spot-x>"]));
            Assert.That(herstel.Aanmelden("beheer", "een-lang-wachtwoord", IPAddress.Loopback).Gebruiker?.Rol, Is.EqualTo("beheerder"));
        }
        finally
        {
            foreach (var map in new[] { bron, doel }) if (Directory.Exists(map)) Directory.Delete(map, recursive: true);
        }
    }
}
