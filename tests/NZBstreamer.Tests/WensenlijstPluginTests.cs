using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using NZBstreamer.Core.Plugins;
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
        var factory=new WebApplicationFactory<Program>().WithWebHostBuilder(b=>{b.UseSetting("Data",data);b.UseSetting("SpotSyncMinuten","0");});
        using var client=factory.CreateClient();
        try
        {
            HttpResponseMessage? health=null;
            for(var i=0;i<80;i++){try{health=await client.GetAsync("/api/plugin/wensenlijst/health");if(health.StatusCode==HttpStatusCode.OK)break;}catch(HttpRequestException){}await Task.Delay(100);}
            using(health)Assert.That(health?.StatusCode,Is.EqualTo(HttpStatusCode.OK));

            using var noTmdb=await client.GetAsync("/api/plugin/wensenlijst/zoeken?tekst=Dune");
            Assert.That(noTmdb.StatusCode,Is.EqualTo(HttpStatusCode.OK));
            Assert.That((await noTmdb.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("tmdbBeschikbaar").GetBoolean(),Is.False);

            using var add=await client.PostAsJsonAsync("/api/plugin/wensenlijst/wensen",new {tmdbId=(long?)null,titel="Dune",jaar=2021,soort="film"});
            Assert.That(add.StatusCode,Is.EqualTo(HttpStatusCode.OK));
            using var list=await client.GetAsync("/api/plugin/wensenlijst/wensen");
            var wishes=await list.Content.ReadFromJsonAsync<JsonElement>();
            Assert.That(wishes[0].GetProperty("gevonden").GetBoolean(),Is.False);
            Assert.That((await client.GetFromJsonAsync<JsonElement>("/api/meldingen")).GetProperty("ongelezen").GetInt32(),Is.Zero);
            using var remove=await client.DeleteAsync("/api/plugin/wensenlijst/wensen/"+wishes[0].GetProperty("id").GetInt64());
            Assert.That(remove.StatusCode,Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That((await client.GetFromJsonAsync<JsonElement[]>("/api/plugin/wensenlijst/wensen")),Is.Empty);
        }
        finally
        {
            client.Dispose();await factory.DisposeAsync();Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            for(var i=0;i<20;i++){try{Directory.Delete(data,true);break;}catch(IOException){await Task.Delay(100);}catch(UnauthorizedAccessException){await Task.Delay(100);}}
        }
    }
}
