using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace NZBstreamer.Tests;

/// <summary>4.3: de server levert de gebouwde webclient (wwwroot) mee, met index.html voor client-routes.</summary>
public class WebclientTests
{
    [Test]
    public async Task ServeertWebclientEnValtTerugOpIndex()
    {
        var data = Directory.CreateTempSubdirectory("wc-data").FullName;
        var web = Directory.CreateTempSubdirectory("wc-web").FullName;
        try
        {
            File.WriteAllText(Path.Combine(web, "index.html"), "<!doctype html><title>NZBstreamer</title>");
            Directory.CreateDirectory(Path.Combine(web, "assets"));
            File.WriteAllText(Path.Combine(web, "assets", "app.js"), "console.log(1)");
            await using var fabriek = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
            { b.UseSetting("Data", data); b.UseSetting("Web", web); b.UseSetting("SpotSyncMinuten", "0"); });
            using var client = fabriek.CreateClient();

            Assert.That(await client.GetStringAsync("/"), Does.Contain("<title>NZBstreamer"));
            Assert.That(await client.GetStringAsync("/assets/app.js"), Is.EqualTo("console.log(1)"));
            var route = await client.GetAsync("/speler/abc");
            Assert.That(route.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(await route.Content.ReadAsStringAsync(), Does.Contain("<title>NZBstreamer"));
            Assert.That((await client.GetAsync("/api/bestaatniet")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(await client.GetStringAsync("/api/health"), Does.Contain("ok"));
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            foreach (var d in new[] { data, web }) try { Directory.Delete(d, true); } catch (IOException) { }
        }
    }
}
