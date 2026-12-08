using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace NZBstreamer.PluginSdk;

/// <summary>
/// Alles wat een plugin van de kern meekrijgt (via omgevingsvariabelen bij het starten).
/// Buiten de kern gestart (ontwikkelen): poort 5199 en geen kern-API.
/// </summary>
public sealed class Kern
{
    public string Id { get; } = Env("NZBSTREAMER_PLUGIN") ?? "ontwikkel";
    public int Poort { get; } = int.TryParse(Env("NZBSTREAMER_POORT"), NumberStyles.None, CultureInfo.InvariantCulture, out var p) ? p : 5199;
    public string? Url { get; } = Env("NZBSTREAMER_URL");
    public string DataMap { get; } = Env("NZBSTREAMER_DATA") ?? Path.Combine(AppContext.BaseDirectory, "data");
    private readonly string? token = Env("NZBSTREAMER_TOKEN");
    private readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(15) };

    /// <summary>Draait de plugin onder de kern (anders los, om te ontwikkelen)?</summary>
    public bool Gekoppeld => Url is not null && token is not null;

    /// <summary>De instellingen van deze plugin (volgens het schema in plugin.json), inclusief geheimen.</summary>
    public async Task<Dictionary<string, JsonElement>> InstellingenAsync(CancellationToken ct = default)
    {
        if (!Gekoppeld) return [];
        using var vraag = new HttpRequestMessage(HttpMethod.Get, Url!.TrimEnd('/') + "/api/kern/instellingen");
        vraag.Headers.Add("X-Plugin-Token", token);
        using var r = await http.SendAsync(vraag, ct).ConfigureAwait(false);
        if (r.StatusCode == HttpStatusCode.Unauthorized) throw new InvalidOperationException("De kern kent het token van deze plugin niet.");
        r.EnsureSuccessStatusCode();
        return await r.Content.ReadFromJsonAsync(SdkJson.Default.DictionaryStringJsonElement, ct).ConfigureAwait(false) ?? [];
    }

    public Task<JsonElement> GetAsync(string pad, CancellationToken ct = default) => VraagAsync(HttpMethod.Get, pad, null, ct);
    public Task<JsonElement> PostAsync(string pad, JsonElement? inhoud = null, CancellationToken ct = default) => VraagAsync(HttpMethod.Post, pad, inhoud, ct);
    public async Task<JsonElement> DeleteAsync(string pad, CancellationToken ct = default)
    {
        if (!Gekoppeld) return default;
        using var vraag = new HttpRequestMessage(HttpMethod.Delete, Url!.TrimEnd('/') + "/api/kern/" + pad.TrimStart('/'));
        vraag.Headers.Add("X-Plugin-Token", token);
        using var antwoord = await http.SendAsync(vraag, ct).ConfigureAwait(false);
        if (antwoord.StatusCode == HttpStatusCode.Unauthorized) throw new InvalidOperationException("De kern kent het token van deze plugin niet.");
        antwoord.EnsureSuccessStatusCode();
        if (antwoord.StatusCode == HttpStatusCode.NoContent || antwoord.Content.Headers.ContentLength == 0) return default;
        return await antwoord.Content.ReadFromJsonAsync(SdkJson.Default.JsonElement, ct).ConfigureAwait(false);
    }
    public async Task<byte[]> GetBytesAsync(string pad, CancellationToken ct = default)
    {
        if (!Gekoppeld) return [];
        using var vraag = new HttpRequestMessage(HttpMethod.Get, Url!.TrimEnd('/') + "/api/kern/" + pad.TrimStart('/'));
        vraag.Headers.Add("X-Plugin-Token", token);
        using var antwoord = await http.SendAsync(vraag, ct).ConfigureAwait(false);
        if (antwoord.StatusCode == HttpStatusCode.Unauthorized) throw new InvalidOperationException("De kern kent het token van deze plugin niet.");
        antwoord.EnsureSuccessStatusCode();
        return await antwoord.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
    }
    private async Task<JsonElement> VraagAsync(HttpMethod methode, string pad, JsonElement? inhoud, CancellationToken ct)
    {
        if (!Gekoppeld) return default;
        using var vraag = new HttpRequestMessage(methode, Url!.TrimEnd('/') + "/api/kern/" + pad.TrimStart('/'));
        vraag.Headers.Add("X-Plugin-Token", token);
        if (inhoud is { } json) vraag.Content = JsonContent.Create(json, SdkJson.Default.JsonElement);
        using var antwoord = await http.SendAsync(vraag, ct).ConfigureAwait(false);
        antwoord.EnsureSuccessStatusCode();
        return await antwoord.Content.ReadFromJsonAsync(SdkJson.Default.JsonElement, ct).ConfigureAwait(false);
    }

    private static string? Env(string naam) => Environment.GetEnvironmentVariable(naam) is { Length: > 0 } w ? w : null;
}

