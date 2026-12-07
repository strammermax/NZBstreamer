using System.Globalization;
using System.Net;
using System.Text.Json;

namespace NZBstreamer.Core.Downloaden;

public sealed record SabnzbdItem(string Id, string Naam, string Status, double Procent, string Grootte, string Resterend, string Categorie);
public sealed record SabnzbdWachtrij(string Status, string Snelheid, string Totaal, string Resterend, IReadOnlyList<SabnzbdItem> Items);
public sealed record SabnzbdToevoeging(string Id, string Naam);

/// <summary>Minimale SABnzbd API-client; configuratie en sleutels worden niet in fouten of logs opgenomen.</summary>
public static class SabnzbdApi
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(12) };

    public static async Task<SabnzbdWachtrij> WachtrijAsync(string url, string sleutel, CancellationToken ct = default)
    {
        using var antwoord = await AanvraagAsync(() => Http.GetAsync(Endpoint(url, sleutel, [("mode", "queue"), ("output", "json")]), ct), ct).ConfigureAwait(false);
        using var json = await JsonAsync(antwoord, ct).ConfigureAwait(false);
        if (json.RootElement.ValueKind != JsonValueKind.Object || !json.RootElement.TryGetProperty("queue", out var q))
            throw new SabnzbdFout("SABnzbd gaf geen wachtrijgegevens terug.");
        var items = new List<SabnzbdItem>();
        if (q.ValueKind != JsonValueKind.Object)
            throw new SabnzbdFout("SABnzbd gaf geen geldige wachtrijgegevens terug.");
        if (q.TryGetProperty("slots", out var slots) && slots.ValueKind == JsonValueKind.Array)
            foreach (var s in slots.EnumerateArray())
                items.Add(new(
                    Tekst(s, "nzo_id"), Tekst(s, "filename"), Tekst(s, "status"), Getal(s, "percentage"),
                    Tekst(s, "size"), Tekst(s, "timeleft"), Tekst(s, "cat")));
        return new(Tekst(q, "status"), Tekst(q, "speed"), Tekst(q, "size"), Tekst(q, "sizeleft"), items);
    }

    public static async Task<SabnzbdToevoeging> VoegToeAsync(string url, string sleutel, string naam, byte[] inhoud, CancellationToken ct = default, string? categorie = null)
    {
        using var formulier = new MultipartFormDataContent();
        using var bestand = new ByteArrayContent(inhoud);
        bestand.Headers.ContentType = new("application/x-nzb");
        naam = NzbNaam(naam);
        formulier.Add(bestand, "name", naam);
        var parameters = new List<(string, string)> { ("mode", "addfile"), ("output", "json") };
        if (!string.IsNullOrWhiteSpace(categorie)) parameters.Add(("cat", categorie));
        using var antwoord = await AanvraagAsync(() => Http.PostAsync(Endpoint(url, sleutel, parameters), formulier, ct), ct).ConfigureAwait(false);
        using var json = await JsonAsync(antwoord, ct).ConfigureAwait(false);
        var root = json.RootElement;
        if (root.TryGetProperty("status", out var status) && status.ValueKind == JsonValueKind.False)
            throw new SabnzbdFout("SABnzbd heeft de NZB geweigerd.");
        var id = root.TryGetProperty("nzo_ids", out var ids) && ids.ValueKind == JsonValueKind.Array && ids.GetArrayLength() > 0 && ids[0].ValueKind == JsonValueKind.String ? ids[0].GetString() : null;
        if (string.IsNullOrWhiteSpace(id)) throw new SabnzbdFout("SABnzbd bevestigde de NZB niet.");
        return new(id, naam);
    }

    /// <summary>Naam voor SABnzbd: zonder pad en archiefextensies, en altijd op .nzb (daaraan herkent SABnzbd het bestand).</summary>
    public static string NzbNaam(string naam)
    {
        var kaal = Path.GetFileName(naam.Replace('\\', '/')).Trim();
        kaal = System.Text.RegularExpressions.Regex.Replace(kaal, @"(\.part\d+)?\.(nzb|rar|r\d{2}|par2|7z|zip|mkv|mp4|avi|\d{3})$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return (kaal.Length == 0 ? "NZBstreamer" : kaal) + ".nzb";
    }

    public static Task ActieAsync(string url, string sleutel, string actie, string? id = null, CancellationToken ct = default)
    {
        // Hele wachtrij: mode=pause|resume. Eén taak: mode=queue&name=<actie>&value=<id>.
        var query = id is null
            ? new List<(string, string)> { ("mode", actie), ("output", "json") }
            : new List<(string, string)> { ("mode", "queue"), ("name", actie), ("value", id), ("output", "json") };
        return ControleerActieAsync(url, sleutel, query, ct);
    }

    private static async Task ControleerActieAsync(string url, string sleutel, List<(string, string)> query, CancellationToken ct)
    {
        using var antwoord = await AanvraagAsync(() => Http.GetAsync(Endpoint(url, sleutel, query), ct), ct).ConfigureAwait(false);
        using var _ = await JsonAsync(antwoord, ct).ConfigureAwait(false);
    }

    private static async Task<HttpResponseMessage> AanvraagAsync(Func<Task<HttpResponseMessage>> aanvraag, CancellationToken ct)
    {
        try { return await aanvraag().ConfigureAwait(false); }
        catch (HttpRequestException) { throw new SabnzbdFout("SABnzbd server is niet bereikbaar."); }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested) { throw new SabnzbdFout("SABnzbd reageerde niet binnen 12 seconden."); }
    }

    private static async Task<JsonDocument> JsonAsync(HttpResponseMessage antwoord, CancellationToken ct)
    {
        if (antwoord.StatusCode == HttpStatusCode.Unauthorized || antwoord.StatusCode == HttpStatusCode.Forbidden)
            throw new SabnzbdFout("SABnzbd heeft de verbinding geweigerd. Controleer het adres en de API-sleutel.");
        if (!antwoord.IsSuccessStatusCode) throw new SabnzbdFout($"SABnzbd antwoordde met HTTP {(int)antwoord.StatusCode}.");
        try
        {
            var json = await antwoord.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var parsed = JsonDocument.Parse(json);
            if (parsed.RootElement.ValueKind != JsonValueKind.Object) { parsed.Dispose(); throw new SabnzbdFout("SABnzbd gaf geen geldig JSON-object terug."); }
            if (parsed.RootElement.TryGetProperty("status", out var status) && status.ValueKind == JsonValueKind.False)
            { parsed.Dispose(); throw new SabnzbdFout("SABnzbd kon de aanvraag niet uitvoeren."); }
            return parsed;
        }
        catch (JsonException) { throw new SabnzbdFout("SABnzbd gaf geen geldig JSON-antwoord terug."); }
    }

    private static Uri Endpoint(string url, string sleutel, IEnumerable<(string Naam, string Waarde)> parameters)
    {
        if (!Uri.TryCreate(url.Trim().TrimEnd('/'), UriKind.Absolute, out var basis) || basis.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(basis.UserInfo))
            throw new SabnzbdFout("Het SABnzbd-adres is ongeldig.");
        var builder = new UriBuilder(basis) { Path = basis.AbsolutePath.TrimEnd('/') + "/api" };
        builder.Query = string.Join("&", parameters.Append(("apikey", sleutel)).Select(p => Uri.EscapeDataString(p.Item1) + "=" + Uri.EscapeDataString(p.Item2)));
        return builder.Uri;
    }

    private static string Tekst(JsonElement e, string naam) => e.TryGetProperty(naam, out var v) && v.ValueKind != JsonValueKind.Null ? v.ToString() : "";
    private static double Getal(JsonElement e, string naam) => double.TryParse(Tekst(e, naam), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : 0;
}

public sealed class SabnzbdFout(string melding) : Exception(melding);
