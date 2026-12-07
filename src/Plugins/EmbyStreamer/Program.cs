using NZBstreamer.PluginSdk;
using NZBstreamer.Streamer;

var app=Plugin.Bouwer(args).Build().MetHealth();
await StreamerApp.StartAsync(app,app.Services.GetRequiredService<Kern>(),new EmbySpeler());
app.Run();

public sealed class EmbySpeler:IStreamerSpeler
{
    private static readonly HttpClient http=new(){Timeout=TimeSpan.FromSeconds(10)};
    public string AdresSleutel=>"embyAdres";
    public Task TestAsync(StreamerInstellingen i,CancellationToken ct)=>VraagAsync(i,"/Users?api_key="+Uri.EscapeDataString(i.Lees("apiSleutel")),HttpMethod.Get,ct);
    public Task VernieuwAsync(StreamerInstellingen i,CancellationToken ct)=>VraagAsync(i,"/Library/Refresh?api_key="+Uri.EscapeDataString(i.Lees("apiSleutel")),HttpMethod.Post,ct);
    private static async Task VraagAsync(StreamerInstellingen i,string path,HttpMethod method,CancellationToken ct)
    {
        if(string.IsNullOrWhiteSpace(i.Lees("apiSleutel")))throw new InvalidOperationException("Emby API-sleutel ontbreekt.");
        if(!Uri.TryCreate(i.Lees("embyAdres").TrimEnd('/')+path,UriKind.Absolute,out var url)||url.Scheme is not("http" or "https"))throw new InvalidOperationException("Emby-adres is ongeldig.");
        using var r=await http.SendAsync(new HttpRequestMessage(method,url),ct);if(!r.IsSuccessStatusCode)throw new HttpRequestException($"Emby gaf HTTP {(int)r.StatusCode} terug.");
    }
}
