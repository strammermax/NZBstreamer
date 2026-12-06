using System.Text.Json.Serialization;
using NZBstreamer.Core.Instellingen;
using NZBstreamer.Core.Nntp;
using NZBstreamer.Core.Nzb;
using NZBstreamer.Core.Plugins;
using NZBstreamer.Core.Streamen;

var builder = WebApplication.CreateSlimBuilder(args);
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.TypeInfoResolverChain.Insert(0, ServerJson.Default));
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.TypeInfoResolverChain.Insert(1, PluginJson.Default));

var data = builder.Configuration["Data"] ?? Path.Combine(AppContext.BaseDirectory, "data");
builder.Services.AddSingleton(new InstellingenOpslag(data));
builder.Services.AddSingleton<Verbindingen>();
builder.Services.AddSingleton(new NzbOpslag(data));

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

// NZB uploaden (tot er een spotindex is) en streamen met HTTP Range.
app.MapPost("/api/nzb", async (HttpRequest req, NzbOpslag opslag, CancellationToken ct) =>
{
    if (req.ContentLength > NzbOpslag.MaxGrootte) return Results.StatusCode(413);
    using var buffer = new MemoryStream();
    await req.Body.CopyToAsync(buffer, ct);
    try
    {
        var (id, nzb) = opslag.Bewaar(buffer.ToArray());
        return Results.Ok(NzbInfo.Van(id, nzb));
    }
    catch (NzbFout e) { return Results.BadRequest(new Fouten(new() { ["nzb"] = e.Message })); }
});
app.MapGet("/api/nzb/{id}", (string id, NzbOpslag opslag) =>
    opslag.Lees(id) is { } nzb ? Results.Ok(NzbInfo.Van(id, nzb)) : Results.NotFound());
app.MapGet("/api/stream/{id}", async (string id, string? bestand, NzbOpslag opslag, Verbindingen verbindingen, CancellationToken ct) =>
{
    if (opslag.Lees(id) is not { } nzb) return Results.NotFound();
    var b = bestand is null ? NzbOpslag.KiesVideo(nzb) : nzb.Bestanden.FirstOrDefault(x => x.Bestandsnaam == bestand);
    if (b is null) return Results.Json(new Melding("Geen los videobestand in deze NZB (RAR-streamen volgt)."), ServerJson.Default.Melding, statusCode: 409);
    if (!verbindingen.Ingesteld) return Results.Json(new Melding("Stel eerst een newsserver in."), ServerJson.Default.Melding, statusCode: 503);
    try
    {
        var stroom = await NzbStream.OpenAsync(b, verbindingen.Stream, ct: ct);
        return Results.Stream(stroom, NzbOpslag.ContentType(b.Bestandsnaam), enableRangeProcessing: true);
    }
    catch (IOException e) { return Results.Json(new Melding(e.Message), ServerJson.Default.Melding, statusCode: 502); }
    catch (NntpFout e) { return Results.Json(new Melding($"Newsserver: {e.Message}"), ServerJson.Default.Melding, statusCode: 502); }
});

app.Run();

public sealed record Gezondheid(string Status, string Versie);
public sealed record Melding(string melding);
public sealed record NzbBestandInfo(string Naam, long Grootte, int Segmenten, int Ontbrekend);
public sealed record NzbInfo(string Id, IReadOnlyList<NzbBestandInfo> Bestanden, string? Video)
{
    public static NzbInfo Van(string id, NzbDocument nzb) => new(id,
        nzb.Bestanden.Select(b => new NzbBestandInfo(b.Bestandsnaam, b.TotaleGrootte, b.Segmenten.Count, b.OntbrekendeSegmenten.Count)).ToArray(),
        NzbOpslag.KiesVideo(nzb)?.Bestandsnaam);
}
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
[JsonSerializable(typeof(NzbInfo))]
[JsonSerializable(typeof(Melding))]
internal sealed partial class ServerJson : JsonSerializerContext;

public partial class Program;
