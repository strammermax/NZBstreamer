namespace NZBstreamer.Core.Spotnet;

/// <summary>De bron van de blacklist was niet bruikbaar; de oude lijst blijft staan.</summary>
public sealed class BlacklistFout(string melding) : Exception(melding);

/// <summary>
/// Centrale Spotnet-blacklist: een tekstbestand met per regel een spotter-id (spam/malware), van een adres dat de
/// gebruiker zelf instelt. Spots en reacties van die spotters verdwijnen uit de lijsten, naast de eigen blokkades.
/// </summary>
public sealed class CentraleBlacklist(SpotIndex index, HttpMessageHandler? handler = null)
{
    private const int MaxBytes = 5 << 20;
    private readonly HttpClient http = new(handler ?? new SocketsHttpHandler()) { Timeout = TimeSpan.FromSeconds(30), MaxResponseContentBufferSize = MaxBytes };

    public static bool GeldigAdres(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme is "http" or "https" && u.UserInfo.Length == 0;

    /// <summary>Ids uit de tekst: eerste woord per regel; lege regels en commentaar (#, //) tellen niet.</summary>
    internal static List<string> Lees(string tekst)
    {
        var uit = new HashSet<string>(StringComparer.Ordinal);
        foreach (var regel in tekst.Split('\n'))
        {
            var r = regel.Trim().TrimStart('\uFEFF');
            if (r.Length == 0 || r.StartsWith('#') || r.StartsWith("//", StringComparison.Ordinal)) continue;
            if (r.StartsWith('<')) throw new BlacklistFout("Het adres geeft een webpagina terug, geen lijst.");
            var id = r.Split([' ', '\t', ';', ','], 2)[0];
            if (id.Length is >= 3 and <= 64 && id.All(c => char.IsAsciiLetterOrDigit(c) || "+/=_-".Contains(c))) uit.Add(id);
        }
        return [.. uit];
    }

    public async Task<int> BijwerkenAsync(string url, CancellationToken ct = default)
    {
        if (!GeldigAdres(url)) throw new BlacklistFout("Vul een geldig http(s)-adres in.");
        string tekst;
        try { tekst = await http.GetStringAsync(url, ct).ConfigureAwait(false); }
        catch (HttpRequestException) { throw new BlacklistFout("De blacklist kon niet worden opgehaald."); }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested) { throw new BlacklistFout("De bron reageert niet."); }
        var ids = Lees(tekst);
        if (ids.Count == 0) throw new BlacklistFout("Geen spotter-ids gevonden; de oude lijst blijft staan.");
        await index.ZetZwartelijstAsync(ids, url, ct).ConfigureAwait(false);
        return ids.Count;
    }
}
