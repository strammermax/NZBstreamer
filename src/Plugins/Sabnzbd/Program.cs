using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using NZBstreamer.Core.Downloaden;
using NZBstreamer.Core.Streamen;
using NZBstreamer.PluginSdk;

var builder = Plugin.Bouwer(args);
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.TypeInfoResolverChain.Insert(0, SabnzbdJson.Default));
var app = builder.Build().MetHealth();
var kern = app.Services.GetRequiredService<Kern>();

async Task<Dictionary<string, JsonElement>> Instellingen(CancellationToken ct) => await kern.InstellingenAsync(ct);
async Task<(string Url, string Sleutel, string Categorie)> Verbinding(CancellationToken ct)
{
    var i = await Instellingen(ct);
    string Waarde(string key) => i.TryGetValue(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
    return (Waarde("url").Trim().TrimEnd('/'), Waarde("apiSleutel").Trim(), Waarde("categorie").Trim());
}
IResult NietIngesteld() => Results.Json(new ApiMelding("Stel SABnzbd eerst in bij Instellingen."), SabnzbdJson.Default.ApiMelding, statusCode: 409);
IResult Fout(string melding, int status = 502) => Results.Json(new ApiMelding(melding), SabnzbdJson.Default.ApiMelding, statusCode: status);
bool Ingesteld(string url, string sleutel) => !string.IsNullOrWhiteSpace(sleutel) && Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme is "http" or "https" && string.IsNullOrEmpty(u.UserInfo) && string.IsNullOrEmpty(u.Query) && string.IsNullOrEmpty(u.Fragment);

async Task<PluginActieResult> Stuur(ActieVerzoek verzoek, CancellationToken ct)
{
    var (url, sleutel, categorie) = await Verbinding(ct);
    if (!Ingesteld(url, sleutel)) return new("Stel SABnzbd eerst in bij Instellingen.", 409);
    string id, naam;
    try
    {
        if (!string.IsNullOrWhiteSpace(verzoek.MessageId))
        {
            var nzb = await kern.PostAsync("spots/" + Uri.EscapeDataString(verzoek.MessageId) + "/nzb", ct: ct);
            id = nzb.GetProperty("id").GetString() ?? "";
            naam = nzb.TryGetProperty("naam", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString()! : id + ".nzb";
        }
        else if (!string.IsNullOrWhiteSpace(verzoek.NzbId) && NzbOpslag.GeldigId(verzoek.NzbId))
        {
            id = verzoek.NzbId;
            naam = id + ".nzb";
        }
        else return new("De spot of NZB ontbreekt of is ongeldig.", 400);

        var bytes = await kern.GetBytesAsync("nzb/" + Uri.EscapeDataString(id) + "/bestand", ct);
        var toegevoegd = await SabnzbdApi.VoegToeAsync(url, sleutel, naam, bytes, ct, categorie);
        return new($"Verzonden naar SABnzbd: {toegevoegd.Naam}");
    }
    catch (SabnzbdFout e) { return new(e.Message, 502); }
    catch (HttpRequestException) { return new("NZB ophalen uit NZBstreamer is mislukt.", 502); }
    catch (InvalidOperationException) { return new("NZB ophalen uit NZBstreamer is mislukt.", 502); }
}

app.MapActie("stuur", Stuur);
app.MapActie("stuur-nzb", Stuur);

app.MapGet("/wachtrij", async (CancellationToken ct) =>
{
    var (url, sleutel, _) = await Verbinding(ct);
    if (!Ingesteld(url, sleutel)) return NietIngesteld();
    try { return Results.Json(await SabnzbdApi.WachtrijAsync(url, sleutel, ct), SabnzbdJson.Default.SabnzbdWachtrij); }
    catch (SabnzbdFout e) { return Fout(e.Message); }
});

app.MapPost("/wachtrij/pause", async (CancellationToken ct) => await WachtrijActie("pause", null, ct));
app.MapPost("/wachtrij/resume", async (CancellationToken ct) => await WachtrijActie("resume", null, ct));
app.MapDelete("/wachtrij/{id}", async (string id, CancellationToken ct) =>
{
    if (id.Length is < 1 or > 200 || id.Any(char.IsControl)) return Fout("Ongeldig SABnzbd-taaknummer.", 400);
    return await WachtrijActie("delete", id, ct);
});

async Task<IResult> WachtrijActie(string actie, string? id, CancellationToken ct)
{
    var (url, sleutel, _) = await Verbinding(ct);
    if (!Ingesteld(url, sleutel)) return NietIngesteld();
    try { await SabnzbdApi.ActieAsync(url, sleutel, actie, id, ct); return Results.NoContent(); }
    catch (SabnzbdFout e) { return Fout(e.Message); }
}

app.MapPost("/test", async (CancellationToken ct) =>
{
    var (url, sleutel, _) = await Verbinding(ct);
    if (!Ingesteld(url, sleutel)) return Results.Json(new TestUitslag(false, null, "Vul eerst het SABnzbd-adres en de API-sleutel in.", 0), SabnzbdJson.Default.TestUitslag, statusCode: 400);
    try
    {
        var q = await SabnzbdApi.WachtrijAsync(url, sleutel, ct);
        return Results.Json(new TestUitslag(true, null, $"Verbonden met SABnzbd ({q.Items.Count} taken in de wachtrij)", 0), SabnzbdJson.Default.TestUitslag);
    }
    catch (SabnzbdFout e) { return Results.Json(new TestUitslag(false, null, e.Message, 0), SabnzbdJson.Default.TestUitslag, statusCode: 502); }
});

app.Run();

public sealed record ApiMelding(string Melding);
public sealed record TestUitslag(bool Ok, string? Versie, string Melding, int TijdMs);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(SabnzbdWachtrij))]
[JsonSerializable(typeof(SabnzbdToevoeging))]
[JsonSerializable(typeof(ApiMelding))]
[JsonSerializable(typeof(TestUitslag))]
internal sealed partial class SabnzbdJson : JsonSerializerContext;
