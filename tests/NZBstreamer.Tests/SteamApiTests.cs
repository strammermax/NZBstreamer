using System.Net;
using System.Text;
using NZBstreamer.Core.Metadata;

namespace NZBstreamer.Tests;

public class SteamApiTests
{
    [Test]
    public async Task GebruiktOfficieleApiVoorAppIdDetailsBeoordelingenEnScreenshotsEnCachet()
    {
        var data=Directory.CreateTempSubdirectory("steam-api-").FullName;
        try
        {
            var handler=new NepSteamHandler();var api=new SteamApi(data,new HttpClient(handler));
            var info=await api.ZoekAsync("Portal 2",null,"key-geheim");
            Assert.That(info,Is.Not.Null);
            Assert.Multiple(()=>{Assert.That(info!.AppId,Is.EqualTo(620));Assert.That(info.Score,Is.EqualTo(98));Assert.That(info.Stemmen,Is.EqualTo(1000));Assert.That(info.Screenshots,Has.Count.EqualTo(1));});
            Assert.That(handler.Vragen,Has.Count.EqualTo(3));
            var again=await api.ZoekAsync("andere titel",620,"key-geheim");
            Assert.That(again,Is.EqualTo(info));Assert.That(handler.Vragen,Has.Count.EqualTo(3));
            Assert.That(handler.Vragen[0].Query,Does.Contain("key-geheim"));
        }
        finally{Directory.Delete(data,true);}
    }

    [Test]
    public async Task OntbrekendeSleutelGeeftVeiligeFoutEnOnbekendeTitelGeenTreffer()
    {
        var data=Directory.CreateTempSubdirectory("steam-empty-").FullName;
        try
        {
            var handler=new NepSteamHandler();var api=new SteamApi(data,new HttpClient(handler));
            var ex=Assert.ThrowsAsync<SteamApiFout>(async()=>await api.ZoekAsync("Portal 2",null,""));
            Assert.That(ex!.Message,Does.Not.Contain("key-geheim"));
            Assert.That(await api.ZoekAsync("Onbekend spel",null,"key-geheim"),Is.Null);
            Assert.That(handler.Vragen,Has.Count.EqualTo(1));
        }
        finally{Directory.Delete(data,true);}
    }

    private sealed class NepSteamHandler:HttpMessageHandler
    {
        public List<Uri> Vragen {get;}=[];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken ct)
        {
            var u=req.RequestUri!;Vragen.Add(u);string json;
            if(u.Host=="api.steampowered.com")json="""{"applist":{"apps":[{"appid":620,"name":"Portal 2"}]}}""";
            else if(u.AbsolutePath.Contains("appdetails"))json="""{"620":{"success":true,"data":{"name":"Portal 2","screenshots":[{"path_full":"https://cdn.example/1.jpg"},{"path_full":"http://bad.example/x.jpg"}]}}}""";
            else if(u.AbsolutePath.Contains("appreviews"))json="""{"query_summary":{"total_positive":980,"total_negative":20}}""";
            else return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(json,Encoding.UTF8,"application/json")});
        }
    }
}
