using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Net.Http.Json;
using NZBstreamer.PluginSdk;
using NZBstreamer.Streamer;

var app=Plugin.Bouwer(args).Build().MetHealth();
await StreamerApp.StartAsync(app,app.Services.GetRequiredService<Kern>(),new KodiSpeler());
app.Run();

public sealed partial class KodiSpeler:IStreamerSpeler
{
    private static readonly HttpClient http=new(){Timeout=TimeSpan.FromSeconds(10)};
    public string AdresSleutel=>"kodiAdres";
    public Task TestAsync(StreamerInstellingen i,CancellationToken ct)=>RpcAsync(i,"JSONRPC.Ping",ct);
    public Task VernieuwAsync(StreamerInstellingen i,CancellationToken ct)=>RpcAsync(i,"VideoLibrary.Scan",ct);
    private static async Task RpcAsync(StreamerInstellingen i,string method,CancellationToken ct)
    {
        var basis=i.Lees("kodiAdres").TrimEnd('/');
        if(!Uri.TryCreate(basis+"/jsonrpc",UriKind.Absolute,out var uri)||uri.Scheme is not("http" or "https"))throw new InvalidOperationException("Kodi-adres is ongeldig.");
        using var request=new HttpRequestMessage(HttpMethod.Post,uri){Content=JsonContent.Create(new KodiVerzoek("2.0",method,1),KodiJson.Default.KodiVerzoek)};
        var naam=i.Lees("gebruikersnaam");var wachtwoord=i.Lees("wachtwoord");if(naam.Length>0)request.Headers.Authorization=new AuthenticationHeaderValue("Basic",Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(naam+":"+wachtwoord)));
        using var response=await http.SendAsync(request,ct);if(!response.IsSuccessStatusCode)throw new HttpRequestException($"Kodi gaf HTTP {(int)response.StatusCode} terug.");
        using var body=await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct),cancellationToken:ct);
        if(body.RootElement.TryGetProperty("error",out _))throw new InvalidOperationException("Kodi weigerde de JSON-RPC-opdracht.");
    }
    private sealed record KodiVerzoek(string Jsonrpc,string Method,int Id);
    [JsonSourceGenerationOptions(PropertyNamingPolicy=JsonKnownNamingPolicy.CamelCase)]
    [JsonSerializable(typeof(KodiVerzoek))]
    private sealed partial class KodiJson:JsonSerializerContext;
}
