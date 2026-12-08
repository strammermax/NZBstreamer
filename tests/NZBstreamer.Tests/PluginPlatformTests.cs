using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using NZBstreamer.Core.Streamen;
using NZBstreamer.Core.Spotnet;
using NZBstreamer.Server;

namespace NZBstreamer.Tests;

public sealed class PluginPlatformTests
{
    private static string HarnessOutput()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
        var root = dir;
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "NZBstreamer.slnx"))) root = root.Parent!;
        var outputRoot = Path.Combine(root!.FullName, "tests", "PluginHarness", "bin");
        var extra = dir.Parent!.Parent!.Name == "bin" ? "" : dir.Parent.Parent.Name;
        var kandidaat = Path.Combine(outputRoot, extra, "Debug", dir.Name);
        return Directory.Exists(kandidaat) ? kandidaat : Path.Combine(outputRoot, extra, dir.Parent.Name, dir.Name);
    }

    private static void MaakPlugin(string data, bool acties = false, bool gebruikersRoutes = false)
    {
        var map = Path.Combine(data, "plugins", "probe");
        Directory.CreateDirectory(map);
        foreach (var f in Directory.GetFiles(HarnessOutput())) File.Copy(f, Path.Combine(map, Path.GetFileName(f)), true);
        var exe = OperatingSystem.IsWindows() ? "PluginHarness.exe" : "PluginHarness";
        var actiesJson = acties ? "\"acties\":[{\"id\":\"gebruiker\",\"label\":\"Gebruiker\",\"icoon\":\"zap\",\"bij\":\"spot\",\"rol\":\"gebruiker\"},{\"id\":\"beheerder\",\"label\":\"Beheerder\",\"icoon\":\"zap\",\"bij\":\"nzb\",\"rol\":\"beheerder\"}]," : "";
        var gebruikersJson = gebruikersRoutes ? "\"gebruikersRoutes\":[{\"methode\":\"GET\",\"pad\":\"/identiteit\"}]," : "";
        File.WriteAllText(Path.Combine(map, "plugin.json"), $"{{\"id\":\"probe\",\"naam\":\"Probe\",\"versie\":\"1\",\"programma\":\"{exe}\",\"gebeurtenissen\":[\"spots-nieuw\"],{gebruikersJson}{actiesJson}\"instellingen\":[]}}");
    }

    private static async Task<(WebApplicationFactory<Program> Factory, HttpClient Client, string Token)> StartAsync(string data, bool accounts = false, bool acties = false, bool gebruikersRoutes = false)
    {
        MaakPlugin(data, acties, gebruikersRoutes);
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => { b.UseSetting("Data", data); b.UseSetting("SpotSyncMinuten", "0"); });
        var client = factory.CreateClient();
        if (accounts)
        {
            Assert.That((await client.PostAsJsonAsync("/api/gebruikers/eerste", new { naam = "beheer", wachtwoord = "een-lang-wachtwoord" })).StatusCode, Is.EqualTo(HttpStatusCode.Created));
            Assert.That((await client.PostAsJsonAsync("/api/aanmelden", new { naam = "beheer", wachtwoord = "een-lang-wachtwoord" })).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        }
        for (var i = 0; i < 80; i++)
        {
            try
            {
                var tokenPad = Path.Combine(data, "plugin-data", "probe", "token-test.txt");
                using var health = await client.GetAsync("/api/plugin/probe/health");
                if (health.StatusCode == HttpStatusCode.OK && File.Exists(tokenPad))
                {
                    return (factory, client, await File.ReadAllTextAsync(tokenPad));
                }
            }
            catch (HttpRequestException) { }
            await Task.Delay(100);
        }
        client.Dispose(); await factory.DisposeAsync();
        throw new AssertionException("Testplugin startte niet.");
    }

    private static async Task OpruimenAsync(string data, HttpClient client, WebApplicationFactory<Program> factory)
    {
        client.Dispose(); await factory.DisposeAsync(); Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        for (var i = 0; i < 20; i++)
        {
            try { if (Directory.Exists(data)) Directory.Delete(data, true); return; }
            catch (IOException) { await Task.Delay(100); }
            catch (UnauthorizedAccessException) { await Task.Delay(100); }
        }
    }

    private static async Task<HttpResponseMessage> KernAsync(HttpClient client, string path, string? token = null, bool post = false)
    {
        using var request = new HttpRequestMessage(post ? HttpMethod.Post : HttpMethod.Get, path);
        if (post) request.Content = JsonContent.Create(new { });
        if (token is not null) request.Headers.Add("X-Plugin-Token", token);
        return await client.SendAsync(request);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task KernRoutesVereisenEigenToken(bool accounts)
    {
        var data = Directory.CreateTempSubdirectory("plugin-kern-api-").FullName;
        var (factory, client, token) = await StartAsync(data, accounts);
        try
        {
            (string Pad, bool Post)[] routes =
            [
                ("/api/kern/instellingen", false), ("/api/kern/spots", false), ("/api/kern/spots/beste?groep=x", false),
                ("/api/kern/tmdb/film/123", false),
                ("/api/kern/spots/missing@spot.net", false), ("/api/kern/spots/missing@spot.net/nzb", true),
                ("/api/kern/nzb/0000000000000000/bestand", false), ("/api/kern/nzb/0000000000000000/streamadres", true)
            ];
            foreach (var (path, post) in routes)
            {
                using var zonder = await KernAsync(client, path, post: post);
                Assert.That(zonder.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), path + " zonder token");
                using var fout = await KernAsync(client, path, "ongeldig", post);
                Assert.That(fout.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), path + " fout token");
                using var geldig = await KernAsync(client, path, token, post);
                Assert.That(geldig.StatusCode, Is.Not.EqualTo(HttpStatusCode.Unauthorized), path + " geldig token");
            }
            var index = factory.Services.GetRequiredService<SpotIndex>();
            var nu = DateTimeOffset.UtcNow;
            await index.BewaarAsync("free.pt", 1,
            [
                new SpotKop("nieuw1@spot.net", "Nieuw 1", "", "p", 1, [], 1, nu.AddMinutes(-2), 1, true, null),
                new SpotKop("nieuw2@spot.net", "Nieuw 2", "", "p", 1, [], 1, nu.AddMinutes(-1), 1, true, null),
                new SpotKop("oud@spot.net", "Oud", "", "p", 1, [], 1, nu.AddDays(-2), 1, true, null)
            ], []);
            var sinds = Uri.EscapeDataString(nu.AddHours(-1).ToString("O"));
            using var zoek = await KernAsync(client, $"/api/kern/spots?sinds={sinds}&perPagina=1", token);
            var lijst = await zoek.Content.ReadFromJsonAsync<JsonElement>();
            Assert.That(lijst.GetProperty("totaal").GetInt32(), Is.EqualTo(2), "de datumfilter geldt vóór de telling en paginering");
        }
        finally { await OpruimenAsync(data, client, factory); }
    }

    [Test]
    public async Task GebruikerMagGebruikerActieMaarGeenBeheerderActie()
    {
        var data = Directory.CreateTempSubdirectory("plugin-acties-rollen-").FullName;
        var (factory, admin, _) = await StartAsync(data, accounts: true, acties: true);
        try
        {
            var maak = await admin.PostAsJsonAsync("/api/gebruikers", new { naam = "kijker", wachtwoord = "nog-een-lang-wachtwoord", rol = "gebruiker" });
            Assert.That(maak.StatusCode, Is.EqualTo(HttpStatusCode.Created));
            using var user = factory.CreateClient();
            Assert.That((await user.PostAsJsonAsync("/api/aanmelden", new { naam = "kijker", wachtwoord = "nog-een-lang-wachtwoord" })).StatusCode, Is.EqualTo(HttpStatusCode.OK));
            var acties = await user.GetFromJsonAsync<JsonElement[]>("/api/plugins/acties");
            Assert.That(acties!.Select(a => a.GetProperty("id").GetString()), Is.EquivalentTo(["gebruiker"]));
            using var toegestaan = await user.PostAsJsonAsync("/api/plugins/acties/probe/gebruiker", new { messageId = "x@spot.net" });
            using var geweigerd = await user.PostAsJsonAsync("/api/plugins/acties/probe/beheerder", new { nzbId = "0000000000000000" });
            Assert.That(toegestaan.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(geweigerd.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That((await user.GetAsync("/api/plugin/probe/wachtrij")).StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        }
        finally { await OpruimenAsync(data, admin, factory); }
    }

    [Test]
    public async Task MeldingenZijnPrivaatEnPluginRouteKrijgtAlleenSessieIdentiteit()
    {
        var data = Directory.CreateTempSubdirectory("plugin-gebruikersroutes-").FullName;
        var (factory, admin, _) = await StartAsync(data, accounts: true, gebruikersRoutes: true);
        try
        {
            var users=factory.Services.GetRequiredService<GebruikersOpslag>();
            var beheerder=users.LijstGebruikers().Single();
            Assert.That((await admin.PostAsJsonAsync("/api/gebruikers",new {naam="kijker",wachtwoord="nog-een-lang-wachtwoord",rol="gebruiker"})).StatusCode,Is.EqualTo(HttpStatusCode.Created));
            var gebruiker=users.LijstGebruikers().Single(u=>u.Naam=="kijker");
            var meldingen=factory.Services.GetRequiredService<MeldingenOpslag>();
            meldingen.VoegToe(new(beheerder.Id,"server","Beheerdersmelding","privé voor beheer"));
            meldingen.VoegToe(new(gebruiker.Id,"download","Eigen melding","klaar"));
            using var client=factory.CreateClient();
            Assert.That((await client.PostAsJsonAsync("/api/aanmelden",new {naam="kijker",wachtwoord="nog-een-lang-wachtwoord"})).StatusCode,Is.EqualTo(HttpStatusCode.OK));
            var own=await client.GetFromJsonAsync<JsonElement>("/api/meldingen");
            Assert.That(own.GetProperty("ongelezen").GetInt32(),Is.EqualTo(1));
            Assert.That(own.GetProperty("meldingen").GetArrayLength(),Is.EqualTo(1));
            using var markRead=await client.PutAsJsonAsync("/api/meldingen/gelezen",new {ids=own.GetProperty("meldingen").EnumerateArray().Select(m=>m.GetProperty("id").GetInt64()).ToArray(),gelezen=true});
            Assert.That(markRead.StatusCode,Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That((await client.GetFromJsonAsync<JsonElement>("/api/meldingen")).GetProperty("ongelezen").GetInt32(),Is.Zero);
            using var markUnread=await client.PutAsJsonAsync("/api/meldingen/gelezen",new {ids=own.GetProperty("meldingen").EnumerateArray().Select(m=>m.GetProperty("id").GetInt64()).ToArray(),gelezen=false});
            Assert.That(markUnread.StatusCode,Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That((await client.GetFromJsonAsync<JsonElement>("/api/meldingen")).GetProperty("ongelezen").GetInt32(),Is.EqualTo(1));
            using var forbidden=await client.GetAsync("/api/plugin/probe/health");
            Assert.That(forbidden.StatusCode,Is.EqualTo(HttpStatusCode.Forbidden));
            using var request=new HttpRequestMessage(HttpMethod.Get,"/api/plugin/probe/identiteit");
            request.Headers.Add("X-NZB-Gebruiker-Id","999999");
            using var identity=await client.SendAsync(request);
            Assert.That(identity.StatusCode,Is.EqualTo(HttpStatusCode.OK));
            var forwarded=await identity.Content.ReadFromJsonAsync<JsonElement>();
            Assert.That(forwarded.GetProperty("gebruikerId").GetString(),Is.EqualTo(gebruiker.Id.ToString()));
            meldingen.VoegToe(new(gebruiker.Id,"wens","Wens","gevonden",Oorzaak:"een"));
            meldingen.VoegToe(new(gebruiker.Id,"wens","Wens","gevonden",Oorzaak:"een"));
            Assert.That((await client.GetFromJsonAsync<JsonElement>("/api/meldingen")).GetProperty("ongelezen").GetInt32(),Is.EqualTo(2),"dezelfde oorzaak wordt niet dubbel opgeslagen");
        }
        finally { await OpruimenAsync(data,admin,factory); }
    }

    [Test]
    public async Task TrageGebeurtenisBlokkeertOphaalrondeNiet()
    {
        var data = Directory.CreateTempSubdirectory("plugin-event-traag-").FullName;
        var (factory, client, _) = await StartAsync(data);
        try
        {
            var beheer = factory.Services.GetRequiredService<NZBstreamer.Core.Plugins.PluginBeheer>();
            var timer = Stopwatch.StartNew();
            await beheer.MeldGebeurtenisAsync("spots-nieuw", 1);
            Assert.That(File.Exists(Path.Combine(data, "plugin-data", "probe", "event-ontvangen.txt")), Is.True);
            Assert.That(timer.Elapsed, Is.LessThan(TimeSpan.FromSeconds(4)));
        }
        finally { await OpruimenAsync(data, client, factory); }
    }

    [Test]
    public async Task StreamadresMaaktScopedSleutelZonderOudeInTeTrekken()
    {
        var data = Directory.CreateTempSubdirectory("plugin-streamadres-").FullName;
        var (factory, client, pluginToken) = await StartAsync(data, accounts: true);
        try
        {
            var users = factory.Services.GetRequiredService<GebruikersOpslag>();
            var beheerder = users.LijstGebruikers().Single();
            var nzbs = factory.Services.GetRequiredService<NzbOpslag>();
            const string sample = "<?xml version=\"1.0\"?><nzb xmlns=\"http://www.newzbin.com/DTD/2003/nzb\"><file poster=\"x\" date=\"1\" subject=\"x\"><groups><group>alt.test</group></groups><segments><segment bytes=\"1\" number=\"1\">a@b</segment></segments></file></nzb>";
            var (eerste, _) = nzbs.Bewaar(System.Text.Encoding.UTF8.GetBytes(sample));
            var (tweede, _) = nzbs.Bewaar(System.Text.Encoding.UTF8.GetBytes(sample.Replace("a@b", "c@d")));
            var oud = users.NieuweApiSleutel(beheerder.Id, "bestaand", "bibliotheek:" + eerste);
            using var antwoord = await KernAsync(client, $"/api/kern/nzb/{eerste}/streamadres", pluginToken, post: true);
            Assert.That(antwoord.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            var url = (await antwoord.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("url").GetString()!;
            var nieuwe = Uri.UnescapeDataString(url.Split("sleutel=", StringSplitOptions.RemoveEmptyEntries)[1]);
            using var zonderCookies = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
            using var oudGoed = await zonderCookies.GetAsync($"/api/stream/{eerste}?sleutel={Uri.EscapeDataString(oud.Sleutel)}");
            using var nieuwGoed = await zonderCookies.GetAsync($"/api/stream/{eerste}?sleutel={Uri.EscapeDataString(nieuwe)}");
            using var ondertitelsGoed = await zonderCookies.GetAsync($"/api/stream/{eerste}/ondertitels?sleutel={Uri.EscapeDataString(nieuwe)}");
            using var verkeerd = await zonderCookies.GetAsync($"/api/stream/{tweede}?sleutel={Uri.EscapeDataString(nieuwe)}");
            Assert.That(oudGoed.StatusCode, Is.Not.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(nieuwGoed.StatusCode, Is.Not.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(ondertitelsGoed.StatusCode, Is.EqualTo(HttpStatusCode.OK), await ondertitelsGoed.Content.ReadAsStringAsync());
            Assert.That(verkeerd.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            using var revoke = new HttpRequestMessage(HttpMethod.Delete, $"/api/kern/nzb/{eerste}/streamadres");
            revoke.Headers.Add("X-Plugin-Token", pluginToken);
            using var revoked = await client.SendAsync(revoke);
            Assert.That(revoked.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            using var nieuwIngetrokken = await zonderCookies.GetAsync($"/api/stream/{eerste}?sleutel={Uri.EscapeDataString(nieuwe)}");
            using var ondertitelIngetrokken = await zonderCookies.GetAsync($"/api/stream/{eerste}/ondertitels?sleutel={Uri.EscapeDataString(nieuwe)}");
            using var oudBlijftWerken = await zonderCookies.GetAsync($"/api/stream/{eerste}?sleutel={Uri.EscapeDataString(oud.Sleutel)}");
            Assert.That(nieuwIngetrokken.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(ondertitelIngetrokken.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(oudBlijftWerken.StatusCode, Is.Not.EqualTo(HttpStatusCode.Unauthorized));
        }
        finally { await OpruimenAsync(data, client, factory); }
    }
}
