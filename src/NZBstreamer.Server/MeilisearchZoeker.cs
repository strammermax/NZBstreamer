using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Channels;
using Microsoft.Extensions.Hosting;
using NZBstreamer.Core.Instellingen;
using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Server;

public sealed record MeilisearchHits(IReadOnlyList<string> Ids, int Totaal);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(MeilisearchZoekVerzoek))]
[JsonSerializable(typeof(MeilisearchZoekAntwoord))]
[JsonSerializable(typeof(List<MeilisearchDocument>))]
[JsonSerializable(typeof(MeilisearchDocument[]))]
[JsonSerializable(typeof(string[]))]
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(MeilisearchInstellingenVerzoek))]
[JsonSerializable(typeof(MeilisearchIndexCreate))]
[JsonSerializable(typeof(MeilisearchIndexInstellingen))]
[JsonSerializable(typeof(MeilisearchSwap[]))]
[JsonSerializable(typeof(MeilisearchSwap))]
[JsonSerializable(typeof(MeilisearchTaskAntwoord))]
internal sealed partial class MeilisearchJson : JsonSerializerContext;

internal sealed record MeilisearchZoekVerzoek(string Q, int Limit, int Offset, string[] AttributesToSearchOn, string[]? Filter,
    bool ShowRankingScore, string[] AttributesToRetrieve, string[]? Sort = null);
internal sealed record MeilisearchZoekAntwoord(IReadOnlyList<MeilisearchHit> Hits, int EstimatedTotalHits);
internal sealed record MeilisearchHit(string MessageId, string? Groep, double? RankingScore);
internal sealed record MeilisearchDocument(string MessageId, string Titel, string Tag, string Poster, int Categorie,
    string[] SubCats, long Grootte, long Datum, string? SpotterId, string? Groep);
internal sealed record MeilisearchIndexCreate(string Uid, string PrimaryKey);
internal sealed record MeilisearchIndexInstellingen(string[] SearchableAttributes, string[] FilterableAttributes, string[] SortableAttributes);
internal sealed record MeilisearchSwap(string[] Indexes);
internal sealed record MeilisearchTaskAntwoord(long TaskUid);
public sealed record MeilisearchInstellingenVerzoek(bool Aan, string Url, string IndexNaam, string? ApiSleutel = null, bool SleutelWissen = false);
public sealed record MeilisearchInstellingenStatus(bool Aan, string Url, string IndexNaam, bool SleutelIngesteld, string Status);