/// <summary>Bouwt de webserver van een plugin: alleen op 127.0.0.1, met <c>/health</c>.</summary>
public static class Plugin
{
    public static WebApplicationBuilder Bouwer(string[] args)
    {
        var kern = new Kern();
        var b = WebApplication.CreateSlimBuilder(args);
        b.WebHost.ConfigureKestrel(k => k.Listen(IPAddress.Loopback, kern.Poort));
        b.Services.AddSingleton(kern);
        return b;
    }

    /// <summary>Voegt <c>GET /health</c> toe (de kern wacht daarop bij het starten).</summary>
    public static WebApplication MetHealth(this WebApplication app)
    {
        app.MapGet("/health", (RequestDelegate)(c => c.Response.WriteAsync("ok")));
        return app;
    }

    public static WebApplication MapGebeurtenis(this WebApplication app, Func<string, int, CancellationToken, Task> handler)
    {
        app.MapPost("/gebeurtenis", (RequestDelegate)(async ctx =>
        {
            var e = await System.Text.Json.JsonSerializer.DeserializeAsync(ctx.Request.Body, SdkJson.Default.Gebeurtenis, ctx.RequestAborted);
            if (e is null) { ctx.Response.StatusCode = 400; return; }
            await handler(e.Soort, e.Aantal, ctx.RequestAborted); ctx.Response.StatusCode = 204;
        }));
        return app;
    }

    public static WebApplication MapGebeurtenisMetGebruiker(this WebApplication app, Func<string, int, long?, CancellationToken, Task> handler)
    {
        app.MapPost("/gebeurtenis", (RequestDelegate)(async ctx =>
        {
            var e = await System.Text.Json.JsonSerializer.DeserializeAsync(ctx.Request.Body, SdkJson.Default.Gebeurtenis, ctx.RequestAborted);
            if (e is null) { ctx.Response.StatusCode = 400; return; }
            await handler(e.Soort, e.Aantal, e.GebruikerId, ctx.RequestAborted); ctx.Response.StatusCode = 204;
        }));
        return app;
    }

    public static WebApplication MapActie(this WebApplication app, string id, Func<ActieVerzoek, CancellationToken, Task<string>> handler)
        => app.MapActie(id, async (vraag, ct) => new PluginActieResult(await handler(vraag, ct)));

    public static WebApplication MapActie(this WebApplication app, string id, Func<ActieVerzoek, CancellationToken, Task<PluginActieResult>> handler)
    {
        app.MapPost("/actie/" + Uri.EscapeDataString(id), (RequestDelegate)(async ctx =>
        {
            var v = await System.Text.Json.JsonSerializer.DeserializeAsync(ctx.Request.Body, SdkJson.Default.ActieVerzoek, ctx.RequestAborted);
            if (v is null) { ctx.Response.StatusCode = 400; return; }
            var antwoord = await handler(v, ctx.RequestAborted);
            ctx.Response.StatusCode = antwoord.StatusCode;
            ctx.Response.ContentType = "application/json";
            await System.Text.Json.JsonSerializer.SerializeAsync(ctx.Response.Body, new ActieAntwoord(antwoord.Melding), SdkJson.Default.ActieAntwoord, ctx.RequestAborted);
        }));
        return app;
    }
}

public sealed record Gebeurtenis(string Soort, int Aantal, long? GebruikerId = null);
public sealed record ActieVerzoek(string? MessageId, string? NzbId);
public sealed record ActieAntwoord(string Melding);
public sealed record PluginActieResult(string Melding, int StatusCode = 200);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Dictionary<string, JsonElement>))]
[JsonSerializable(typeof(JsonElement))]
[JsonSerializable(typeof(Gebeurtenis))]
[JsonSerializable(typeof(ActieVerzoek))]
[JsonSerializable(typeof(ActieAntwoord))]
[JsonSerializable(typeof(PluginActieResult))]
internal sealed partial class SdkJson : JsonSerializerContext;
