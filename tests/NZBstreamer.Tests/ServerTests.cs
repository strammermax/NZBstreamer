using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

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
}