/// <summary>Optionele Meilisearch-laag met batches, begrensde zoekacties, atomische herindexering en SQLite-fallback.</summary>
public sealed class MeilisearchZoeker : BackgroundService
{
    private sealed record Wijziging(IReadOnlyList<MeilisearchDocument> Toevoegen, IReadOnlyList<string> Verwijderen);
    private readonly SpotIndex index;
    private readonly InstellingenOpslag instellingen;
    private readonly ILogger<MeilisearchZoeker> logger;
    private readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(5) };
    private readonly Channel<Wijziging> wijzigingen = Channel.CreateUnbounded<Wijziging>(new UnboundedChannelOptions { SingleReader = true });
    private readonly SemaphoreSlim herindexeerSlot = new(1, 1);
    private string? actieveConfig;
    private string statusTekst = "Niet gecontroleerd";
    private DateTimeOffset laatsteHerindex = DateTimeOffset.MinValue;

    public MeilisearchZoeker(SpotIndex index, InstellingenOpslag instellingen, ILogger<MeilisearchZoeker> logger)
    {
        this.index = index; this.instellingen = instellingen; this.logger = logger;
        index.SpotsGewijzigd += BijgewijzigdeSpots;
    }

    public MeilisearchInstellingenStatus Status()
    {
        var s = instellingen.LeesInstellingen().MeilisearchOfStandaard;
        var envUrl = Environment.GetEnvironmentVariable("MEILI_URL");
        var envKey = Environment.GetEnvironmentVariable("MEILI_MASTER_KEY");
        var aan = s.Aan || !string.IsNullOrWhiteSpace(envUrl);
        return new(aan, envUrl ?? s.Url, s.IndexNaam, !string.IsNullOrEmpty(envKey ?? instellingen.LeesGeheimen().MeilisearchApiSleutel),
            !aan ? "Uitgeschakeld" : string.IsNullOrWhiteSpace(envUrl ?? s.Url) ? "URL ontbreekt" : statusTekst);
    }

    public void VraagHerindexering() { actieveConfig = null; statusTekst = "Herindexering wordt ingepland"; }

    public async Task<MeilisearchHits?> ZoekIdsAsync(SpotZoekVraag vraag, CancellationToken ct)
    {
        var config = Configuratie();
        var perPagina = Math.Clamp(vraag.PerPagina, 1, 200);
        var pagina = Math.Max(1, vraag.Pagina);
        if (config is null || string.IsNullOrWhiteSpace(vraag.Tekst) || vraag.Gegroepeerd || vraag.Groep is not null || vraag.Bewaard ||
            vraag.BewaardeIds is not null || vraag.MinimumCijfer is not null || vraag.SpotterIds is not null || vraag.Beginletter is not null ||
            vraag.Jaar is not null || vraag.Sorteer is not (null or "datum" or "titel" or "grootte") || (long)perPagina * pagina > 1000) return null;
        try
        {
            var klok = System.Diagnostics.Stopwatch.StartNew();
            var n = Math.Min(1000, perPagina * pagina + 100);
            var req = new MeilisearchZoekVerzoek(vraag.Tekst, n, 0, vraag.Veld switch
            {
                "titel" => ["titel"], "spotter" => ["poster"], _ => ["titel", "tag", "poster"]
            }, Filters(vraag), false, ["messageId"], vraag.Sorteer is null ? null : [$"{vraag.Sorteer}:{(vraag.Oplopend ?? (vraag.Sorteer == "titel") ? "asc" : "desc")}"]);
            using var request = MaakVerzoek(config, HttpMethod.Post, $"indexes/{Uri.EscapeDataString(config.IndexNaam)}/search");
            request.Content = JsonContent.Create(req, MeilisearchJson.Default.MeilisearchZoekVerzoek);
            using var response = await http.SendAsync(request, ct).ConfigureAwait(false);
            klok.Stop();
            if (klok.Elapsed >= TimeSpan.FromSeconds(1))
                logger.LogWarning("Trage Meilisearch-zoekopdracht: categorie {Categorie}, {DuurMs} ms", vraag.Categorie, klok.ElapsedMilliseconds);
            if (!response.IsSuccessStatusCode) return null;
            var result = await response.Content.ReadFromJsonAsync(MeilisearchJson.Default.MeilisearchZoekAntwoord, ct).ConfigureAwait(false);
            return result is null ? null : new(result.Hits.Select(h => h.MessageId).Where(id => !string.IsNullOrWhiteSpace(id)).ToArray(), result.EstimatedTotalHits);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning("Meilisearch search is niet beschikbaar; SQLite wordt gebruikt ({Fout})", e.GetType().Name);
            return null;
        }
    }

    public Task OpslaanAsync(MeilisearchInstellingenVerzoek wijziging, CancellationToken ct)
    {
        var huidig = instellingen.LeesInstellingen();
        var geheim = instellingen.LeesGeheimen();
        var sleutel = wijziging.SleutelWissen ? null : string.IsNullOrWhiteSpace(wijziging.ApiSleutel) ? geheim.MeilisearchApiSleutel : wijziging.ApiSleutel.Trim();
        instellingen.Bewaar(huidig with { Meilisearch = new MeilisearchInstellingen(wijziging.Aan, wijziging.Url.Trim().TrimEnd('/'), wijziging.IndexNaam.Trim()) },
            geheim with { MeilisearchApiSleutel = sleutel });
        actieveConfig = null;
        statusTekst = wijziging.Aan ? "Configuratie opgeslagen; index wordt opgebouwd" : "Uitgeschakeld";
        return Task.CompletedTask;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var config = Configuratie();
                if (config is null) { await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken).ConfigureAwait(false); continue; }
                var sleutel = $"{config.Url}|{config.IndexNaam}";
                if (sleutel != actieveConfig || DateTimeOffset.UtcNow - laatsteHerindex > TimeSpan.FromHours(6))
                    await HerindexeerAsync(stoppingToken).ConfigureAwait(false);
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken).ConfigureAwait(false);
                var batch = new List<Wijziging>();
                while (batch.Count < 50 && wijzigingen.Reader.TryRead(out var item)) batch.Add(item);
                for (var i = 0; i < batch.Count; i++)
                {
                    try { await VerwerkAsync(config, batch[i], stoppingToken).ConfigureAwait(false); }
                    catch { for (var n = i; n < batch.Count; n++) wijzigingen.Writer.TryWrite(batch[n]); throw; }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception e) when (e is HttpRequestException or IOException or InvalidOperationException or JsonException or TimeoutException)
            {
                statusTekst = $"Niet bereikbaar of indexering mislukt ({e.GetType().Name})";
                logger.LogWarning("Meilisearch-indexering wordt later opnieuw geprobeerd ({Fout})", e.GetType().Name);
                await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken).ConfigureAwait(false);
            }
        }
    }

    private void BijgewijzigdeSpots(IReadOnlyList<SpotKop> spots, IReadOnlyList<string> verwijderd)
    {
        if (Configuratie() is null) return;
        var docs = spots.Select(Omzetten).ToArray();
        wijzigingen.Writer.TryWrite(new(docs, verwijderd));
    }

    private async Task VerwerkAsync(Config config, Wijziging wijziging, CancellationToken ct)
    {
        var klok = System.Diagnostics.Stopwatch.StartNew();
        if (wijziging.Toevoegen.Count > 0)
        {
            await VerstuurJsonAsync(config, HttpMethod.Post, $"indexes/{Uri.EscapeDataString(config.IndexNaam)}/documents", wijziging.Toevoegen.ToArray(), ct).ConfigureAwait(false);
            foreach (var doc in wijziging.Toevoegen.Where(d => d.Categorie is 0 or 1).Take(20))
                if (await ZoekGerelateerdeGroepAsync(config, doc, ct).ConfigureAwait(false) is { } groep && await index.StelGroepAsync(doc.MessageId, groep, ct).ConfigureAwait(false))
                    await VerstuurJsonAsync(config, HttpMethod.Post, $"indexes/{Uri.EscapeDataString(config.IndexNaam)}/documents", new[] { doc with { Groep = groep } }, ct).ConfigureAwait(false);
        }
        if (wijziging.Verwijderen.Count > 0)
            await VerstuurJsonAsync(config, HttpMethod.Post, $"indexes/{Uri.EscapeDataString(config.IndexNaam)}/documents/delete-batch", wijziging.Verwijderen.ToArray(), ct).ConfigureAwait(false);
        klok.Stop();
        if (klok.Elapsed >= TimeSpan.FromSeconds(1))
            logger.LogWarning("Trage Meilisearch-indexeringsbatch: toevoegen {Toevoegen}, verwijderen {Verwijderen}, {DuurMs} ms", wijziging.Toevoegen.Count, wijziging.Verwijderen.Count, klok.ElapsedMilliseconds);
    }

    private async Task<string?> ZoekGerelateerdeGroepAsync(Config config, MeilisearchDocument doc, CancellationToken ct)
    {
        try
        {
            var zoektekst = doc.Categorie == 1 ? doc.Groep?.Replace("muziek|", "", StringComparison.Ordinal) ?? doc.Titel : doc.Titel;
            var q = new MeilisearchZoekVerzoek(zoektekst, 3, 0, ["titel"], [$"categorie = {doc.Categorie}"], true, ["messageId", "groep"]);
            using var request = MaakVerzoek(config, HttpMethod.Post, $"indexes/{Uri.EscapeDataString(config.IndexNaam)}/search");
            request.Content = JsonContent.Create(q, MeilisearchJson.Default.MeilisearchZoekVerzoek);
            using var response = await http.SendAsync(request, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return null;
            var hits = await response.Content.ReadFromJsonAsync(MeilisearchJson.Default.MeilisearchZoekAntwoord, ct).ConfigureAwait(false);
            return hits?.Hits.FirstOrDefault(h => h.MessageId != doc.MessageId && h.RankingScore >= 0.96 && !string.IsNullOrWhiteSpace(h.Groep))?.Groep;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException && !ct.IsCancellationRequested)
        {
            logger.LogWarning("Meilisearch releasegroepering is niet beschikbaar ({Fout})", e.GetType().Name);
            return null;
        }
    }

    private async Task HerindexeerAsync(CancellationToken ct)
    {
        await herindexeerSlot.WaitAsync(ct).ConfigureAwait(false);
        try { await HerindexeerBinnenAsync(ct).ConfigureAwait(false); }
        finally { herindexeerSlot.Release(); }
    }

    private async Task HerindexeerBinnenAsync(CancellationToken ct)
    {
        var klok = System.Diagnostics.Stopwatch.StartNew();
        var config = Configuratie(); if (config is null) return;
        while (wijzigingen.Reader.TryRead(out _)) { }
        var huidigAantal = index.AantalSpots();
        var vorigAantal = await LeesAantalAsync(config, ct).ConfigureAwait(false);
        if (vorigAantal > 0 && huidigAantal > 0 && huidigAantal < vorigAantal * 0.1)
        {
            actieveConfig = $"{config.Url}|{config.IndexNaam}";
            laatsteHerindex = DateTimeOffset.UtcNow;
            statusTekst = "Herindexering overgeslagen: lokale database lijkt onvolledig";
            logger.LogWarning("Meilisearch-herindexering overgeslagen omdat de lokale spotdatabase sterk kleiner is dan de actieve index");
            return;
        }
        var nieuwIndex = config.IndexNaam + "_rebuild";
        using (var actief = await http.GetAsync(new Uri(new Uri(config.Url + "/"), $"indexes/{Uri.EscapeDataString(config.IndexNaam)}"), ct).ConfigureAwait(false))
        {
            if (actief.StatusCode == System.Net.HttpStatusCode.NotFound) await MaakIndexAsync(config, config.IndexNaam, ct).ConfigureAwait(false);
            else actief.EnsureSuccessStatusCode();
        }
        using (var bestaand = await http.GetAsync(new Uri(new Uri(config.Url + "/"), $"indexes/{Uri.EscapeDataString(nieuwIndex)}"), ct).ConfigureAwait(false))
        {
            if (bestaand.IsSuccessStatusCode) await VerstuurJsonAsync(config, HttpMethod.Delete, $"indexes/{Uri.EscapeDataString(nieuwIndex)}", (string[]?)null, ct).ConfigureAwait(false);
            else if (bestaand.StatusCode != System.Net.HttpStatusCode.NotFound) bestaand.EnsureSuccessStatusCode();
        }
        await MaakIndexAsync(config, nieuwIndex, ct).ConfigureAwait(false);
        await VerstuurJsonAsync(config, HttpMethod.Patch, $"indexes/{Uri.EscapeDataString(nieuwIndex)}/settings",
            new MeilisearchIndexInstellingen(["titel", "tag", "poster"], ["categorie", "subCats", "poster", "datum"], ["datum", "grootte", "titel"]), ct).ConfigureAwait(false);
        long na = 0;
        while (true)
        {
            var batch = index.IndexeerBatch(na);
            if (batch.Count == 0) break;
            na = batch[^1].Id;
            await VerstuurJsonAsync(config, HttpMethod.Post, $"indexes/{Uri.EscapeDataString(nieuwIndex)}/documents", batch.Select(x => Omzetten(x.Spot)).ToArray(), ct).ConfigureAwait(false);
        }
        using (var swap = MaakVerzoek(config, HttpMethod.Post, "swap-indexes"))
        {
            swap.Content = JsonContent.Create(new[] { new MeilisearchSwap([config.IndexNaam, nieuwIndex]) }, MeilisearchJson.Default.MeilisearchSwapArray);
            using var antwoord = await http.SendAsync(swap, ct).ConfigureAwait(false); antwoord.EnsureSuccessStatusCode();
            await WachtOpTaakAsync(config, await TaakUidAsync(antwoord, ct).ConfigureAwait(false), ct).ConfigureAwait(false);
        }
        actieveConfig = $"{config.Url}|{config.IndexNaam}";
        laatsteHerindex = DateTimeOffset.UtcNow;
        statusTekst = "Meilisearch-index beschikbaar";
        klok.Stop();
        if (klok.Elapsed >= TimeSpan.FromSeconds(5))
            logger.LogWarning("Trage Meilisearch-herindexering: {Spots} spots, {DuurMs} ms", huidigAantal, klok.ElapsedMilliseconds);
    }

    private async Task MaakIndexAsync(Config config, string naam, CancellationToken ct)
    {
        using var create = MaakVerzoek(config, HttpMethod.Post, "indexes");
        create.Content = JsonContent.Create(new MeilisearchIndexCreate(naam, "messageId"), MeilisearchJson.Default.MeilisearchIndexCreate);
        using var antwoord = await http.SendAsync(create, ct).ConfigureAwait(false); antwoord.EnsureSuccessStatusCode();
        await WachtOpTaakAsync(config, await TaakUidAsync(antwoord, ct).ConfigureAwait(false), ct).ConfigureAwait(false);
    }

    private async Task<long> LeesAantalAsync(Config config, CancellationToken ct)
    {
        using var request = MaakVerzoek(config, HttpMethod.Get, $"stats/{Uri.EscapeDataString(config.IndexNaam)}");
        using var response = await http.SendAsync(request, ct).ConfigureAwait(false);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return 0;
        response.EnsureSuccessStatusCode();
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false), cancellationToken: ct).ConfigureAwait(false);
        return doc.RootElement.TryGetProperty("numberOfDocuments", out var n) ? n.GetInt64() : 0;
    }

    private async Task VerstuurJsonAsync<T>(Config config, HttpMethod method, string pad, T? body, CancellationToken ct)
    {
        using var request = MaakVerzoek(config, method, pad);
        if (body is not null)
        {
            var typeInfo = body switch
            {
                MeilisearchDocument[] => (System.Text.Json.Serialization.Metadata.JsonTypeInfo)MeilisearchJson.Default.MeilisearchDocumentArray,
                string[] => MeilisearchJson.Default.StringArray,
                MeilisearchIndexInstellingen => MeilisearchJson.Default.MeilisearchIndexInstellingen,
                _ => throw new InvalidOperationException("Onbekend Meilisearch-documenttype.")
            };
            request.Content = JsonContent.Create(body, typeInfo);
        }
        using var response = await http.SendAsync(request, ct).ConfigureAwait(false); response.EnsureSuccessStatusCode();
        await WachtOpTaakAsync(config, await TaakUidAsync(response, ct).ConfigureAwait(false), ct).ConfigureAwait(false);
    }

    private static async Task<long> TaakUidAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var task = await response.Content.ReadFromJsonAsync(MeilisearchJson.Default.MeilisearchTaskAntwoord, ct).ConfigureAwait(false);
        return task?.TaskUid ?? 0;
    }

    private async Task WachtOpTaakAsync(Config config, long uid, CancellationToken ct)
    {
        if (uid <= 0) return;
        var einde = DateTimeOffset.UtcNow.AddMinutes(2);
        while (DateTimeOffset.UtcNow < einde)
        {
            using var request = MaakVerzoek(config, HttpMethod.Get, $"tasks/{uid}");
            using var response = await http.SendAsync(request, ct).ConfigureAwait(false); response.EnsureSuccessStatusCode();
            using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false), cancellationToken: ct).ConfigureAwait(false);
            var root = doc.RootElement; var status = root.GetProperty("status").GetString();
            if (status == "succeeded") return;
            if (status == "failed") throw new IOException("Meilisearch heeft een indexertaak afgekeurd.");
            await Task.Delay(250, ct).ConfigureAwait(false);
        }
        throw new TimeoutException("Meilisearch-indexertaak duurde langer dan twee minuten.");
    }

    private HttpRequestMessage MaakVerzoek(Config config, HttpMethod method, string pad)
    {
        var req = new HttpRequestMessage(method, new Uri(new Uri(config.Url + "/"), pad));
        if (!string.IsNullOrWhiteSpace(config.ApiKey)) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config.ApiKey);
        return req;
    }

    private Config? Configuratie()
    {
        var s = instellingen.LeesInstellingen().MeilisearchOfStandaard;
        var url = Environment.GetEnvironmentVariable("MEILI_URL") ?? s.Url;
        if (!s.Aan && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MEILI_URL"))) return null;
        var key = Environment.GetEnvironmentVariable("MEILI_MASTER_KEY") ?? instellingen.LeesGeheimen().MeilisearchApiSleutel;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(u.UserInfo) ||
            string.IsNullOrWhiteSpace(s.IndexNaam) || s.IndexNaam.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('_' or '-'))) return null;
        return new(u.ToString().TrimEnd('/'), key, s.IndexNaam);
    }

    private static string[]? Filters(SpotZoekVraag v)
    {
        var filters = new List<string>();
        if (v.Categorie is { } cat) filters.Add($"categorie = {cat}");
        if (!string.IsNullOrWhiteSpace(v.Poster)) filters.Add($"poster = {JsonSerializer.Serialize(v.Poster, MeilisearchJson.Default.String)}");
        if (v.Sinds is { } sinds) filters.Add($"datum >= {sinds.ToUnixTimeSeconds()}");
        foreach (var sub in v.SubCats ?? [])
        {
            var opties = sub.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (opties.Length > 0) filters.Add("(" + string.Join(" OR ", opties.Select(x => $"subCats = {JsonSerializer.Serialize(x, MeilisearchJson.Default.String)}")) + ")");
        }
        return filters.Count == 0 ? null : filters.ToArray();
    }

    private static MeilisearchDocument Omzetten(SpotKop s) => new(s.MessageId, s.Titel, s.Tag, s.Poster, s.Categorie, s.SubCats.ToArray(), s.Grootte, s.Datum.ToUnixTimeSeconds(), s.SpotterId, SpotIndex.Groepsleutel(s.Categorie, s.Titel));
    private static MeilisearchDocument Omzetten(SpotRij s) => new(s.MessageId, s.Titel, s.Tag, s.Poster, s.Categorie, s.SubCats.ToArray(), s.Grootte, s.Datum.ToUnixTimeSeconds(), s.SpotterId, s.Groep);
    private sealed record Config(string Url, string? ApiKey, string IndexNaam);
    public override void Dispose()
    {
        index.SpotsGewijzigd -= BijgewijzigdeSpots;
        http.Dispose();
        base.Dispose();
    }
}
