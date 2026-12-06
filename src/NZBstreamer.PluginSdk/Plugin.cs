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
}

[JsonSerializable(typeof(Dictionary<string, JsonElement>))]
internal sealed partial class SdkJson : JsonSerializerContext;
