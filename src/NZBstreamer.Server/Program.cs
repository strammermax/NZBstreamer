using System.Text.Json.Serialization;
using NZBstreamer.Core.Instellingen;
using NZBstreamer.Core.Nntp;
using NZBstreamer.Core.Plugins;

var builder = WebApplication.CreateSlimBuilder(args);
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.TypeInfoResolverChain.Insert(0, ServerJson.Default));
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.TypeInfoResolverChain.Insert(1, PluginJson.Default));

var data = builder.Configuration["Data"] ?? Path.Combine(AppContext.BaseDirectory, "data");
builder.Services.AddSingleton(new InstellingenOpslag(data));
builder.Services.AddSingleton<Verbindingen>();

var app = builder.Build();

app.MapGet("/api/health", () => new Gezondheid("ok", typeof(Program).Assembly.GetName().Version?.ToString() ?? "0"));
app.MapGet("/api/plugins", () => PluginCatalogus.Lees(Path.Combine(data, "plugins")).Plugins);

var inst = app.MapGroup("/api/instellingen/verbindingen");
inst.MapGet("", (InstellingenOpslag opslag) =>
{
    var v = opslag.LeesInstellingen().Verbindingen;
    return VerbindingenDto.Van(v, !string.IsNullOrEmpty(opslag.LeesGeheimen().NewsWachtwoord));
});
inst.MapPut("", async (VerbindingenWijziging w, InstellingenOpslag opslag, Verbindingen verbindingen) =>
{
    var v = w.NaarInstellingen();
    if (Verbindingen.Controleer(v) is { Count: > 0 } fouten) return Results.BadRequest(new Fouten(fouten));
    var geheimen = opslag.LeesGeheimen();
    if (w.Wachtwoord is not null) geheimen = geheimen with { NewsWachtwoord = w.Wachtwoord.Length == 0 ? null : w.Wachtwoord };
    opslag.Bewaar(opslag.LeesInstellingen() with { Verbindingen = v }, geheimen);
    await verbindingen.VernieuwAsync();
    return Results.NoContent();
});
inst.MapPost("/test", async (VerbindingenWijziging w, InstellingenOpslag opslag, CancellationToken ct) =>
{
    var v = w.NaarInstellingen();
    if (Verbindingen.Controleer(v) is { Count: > 0 } fouten) return Results.BadRequest(new Fouten(fouten));
    var ww = w.Wachtwoord ?? opslag.LeesGeheimen().NewsWachtwoord;
    return Results.Ok(await Verbindingen.TestAsync(v, string.IsNullOrEmpty(ww) ? null : ww, ct));
});

app.Run();

public sealed record Gezondheid(string Status, string Versie);
public sealed record Fouten(Dictionary<string, string> fouten);

public sealed record VerbindingenDto(string Host, int Poort, bool Ssl, string? Gebruiker, bool WachtwoordIngesteld,
    int MaxVerbindingen, int SyncVerbindingen, int StreamVerbindingen, int? RetentieJaren)
{
    public static VerbindingenDto Van(VerbindingInstellingen v, bool ww)
        => new(v.Host, v.Poort, v.Ssl, v.Gebruiker, ww, v.MaxVerbindingen, v.SyncVerbindingen, v.StreamVerbindingen, v.RetentieJaren);
}

/// <summary>Wachtwoord: null = ongewijzigd, "" = wissen.</summary>
public sealed record VerbindingenWijziging(string? Host, int Poort, bool Ssl, string? Gebruiker, string? Wachtwoord,
    int MaxVerbindingen, int SyncVerbindingen, int? RetentieJaren)
{
    public VerbindingInstellingen NaarInstellingen()
        => new(Host?.Trim() ?? "", Poort, Ssl, string.IsNullOrWhiteSpace(Gebruiker) ? null : Gebruiker.Trim(), MaxVerbindingen, SyncVerbindingen, RetentieJaren);
    public override string ToString() => $"{Host}:{Poort}";   // nooit het wachtwoord
}

[JsonSerializable(typeof(Gezondheid))]
[JsonSerializable(typeof(Fouten))]
[JsonSerializable(typeof(VerbindingenDto))]
[JsonSerializable(typeof(VerbindingenWijziging))]
[JsonSerializable(typeof(TestUitslag))]
internal sealed partial class ServerJson : JsonSerializerContext;

public partial class Program;
