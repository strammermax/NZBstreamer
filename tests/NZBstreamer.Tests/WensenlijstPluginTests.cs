using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using NZBstreamer.Core.Plugins;
using NZBstreamer.Core.Instellingen;
using NZBstreamer.Server;

namespace NZBstreamer.Tests;

public sealed class WensenlijstPluginTests
{
    // Debug of Release, net als de test zelf (…/bin/<configuratie>/net10.0).
    private static string Configuratie => new DirectoryInfo(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory)).Parent!.Name;

    private static string Root()
    {
        var dir=new DirectoryInfo(AppContext.BaseDirectory);
        while(dir is not null&&!File.Exists(Path.Combine(dir.FullName,"NZBstreamer.slnx")))dir=dir.Parent;
        return dir!.FullName;
    }
    private static void Copy(string from,string to)
    {
        Directory.CreateDirectory(to);
        foreach(var file in Directory.GetFiles(from))File.Copy(file,Path.Combine(to,Path.GetFileName(file)),true);
        foreach(var dir in Directory.GetDirectories(from))Copy(dir,Path.Combine(to,Path.GetFileName(dir)));
    }

    [Test]
    public async Task ZoektVoegtToeEnMeldtExacteTreffers()
    {
        var data=Directory.CreateTempSubdirectory("wensenlijst-plugin-").FullName;
        var plugin=Path.Combine(data,"plugins","wensenlijst");
        Copy(Path.Combine(Root(),"src","Plugins","Wensenlijst","bin",Configuratie,"net10.0"),plugin);
        var basis=new WebApplicationFactory<Program>().WithWebHostBuilder(b=>{b.UseSetting("Data",data);b.UseSetting("SpotSyncMinuten","0");});
        int poort;
        using(var listener=new System.Net.Sockets.TcpListener(IPAddress.Loopback,0)){listener.Start();poort=((IPEndPoint)listener.LocalEndpoint).Port;}
        var factory=basis.WithWebHostBuilder(b=>b.UseSetting("urls",$"http://127.0.0.1:{poort}"));
        factory.UseKestrel(poort);
        factory.ClientOptions.BaseAddress=new Uri($"http://127.0.0.1:{poort}");
        factory.StartServer();
        var instellingen=factory.Services.GetRequiredService<InstellingenOpslag>();
        instellingen.Bewaar(instellingen.LeesInstellingen(),new Geheimen());
        Assert.That(string.IsNullOrWhiteSpace(instellingen.LeesGeheimen().TmdbSleutel),Is.True);
        using var client=factory.CreateClient();
        try
        {
            HttpResponseMessage? health=null;
            for(var i=0;i<80;i++){try{health=await client.GetAsync("/api/plugin/wensenlijst/health");if(health.StatusCode==HttpStatusCode.OK)break;}catch(HttpRequestException){}await Task.Delay(100);}
            using(health)Assert.That(health?.StatusCode,Is.EqualTo(HttpStatusCode.OK));

            using var noTmdb=await client.GetAsync("/api/plugin/wensenlijst/zoeken?tekst=Dune");
            Assert.That(noTmdb.StatusCode,Is.EqualTo(HttpStatusCode.Conflict),await noTmdb.Content.ReadAsStringAsync());
            var ontbrekendeSleutel=await noTmdb.Content.ReadFromJsonAsync<JsonElement>();
            Assert.That(ontbrekendeSleutel.EnumerateObject().Select(x=>x.Name),Is.EquivalentTo(new[]{"melding"}));

            using var add=await client.PostAsJsonAsync("/api/plugin/wensenlijst/wensen",new {tmdbId=(long?)null,titel="Dune",jaar=2021,soort="film"});
            Assert.That(add.StatusCode,Is.EqualTo(HttpStatusCode.Created));
            var created=await add.Content.ReadFromJsonAsync<JsonElement>();
            Assert.That(created.GetProperty("status").GetString(),Is.EqualTo("gezocht"));
            Assert.That(created.GetProperty("spot").ValueKind,Is.EqualTo(JsonValueKind.Null));
            Assert.That(created.GetProperty("toegevoegd").ValueKind,Is.EqualTo(JsonValueKind.String));
            Assert.That(created.GetProperty("minResolutie").ValueKind,Is.EqualTo(JsonValueKind.Null));
            Assert.That(created.TryGetProperty("gevonden",out _),Is.False);
            using var duplicate=await client.PostAsJsonAsync("/api/plugin/wensenlijst/wensen",new {tmdbId=(long?)null,titel="Dune",jaar=2021,soort="film"});
            Assert.That(duplicate.StatusCode,Is.EqualTo(HttpStatusCode.OK));
            using var list=await client.GetAsync("/api/plugin/wensenlijst/wensen");
            var wishes=await list.Content.ReadFromJsonAsync<JsonElement>();
            Assert.That(wishes[0].GetProperty("status").GetString(),Is.EqualTo("gezocht"));
            Assert.That((await client.GetFromJsonAsync<JsonElement>("/api/meldingen")).GetProperty("ongelezen").GetInt32(),Is.Zero);
            var autoDefault=await client.GetFromJsonAsync<JsonElement>("/api/plugin/wensenlijst/automatisch");Assert.That(autoDefault.GetProperty("aan").GetBoolean(),Is.False);
            using var auto=await client.PutAsJsonAsync("/api/plugin/wensenlijst/automatisch",new{aan=true,minimumResolutie=1080});
            Assert.That(auto.StatusCode,Is.EqualTo(HttpStatusCode.OK));
            Assert.That((await auto.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("aan").GetBoolean(),Is.True);
            using var geenUpgrade=await client.PostAsJsonAsync($"/api/plugin/wensenlijst/wensen/{wishes[0].GetProperty("id").GetInt64()}/upgrade",new{minimumResolutie=1080});
            Assert.That(geenUpgrade.StatusCode,Is.EqualTo(HttpStatusCode.Conflict));
            using var onbekendeTaak=await client.GetAsync("/api/plugin/wensenlijst/upgrades/onbekend");
            Assert.That(onbekendeTaak.StatusCode,Is.EqualTo(HttpStatusCode.NotFound));
            using var remove=await client.DeleteAsync("/api/plugin/wensenlijst/wensen/"+wishes[0].GetProperty("id").GetInt64());
            Assert.That(remove.StatusCode,Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That((await client.GetFromJsonAsync<JsonElement[]>("/api/plugin/wensenlijst/wensen")),Is.Empty);
            using var serie=await client.PostAsJsonAsync("/api/plugin/wensenlijst/wensen",new {tmdbId=(long?)null,titel="The Show",soort="serie"});
            var serieJson=await serie.Content.ReadFromJsonAsync<JsonElement>();var serieId=serieJson.GetProperty("id").GetInt64();
            using var volgen=await client.PutAsJsonAsync($"/api/plugin/wensenlijst/volgen/{serieId}",new { aan=true });
            Assert.That(volgen.StatusCode,Is.EqualTo(HttpStatusCode.OK));
            Assert.That((await volgen.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("aan").GetBoolean(),Is.True);
            Assert.That((await client.GetFromJsonAsync<JsonElement>($"/api/plugin/wensenlijst/volgen/{serieId}")).GetProperty("afleveringen").GetArrayLength(),Is.Zero);
        }
        finally
        {
            client.Dispose();await factory.DisposeAsync();Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            for(var i=0;i<20;i++){try{Directory.Delete(data,true);break;}catch(IOException){await Task.Delay(100);}catch(UnauthorizedAccessException){await Task.Delay(100);}}
        }
    }
}
