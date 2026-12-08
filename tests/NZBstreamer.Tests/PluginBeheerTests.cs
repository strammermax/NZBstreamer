using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace NZBstreamer.Tests;

/// <summary>3.1 eind-tot-eind: de kern start de voorbeeldplugin, stuurt door, en de plugin leest zijn instellingen met zijn token.</summary>
public class PluginBeheerTests
{
    private static string VoorbeeldUitvoer()
    {
        // tests/NZBstreamer.Tests/bin/<Config>/net10.0 → src/Plugins/Voorbeeld/bin/<Config>/net10.0
        var hier = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
        var config = hier.Parent!.Name;
        var root = hier;
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "NZBstreamer.slnx"))) root = root.Parent!;
        var baseOutput = hier.Parent.Parent!.Name == "bin" ? "" : hier.Parent.Parent.Name;
        return Path.Combine(root!.FullName, "src", "Plugins", "Voorbeeld", "bin", baseOutput, config, hier.Name);
    }

    [Test]
    public async Task Voorbeeldplugin_StartDoorsturenInstellingen()
    {
        var data = Directory.CreateTempSubdirectory("plugin-e2e").FullName;
        try
        {
            var bron = VoorbeeldUitvoer();
            Assert.That(File.Exists(Path.Combine(bron, "plugin.json")), Is.True, bron);
            var doel = Path.Combine(data, "plugins", "voorbeeld");
            Directory.CreateDirectory(doel);
            foreach (var f in Directory.GetFiles(bron).Where(p => !Path.GetFileName(p).Equals("voorbeeld.exe", StringComparison.OrdinalIgnoreCase))) File.Copy(f, Path.Combine(doel, Path.GetFileName(f)));

            await using var basis = new WebApplicationFactory<Program>().WithWebHostBuilder(b => { b.UseSetting("Data", data); b.UseSetting("SpotSyncMinuten", "0"); });
            int poort;
            using (var t = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0)) { t.Start(); poort = ((IPEndPoint)t.LocalEndpoint).Port; }
            await using var fabriek = basis.WithWebHostBuilder(b => b.UseSetting("urls", $"http://127.0.0.1:{poort}"));
            fabriek.UseKestrel(poort);
            fabriek.ClientOptions.BaseAddress = new Uri($"http://127.0.0.1:{poort}");
            fabriek.StartServer();
            using var client = fabriek.CreateClient();

            Assert.That((await client.PutAsJsonAsync("/api/plugins/voorbeeld/instellingen", new { naam = "Loes", uitroepen = 3 })).StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

            // Wachten tot de plugin draait (eerste start van een .NET-programma kan even duren).
            JsonElement status = default;
            for (var i = 0; i < 60; i++)
            {
                status = (await client.GetFromJsonAsync<JsonElement>("/api/plugins/status"))[0];
                if (status.GetProperty("draait").GetBoolean()) break;
                await Task.Delay(500);
            }
            Assert.That(status.GetProperty("draait").GetBoolean(), Is.True, status.ToString());

            Assert.That(await client.GetStringAsync("/api/plugin/voorbeeld/hallo"), Is.EqualTo("Hallo Loes!!!"));
            Assert.That((await client.GetAsync("/api/plugin/bestaatniet/hallo")).StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));

            // Kern-API zonder of met fout token: geweigerd.
            Assert.That((await client.GetAsync("/api/kern/instellingen")).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            using var vraag = new HttpRequestMessage(HttpMethod.Get, "/api/kern/instellingen");
            vraag.Headers.Add("X-Plugin-Token", "fout");
            Assert.That((await client.SendAsync(vraag)).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            for (var i = 0; i < 10; i++) { try { Directory.Delete(data, true); break; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { await Task.Delay(300); } }
        }
    }
}
