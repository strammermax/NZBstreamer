extern alias trailer;
using TrailerSelectie = trailer::TrailerSelectie;
using TrailerInfo = trailer::TrailerInfo;
using NZBstreamer.Core.Metadata;
using System.Net;
using System.Text;
using System.Diagnostics;
using System.Text.Json;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace NZBstreamer.Tests;

public sealed class TrailerTests
{
    [Test]
    public void SlaatGezieneOngeldigeEnDubbeleTrailersOverEnBeperktTotDrie()
    {
        var gezien = new HashSet<string>(["al-gezien"]);
        var kandidaten = new[]
        {
            new TrailerInfo("al-gezien", "Oud", "Nu"),
            new TrailerInfo("ééé", "Ongeldig", "Nu"),
            new TrailerInfo("abc123", "Een", "Nu"),
            new TrailerInfo("abc123", "Dubbel", "Nu"),
            new TrailerInfo("def456", "Twee", "Binnenkort"),
            new TrailerInfo("ghi789", "Drie", "Binnenkort"),
            new TrailerInfo("jkl012", "Vier", "Binnenkort")
        };

        Assert.That(TrailerSelectie.Kies(kandidaten, gezien).Select(x => x.Titel), Is.EqualTo(["Een", "Twee", "Drie"]));
    }

    [Test]
    public void HerkentOndersteundeVideobestandenUitEenNzb()
    {
        Assert.That(TrailerSelectie.IsVideo("Film (2024).mkv"), Is.True);
        Assert.That(TrailerSelectie.IsVideo("Film.mp4"), Is.True);
        Assert.That(TrailerSelectie.IsVideo("subs.srt"), Is.False);
    }

    [Test]
    public void SorteertEerstOpGenreDanPopulariteitEnSlaatDeHuidigeFilmOver()
    {
        var kandidaten = new[]
        {
            new BioscoopKandidaat(1, "Populair", "Nu", 100, [9]),
            new BioscoopKandidaat(2, "Zelfde genre", "Binnenkort", 1, [4]),
            new BioscoopKandidaat(3, "Huidige film", "Nu", 1000, [4])
        };
        var volgorde = BioscoopSortering.Rangschik(kandidaten, new HashSet<int>([4]), overslaan: 3);
        Assert.That(volgorde.Select(x => x.Titel), Is.EqualTo(["Zelfde genre", "Populair"]));
    }

    [Test]
    public async Task GebruiktKinoCheckAlleenAlsTmdbSleutelOntbreektEnGeeftBijStoringenLeegTerug()
    {
        var kinoAangeroepen = false;
        Task<IReadOnlyList<TrailerInfo>> GeenSleutel() => Task.FromException<IReadOnlyList<TrailerInfo>>(new HttpRequestException("geen sleutel", null, System.Net.HttpStatusCode.Conflict));
        Task<IReadOnlyList<TrailerInfo>> Kino() { kinoAangeroepen = true; return Task.FromResult<IReadOnlyList<TrailerInfo>>([new("abc123", "Trailer", "Populair")]); }
        Assert.That(await TrailerSelectie.VanafBronnenAsync(GeenSleutel, Kino), Has.Count.EqualTo(1));
        Assert.That(kinoAangeroepen, Is.True);

        kinoAangeroepen = false;
        Task<IReadOnlyList<TrailerInfo>> Storing() => Task.FromException<IReadOnlyList<TrailerInfo>>(new HttpRequestException("storing", null, System.Net.HttpStatusCode.BadGateway));
        Assert.That(await TrailerSelectie.VanafBronnenAsync(Storing, Kino), Is.Empty);
        Assert.That(kinoAangeroepen, Is.False);
    }

    [Test]
    public async Task TmdbHaaltNederlandseBioscoopfilmsOpMetGenrevoorkeurEnNederlandseTrailerEerst()
    {
        var target = Random.Shared.NextInt64(100_000, 900_000);
        var aanvragen = new List<string>();
        using var tmdb = new Tmdb(Path.Combine(Path.GetTempPath(), "trailertest-" + Guid.NewGuid().ToString("N")), () => "test-sleutel", () => "nl-NL", new StubHandler(request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            aanvragen.Add(request.RequestUri.Query);
            if (path == $"/3/movie/{target}") return Json("{\"genres\":[{\"id\":7}]}");
            if (path.EndsWith("/now_playing", StringComparison.Ordinal)) return Json("{\"results\":[{\"id\":101,\"title\":\"Populair\",\"popularity\":100,\"genre_ids\":[2]},{\"id\":102,\"title\":\"Zelfde genre\",\"popularity\":1,\"genre_ids\":[7]}]}");
            if (path.EndsWith("/upcoming", StringComparison.Ordinal)) return Json("{\"results\":[]}");
            if (path == "/3/movie/102/videos" && request.RequestUri.Query.Contains("language=nl-NL", StringComparison.Ordinal)) return Json("{\"results\":[]}");
            if (path == "/3/movie/102/videos") return Json("{\"results\":[{\"site\":\"YouTube\",\"type\":\"Teaser\",\"key\":\"teaser1\",\"official\":true},{\"site\":\"YouTube\",\"type\":\"Trailer\",\"key\":\"english1\",\"official\":true}]}");
            if (path == "/3/movie/101/videos") return Json("{\"results\":[{\"site\":\"YouTube\",\"type\":\"Trailer\",\"key\":\"popular1\",\"official\":true}]}");
            throw new InvalidOperationException("Onverwacht TMDB-pad: " + path);
        }));

