using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using NZBstreamer.Core.Instellingen;
using NZBstreamer.Core.Plugins;
using NZBstreamer.Server;

namespace NZBstreamer.Tests;

public sealed class SabnzbdPluginTests
{
    private sealed record SabAanvraag(string Mode, string NaamActie, string Sleutel, string Categorie, string Bestand, int Bytes);

    private static string RepoRoot()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "NZBstreamer.slnx"))) d = d.Parent;
        return d!.FullName;
    }

    private static string PluginExecutable()
    {
        var output = Path.Combine(RepoRoot(), "src", "Plugins", "Sabnzbd", "bin");
        var naam = OperatingSystem.IsWindows() ? "sabnzbd.exe" : "sabnzbd";
        return Directory.GetFiles(output, naam, SearchOption.AllDirectories).OrderByDescending(File.GetLastWriteTimeUtc).First();
    }

    private static async Task<(WebApplication App, string Url)> StartApiAsync(Action<WebApplication> routes)
    {
        var b = WebApplication.CreateSlimBuilder(); b.WebHost.UseUrls("http://127.0.0.1:0");
        var app = b.Build(); routes(app); await app.StartAsync();
        return (app, app.Urls.Single());
    }

    [Test]
    public async Task ActiesVanafSpotEnNzb_EnSleutelfoutenZijnVeilig()
    {
        const string apiSleutel = "geheim-die-nooit-mag-lekken";
        var instellingen = new Dictionary<string, string> { ["url"] = "", ["apiSleutel"] = apiSleutel, ["categorie"] = "films" };
        var nzbBytes = "nzb-inhoud"u8.ToArray();
        var sabAanvragen = new ConcurrentQueue<SabAanvraag>();
        var (sab, sabUrl) = await StartApiAsync(app => app.MapMethods("/api", ["GET", "POST"], async (HttpContext ctx) =>
        {
            var mode = ctx.Request.Query["mode"].ToString();
            if (ctx.Request.Query["apikey"] != apiSleutel) return Results.Unauthorized();
            if (mode == "queue" && string.IsNullOrEmpty(ctx.Request.Query["name"])) return Results.Text("""{"queue":{"status":"Idle","speed":"0","size":"0","sizeleft":"0","slots":[]}}""", "application/json");
            IFormFile? file = null;
            if (mode == "addfile") file = (await ctx.Request.ReadFormAsync()).Files.FirstOrDefault();
            sabAanvragen.Enqueue(new(mode, ctx.Request.Query["name"].ToString(), ctx.Request.Query["apikey"].ToString(), ctx.Request.Query["cat"].ToString(), file?.FileName ?? "", (int)(file?.Length ?? 0)));
            return Results.Text("""{"status":true,"nzo_ids":["SAB_1"]}""", "application/json");
        }));
        instellingen["url"] = sabUrl;
        var (kern, kernUrl) = await StartApiAsync(app =>
        {
            app.MapGet("/api/kern/instellingen", (HttpRequest r) => r.Headers["X-Plugin-Token"] == "kern-test-token" ? Results.Json(instellingen) : Results.Unauthorized());
            app.MapPost("/api/kern/spots/{messageId}/nzb", (string messageId, HttpRequest r) => r.Headers["X-Plugin-Token"] == "kern-test-token" ? Results.Json(new { id = "nzb-spot", naam = "Film.2024.mkv" }) : Results.Unauthorized());
            app.MapGet("/api/kern/nzb/{id}/bestand", (string id, HttpRequest r) => r.Headers["X-Plugin-Token"] == "kern-test-token" ? Results.File(nzbBytes, "application/x-nzb") : Results.Unauthorized());
        });
        var data = Directory.CreateTempSubdirectory("sabnzbd-plugin-").FullName;
        var port = Port();
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo(PluginExecutable())
            {
                UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
                Environment = { ["NZBSTREAMER_PLUGIN"] = "sabnzbd", ["NZBSTREAMER_POORT"] = port.ToString(), ["NZBSTREAMER_URL"] = kernUrl, ["NZBSTREAMER_TOKEN"] = "kern-test-token", ["NZBSTREAMER_DATA"] = data }
            }
        };
        process.Start();
        var stdout = process.StandardOutput.ReadToEndAsync(); var stderr = process.StandardError.ReadToEndAsync();
        try
        {
            using var client = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };
            for (var n = 0; n < 100; n++)
            {
                try { if ((await client.GetAsync("/health")).StatusCode == HttpStatusCode.OK) break; }
                catch (HttpRequestException) { }
                await Task.Delay(100);
            }
            using var health = await client.GetAsync("/health"); Assert.That(health.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            using var spot = await client.PostAsJsonAsync("/actie/stuur", new { messageId = "spot@news" });
            using var nzb = await client.PostAsJsonAsync("/actie/stuur-nzb", new { nzbId = "0123456789abcdef" });
            Assert.Multiple(() =>
            {
                Assert.That(spot.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(spot.Content.ReadAsStringAsync().GetAwaiter().GetResult(), Does.Contain("Verzonden naar SABnzbd: Film.2024.nzb"));
                Assert.That(nzb.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(sabAanvragen.Select(x => x.Bestand).ToArray(), Is.EqualTo(new[] { "Film.2024.nzb", "0123456789abcdef.nzb" }));
                Assert.That(sabAanvragen.All(x => x.Sleutel == apiSleutel && x.Categorie == "films" && x.Bytes == nzbBytes.Length), Is.True);
            });
            using var wachtrij = await client.GetAsync("/wachtrij");
            using var pauze = await client.PostAsync("/wachtrij/pause", null);
            using var hervat = await client.PostAsync("/wachtrij/resume", null);
            using var verwijder = await client.DeleteAsync("/wachtrij/SAB_1");
            using var test = await client.PostAsync("/test", null);
            Assert.Multiple(() =>
            {
                Assert.That(wachtrij.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(pauze.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
                Assert.That(hervat.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
                Assert.That(verwijder.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
                Assert.That(test.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(sabAanvragen.Select(x => x.Mode), Does.Contain("pause").And.Contain("resume"));
                Assert.That(sabAanvragen.Select(x => x.NaamActie), Does.Contain("delete"));
            });

            instellingen["url"] = "this is not an address";
            using var adresFout = await client.PostAsJsonAsync("/actie/stuur-nzb", new { nzbId = "0123456789abcdef" });
            Assert.That(await adresFout.Content.ReadAsStringAsync(), Does.Not.Contain(apiSleutel));

            instellingen["url"] = sabUrl; instellingen["apiSleutel"] = "verkeerde-sleutel-geheim";
            using var sleutelFout = await client.PostAsJsonAsync("/actie/stuur-nzb", new { nzbId = "0123456789abcdef" });
            var melding = await sleutelFout.Content.ReadAsStringAsync();
            Assert.That(sleutelFout.StatusCode, Is.EqualTo(HttpStatusCode.BadGateway));
            Assert.That(melding, Does.Not.Contain("verkeerde-sleutel-geheim").And.Not.Contain(apiSleutel));
            process.Kill(true); await process.WaitForExitAsync();
            Assert.That((await stdout) + await stderr, Does.Not.Contain("verkeerde-sleutel-geheim").And.Not.Contain(apiSleutel));
        }
        finally
        {
            if (!process.HasExited) { process.Kill(true); await process.WaitForExitAsync(); }
            await sab.DisposeAsync(); await kern.DisposeAsync();
            for (var i = 0; i < 10; i++) try { Directory.Delete(data, true); break; } catch (IOException) { await Task.Delay(100); }
        }
    }

    [Test]
    public async Task InstallerenNeemtOudeInstellingenEenmaalOver()
    {
        var data = Directory.CreateTempSubdirectory("sabnzbd-migratie-").FullName;
        try
        {
            var opslag = new InstellingenOpslag(data);
            opslag.Bewaar(new Instellingen(new VerbindingInstellingen(), Sabnzbd: new SabnzbdInstellingen("http://sab.local:8080")), new Geheimen(SabnzbdApiSleutel: "oude-geheime-sleutel"));
            await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => { b.UseSetting("Data", data); b.UseSetting("PluginsStarten", "false"); b.UseSetting("SpotSyncMinuten", "0"); });
            using var client = factory.CreateClient();
            using var response = await Install(client, "1.0.0"); Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            var manifest = PluginCatalogus.Lees(Path.Combine(data, "plugins")).Plugins.Single();
            var settings = factory.Services.GetRequiredService<PluginInstellingen>();
            var overgenomen = settings.VoorPlugin(manifest);
            Assert.That(overgenomen["url"].GetString(), Is.EqualTo("http://sab.local:8080"));
            Assert.That(overgenomen["apiSleutel"].GetString(), Is.EqualTo("oude-geheime-sleutel"));

            var gewijzigd = JsonDocument.Parse("""{"url":"http://nieuw.local","apiSleutel":"eigen-sleutel","categorie":"tv"}""").RootElement;
            settings.Bewaar(manifest, gewijzigd.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone()));
            opslag.Bewaar(opslag.LeesInstellingen() with { Sabnzbd = new SabnzbdInstellingen("http://later.local") }, opslag.LeesGeheimen() with { SabnzbdApiSleutel = "later-geheim" });
            using var upgrade = await Install(client, "1.1.0"); Assert.That(upgrade.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            var naUpgrade = settings.VoorPlugin(PluginCatalogus.Lees(Path.Combine(data, "plugins")).Plugins.Single());
            Assert.That(naUpgrade["url"].GetString(), Is.EqualTo("http://nieuw.local"));
            Assert.That(naUpgrade["apiSleutel"].GetString(), Is.EqualTo("eigen-sleutel"));
        }
        finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); try { Directory.Delete(data, true); } catch (IOException) { } }
    }

    private static async Task<HttpResponseMessage> Install(HttpClient client, string version)
    {
        using var zip = new MemoryStream();
        using (var a = new ZipArchive(zip, ZipArchiveMode.Create, true))
        {
            var json = a.CreateEntry("plugin.json");
            await using (var w = new StreamWriter(json.Open())) await w.WriteAsync($"{{\"id\":\"sabnzbd\",\"naam\":\"SABnzbd\",\"versie\":\"{version}\",\"programma\":\"sabnzbd.exe\",\"instellingen\":[{{\"sleutel\":\"url\",\"soort\":\"tekst\",\"label\":\"Adres\"}},{{\"sleutel\":\"apiSleutel\",\"soort\":\"geheim\",\"label\":\"Sleutel\"}},{{\"sleutel\":\"categorie\",\"soort\":\"tekst\",\"label\":\"Categorie\"}}]}}");
            a.CreateEntry("sabnzbd.exe");
        }
        zip.Position = 0;
        using var body = new StreamContent(zip); body.Headers.ContentType = new("application/zip");
        return await client.PostAsync("/api/plugins", body);
    }

    private static int Port()
    {
        using var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0); listener.Start(); return ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
    }
}
