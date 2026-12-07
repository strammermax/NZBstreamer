using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using NZBstreamer.Core.Downloaden;

namespace NZBstreamer.Tests;

public class SabnzbdTests
{
    private WebApplication nep = null!;
    private string url = "";
    private readonly List<string> vragen = [];

    [SetUp]
    public async Task Begin()
    {
        vragen.Clear();
        var b = WebApplication.CreateSlimBuilder();
        b.WebHost.UseUrls("http://127.0.0.1:0");
        nep = b.Build();
        nep.Run(async c =>
        {
            var body = c.Request.HasFormContentType ? (await c.Request.ReadFormAsync()).Files[0].FileName : "";
            vragen.Add(c.Request.QueryString.Value + "|" + body);
            await c.Response.WriteAsync("""{"status":true,"nzo_ids":["SAB_1"]}""");
        });
        await nep.StartAsync();
        url = nep.Urls.First();
    }

    [TearDown] public async Task Einde() => await nep.DisposeAsync();

    [Test]
    public async Task PauzeVoorHeleWachtrij_VerwijderenPerTaak()
    {
        await SabnzbdApi.ActieAsync(url, "k", "pause");
        await SabnzbdApi.ActieAsync(url, "k", "resume");
        await SabnzbdApi.ActieAsync(url, "k", "delete", "SAB_1");
        Assert.That(vragen, Is.EqualTo(new[]
        {
            "?mode=pause&output=json&apikey=k|", "?mode=resume&output=json&apikey=k|",
            "?mode=queue&name=delete&value=SAB_1&output=json&apikey=k|",
        }));
    }

    [TestCase("film.part01.rar", "film.nzb")]
    [TestCase("map/Film.2020.mkv", "Film.2020.nzb")]
    [TestCase("Show.S01E02.nzb", "Show.S01E02.nzb")]
    [TestCase(".rar", "NZBstreamer.nzb")]
    public void NaamEindigtOpNzb(string invoer, string verwacht) => Assert.That(SabnzbdApi.NzbNaam(invoer), Is.EqualTo(verwacht));

    [Test]
    public async Task Toevoegen_StuurtNzbNaam()
    {
        var u = await SabnzbdApi.VoegToeAsync(url, "k", "film.part01.rar", [1, 2, 3]);
        Assert.That(u.Naam, Is.EqualTo("film.nzb"));
        Assert.That(vragen.Single(), Does.EndWith("|film.nzb"));
    }

    [Test]
    public async Task AnderAdres_WistDeSleutel_EnSleutelKomtNooitTerug()
    {
        var map = Directory.CreateTempSubdirectory("sab").FullName;
        await using var fabriek = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Data", map));
        using var client = fabriek.CreateClient();
        async Task<JsonElement> Zet(object o)
        {
            using var r = await client.PutAsJsonAsync("/api/instellingen/sabnzbd", o);
            Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            var tekst = await r.Content.ReadAsStringAsync();
            Assert.That(tekst, Does.Not.Contain("geheim"));
            return JsonDocument.Parse(tekst).RootElement;
        }
        Assert.That((await Zet(new { url = "http://a:8080", apiSleutel = "geheim" })).GetProperty("sleutelIngesteld").GetBoolean(), Is.True);
        Assert.That((await Zet(new { url = "http://a:8080" })).GetProperty("sleutelIngesteld").GetBoolean(), Is.True, "zelfde adres: bewaard");
        Assert.That((await Zet(new { url = "http://b:8080" })).GetProperty("sleutelIngesteld").GetBoolean(), Is.False, "ander adres: gewist");
    }
}
