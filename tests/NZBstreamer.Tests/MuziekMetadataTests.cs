extern alias muziek;
using System.Net;
using System.Net.Http.Headers;
using System.Text;

public class MuziekMetadataTests
{
    [Test]
    public void LeestTagsViaHttpBereikenEnGeeftBestandsnaamTerugBijOngeldigeAudio()
    {
        var buffer=new byte[44+16_000];Encoding.ASCII.GetBytes("RIFF").CopyTo(buffer,0);BitConverter.GetBytes(buffer.Length-8).CopyTo(buffer,4);Encoding.ASCII.GetBytes("WAVEfmt ").CopyTo(buffer,8);BitConverter.GetBytes(16).CopyTo(buffer,16);BitConverter.GetBytes((short)1).CopyTo(buffer,20);BitConverter.GetBytes((short)1).CopyTo(buffer,22);BitConverter.GetBytes(8000).CopyTo(buffer,24);BitConverter.GetBytes(16000).CopyTo(buffer,28);BitConverter.GetBytes((short)2).CopyTo(buffer,32);BitConverter.GetBytes((short)16).CopyTo(buffer,34);Encoding.ASCII.GetBytes("data").CopyTo(buffer,36);BitConverter.GetBytes(16_000).CopyTo(buffer,40);
        var pad=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".wav");
        try
        {
            File.WriteAllBytes(pad,buffer);
            using(var file=TagLib.File.Create(pad)){file.Tag.Title="Testnummer";file.Tag.Performers=["Voorbeeldartiest"];file.Tag.Album="Testalbum";file.Tag.Year=2024;file.Save();}
            var bytes=File.ReadAllBytes(pad);
            using var http=new HttpClient(new BereikHandler(bytes));
            var tags=muziek::MuziekMetadata.Lees(http,"https://example.test/stream?bestand=test.wav","test", "test.wav");
            Assert.That(tags.Titel,Is.EqualTo("Testnummer"));Assert.That(tags.Artiest,Is.EqualTo("Voorbeeldartiest"));Assert.That(tags.Album,Is.EqualTo("Testalbum"));Assert.That(tags.Jaar,Is.EqualTo(2024));Assert.That(tags.DuurSec,Is.EqualTo(1));
            var fallback=muziek::MuziekMetadata.Lees(http,"https://example.test/stream?bestand=kapot.mp3","kapot","kapot.mp3");
            Assert.That(fallback.Titel,Is.EqualTo("kapot"));Assert.That(fallback.Artiest,Is.Null);
        }
        finally{File.Delete(pad);}
    }

    private sealed class BereikHandler(byte[] inhoud):HttpMessageHandler
    {
        protected override HttpResponseMessage Send(HttpRequestMessage request,CancellationToken ct)=>Antwoord(request);
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
            =>Task.FromResult(Antwoord(request));
        private HttpResponseMessage Antwoord(HttpRequestMessage request){var r=request.Headers.Range!.Ranges.Single();var start=(int)r.From!.Value;var end=(int)Math.Min(r.To!.Value,inhoud.Length-1);var data=inhoud[start..(end+1)];var response=new HttpResponseMessage(HttpStatusCode.PartialContent){Content=new ByteArrayContent(data)};response.Content.Headers.ContentRange=new ContentRangeHeaderValue(start,end,inhoud.Length);return response;}
    }
}
