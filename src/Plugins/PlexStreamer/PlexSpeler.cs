using System.Net;
using NZBstreamer.Streamer;

namespace NZBstreamer.Plugins.PlexStreamer;

public sealed class PlexSpeler(HttpClient http, StreamerOpslag opslag, PlexVirtueleMap virtueleMap, Func<bool>? koppelingKlaar = null) : IStreamerSpeler
{
    private bool IsGekoppeld => koppelingKlaar?.Invoke() ?? true;
    public string AdresSleutel => "plexAdres";
    public bool VernieuwZonderAdres => true;

    public Task TestAsync(StreamerInstellingen instellingen, CancellationToken ct)
        => VraagAsync(instellingen, "/identity", HttpMethod.Get, ct);

    public async Task VernieuwAsync(StreamerInstellingen instellingen, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(instellingen.Map))
            await virtueleMap.VernieuwAsync(opslag.Lijst(), instellingen.Map, instellingen.ServerAdres, ct);
        if (!IsGekoppeld || string.IsNullOrWhiteSpace(instellingen.Lees("plexAdres"))) return;
        var section = instellingen.Lees("plexOnderdeel");
        if (section.Length is < 1 or > 32 || section.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '-' and not '_'))
            throw new InvalidOperationException("Plex-onderdeel is ongeldig.");
        await VraagAsync(instellingen, $"/library/sections/{Uri.EscapeDataString(section)}/refresh", HttpMethod.Get, ct);
    }

    private async Task VraagAsync(StreamerInstellingen instellingen, string pad, HttpMethod methode, CancellationToken ct)
    {
        var adres = instellingen.Lees("plexAdres").TrimEnd('/');
        var token = instellingen.Lees("plexToken");
        if (!Uri.TryCreate(adres, UriKind.Absolute, out var basis) || basis.Scheme is not ("http" or "https") ||
            !string.IsNullOrEmpty(basis.UserInfo) || !string.IsNullOrEmpty(basis.Query) || !string.IsNullOrEmpty(basis.Fragment))
            throw new InvalidOperationException("Plex-adres is ongeldig.");
        if (string.IsNullOrWhiteSpace(token)) throw new InvalidOperationException("Plex-token ontbreekt.");
        var uri = new Uri(adres + pad + "?X-Plex-Token=" + Uri.EscapeDataString(token));
        using var request = new HttpRequestMessage(methode, uri);
        using var response = await http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            if (response.StatusCode == HttpStatusCode.NotFound && pad.StartsWith("/library/sections/", StringComparison.Ordinal))
                throw new InvalidOperationException("Het ingestelde Plex-bibliotheekonderdeel is niet gevonden. Controleer het onderdeelnummer.");
            throw new HttpRequestException($"Plex gaf HTTP {(int)response.StatusCode} terug.", null, response.StatusCode);
        }
    }
}
