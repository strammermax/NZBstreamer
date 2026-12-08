extern alias trailer;
using TrailerSelectie = trailer::TrailerSelectie;
using TrailerInfo = trailer::TrailerInfo;
using NZBstreamer.Core.Metadata;
using System.Net;
using System.Text;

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

    private static HttpResponseMessage Json(string content) => new(HttpStatusCode.OK) { Content = new StringContent(content, Encoding.UTF8, "application/json") };
    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> antwoord) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(antwoord(request));
    }
}