        var trailers = await tmdb.BioscoopTrailersAsync(target);
        Assert.That(trailers.Select(x => x.Titel), Is.EqualTo(["Zelfde genre", "Populair"]));
        Assert.That(trailers[0].Youtube, Is.EqualTo("english1"));
        Assert.That(aanvragen.Any(x => x.Contains("region=NL", StringComparison.Ordinal)), Is.True);
    }

    [Test]
    public async Task PluginRouteGeeftGebruikersvormEnFiltertAlGezieneTrailer()
    {
        var aan = true;
        long? ontvangenId = null;
        var (kern, kernUrl) = await StartApiAsync(app =>
        {
            app.MapGet("/api/kern/instellingen", (HttpRequest req) => req.Headers["X-Plugin-Token"] == "trailer-token" ? Results.Json(new { aan }) : Results.Unauthorized());
            app.MapGet("/api/kern/tmdb/bioscoop", (long? tmdb, HttpRequest req) =>
            {
                if (req.Headers["X-Plugin-Token"] != "trailer-token") return Results.Unauthorized();
                ontvangenId = tmdb;
                return Results.Json(new[] { new TrailerInfo("seen11", "Gezien", "Nu"), new TrailerInfo("fresh1", "Nieuw", "Binnenkort") });
            });
        });
        var data = Directory.CreateTempSubdirectory("trailer-plugin-").FullName;
        var port = Port();
        var dll = Path.Combine(RepoRoot(), "src", "Plugins", "Trailer", "bin", Configuratie, "net10.0", "trailer.dll");
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo("dotnet")
            {
                UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
                Environment = { ["NZBSTREAMER_PLUGIN"] = "trailer", ["NZBSTREAMER_POORT"] = port.ToString(), ["NZBSTREAMER_URL"] = kernUrl, ["NZBSTREAMER_TOKEN"] = "trailer-token", ["NZBSTREAMER_DATA"] = data }
            }
        };
        process.StartInfo.ArgumentList.Add(dll);
        process.Start();
        var stdout = process.StandardOutput.ReadToEndAsync(); var stderr = process.StandardError.ReadToEndAsync();
        try
        {
            using var client = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };
            using var health = await WachtOpHealthAsync(client);
            Assert.That(health.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            var antwoord = await client.GetFromJsonAsync<JsonElement>("/trailers?tmdb=42&gezien=seen11");
            Assert.That(ontvangenId, Is.EqualTo(42));
            Assert.That(antwoord.GetProperty("trailers").GetArrayLength(), Is.EqualTo(1));
            Assert.That(antwoord.GetProperty("trailers")[0].GetProperty("youtube").GetString(), Is.EqualTo("fresh1"));

            aan = false;
            var uit = await client.GetFromJsonAsync<JsonElement>("/trailers?tmdb=42");
            Assert.That(uit.GetProperty("trailers").GetArrayLength(), Is.Zero);
        }
        finally
        {
            if (!process.HasExited) { process.Kill(true); await process.WaitForExitAsync(); }
            Assert.That((await stdout) + await stderr, Does.Not.Contain("trailer-token"));
            await kern.DisposeAsync();
            for (var i = 0; i < 10; i++) try { Directory.Delete(data, true); break; } catch (IOException) { await Task.Delay(100); }
        }
    }

    private static HttpResponseMessage Json(string content) => new(HttpStatusCode.OK) { Content = new StringContent(content, Encoding.UTF8, "application/json") };
    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> antwoord) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(antwoord(request));
    }

    private static string RepoRoot()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "NZBstreamer.slnx"))) d = d.Parent;
        return d!.FullName;
    }

    private static string Configuratie => new DirectoryInfo(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory)).Parent!.Name;

    private static async Task<(WebApplication App, string Url)> StartApiAsync(Action<WebApplication> routes)
    {
        var b = WebApplication.CreateSlimBuilder(); b.WebHost.UseUrls("http://127.0.0.1:0");
        var app = b.Build(); routes(app); await app.StartAsync();
        return (app, app.Urls.Single());
    }

    private static async Task<HttpResponseMessage> WachtOpHealthAsync(HttpClient client)
    {
        for (var i = 0; i < 80; i++)
        {
            try { var response = await client.GetAsync("/health"); if (response.StatusCode == HttpStatusCode.OK) return response; response.Dispose(); }
            catch (HttpRequestException) { }
            await Task.Delay(100);
        }
        throw new TimeoutException("Trailerplugin startte niet.");
    }

    private static int Port()
    {
        using var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0); listener.Start(); return ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
    }
}
