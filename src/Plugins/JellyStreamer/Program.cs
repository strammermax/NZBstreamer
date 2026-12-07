using NZBstreamer.PluginSdk;
using NZBstreamer.Streamer;

var app=Plugin.Bouwer(args).Build().MetHealth();
await StreamerApp.StartAsync(app,app.Services.GetRequiredService<Kern>(),new JellyfinSpeler());
app.Run();

public sealed class JellyfinSpeler:IStreamerSpeler
{
    private static readonly HttpClient http=new(){Timeout=TimeSpan.FromSeconds(10)};
    public string AdresSleutel=>"jellyfinAdres";
    public Task TestAsync(StreamerInstellingen i,CancellationToken ct)=>VraagAsync(i,"/Users",HttpMethod.Get,ct);
    public Task VernieuwAsync(StreamerInstellingen i,CancellationToken ct)=>VraagAsync(i,"/Library/Refresh",HttpMethod.Post,ct);
    private static async Task VraagAsync(StreamerInstellingen i,string pad,HttpMethod methode,CancellationToken ct)
    {
        var uri=NieuwAdres(i.Lees("jellyfinAdres"),pad);var sleutel=i.Lees("apiSleutel");
        if(string.IsNullOrWhiteSpace(sleutel))throw new InvalidOperationException("Jellyfin API-sleutel ontbreekt.");
        using var v=new HttpRequestMessage(methode,uri);v.Headers.TryAddWithoutValidation("X-Emby-Token",sleutel);
        using var r=await http.SendAsync(v,ct);if(!r.IsSuccessStatusCode)throw new HttpRequestException($"Jellyfin gaf HTTP {(int)r.StatusCode} terug.");
    }
    private static Uri NieuwAdres(string basis,string pad)=>Uri.TryCreate(basis.TrimEnd('/')+pad,UriKind.Absolute,out var u)&&u.Scheme is "http" or "https"?u:throw new InvalidOperationException("Jellyfin-adres is ongeldig.");
}
