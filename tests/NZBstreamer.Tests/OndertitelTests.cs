using NZBstreamer.Core.Streamen;

namespace NZBstreamer.Tests;

public class OndertitelTests
{
    [TestCase("Film.2020.NL.srt", "nl", "Nederlands")]
    [TestCase("Film.2020.dut.forced.srt", "nl", "Nederlands (geforceerd)")]
    [TestCase("Film_2020_English.srt", "en", "Engels")]
    [TestCase("Film.2020.srt", null, "Film.2020")]
    public void Taal_UitDeNaam(string naam, string? taal, string label)
    {
        var o = Ondertitels.Maak(naam);
        Assert.That((o.Taal, o.Label), Is.EqualTo((taal, label)));
    }

    [Test]
    public void SrtNaarVtt()
    {
        var vtt = Ondertitels.NaarVtt("\uFEFF1\r\n00:00:01,000 --> 00:00:02,500\r\nRegel\r\n\r\n2\r\n01:02:03,004 --> 01:02:04,000\r\nNog een\r\n");
        Assert.That(vtt, Is.EqualTo("WEBVTT\n\n1\n00:00:01.000 --> 00:00:02.500\nRegel\n\n2\n01:02:03.004 --> 01:02:04.000\nNog een\n"));
        Assert.That(Ondertitels.NaarVtt("WEBVTT\n\nx"), Is.EqualTo("WEBVTT\n\nx"));
    }

    [Test]
    public void Tekst_Utf8EnLatin1()
    {
        Assert.That(Ondertitels.Tekst([0xEF, 0xBB, 0xBF, .. "é"u8.ToArray()]), Is.EqualTo("é"));
        Assert.That(Ondertitels.Tekst([0xE9]), Is.EqualTo("é"), "Latin-1");
    }
}

public class MovieHashTests
{
    [Test]
    public async Task Hash_IsGroottePlusSomVanBeginEnEind()
    {
        var data = new byte[200_000];
        BitConverter.GetBytes(5UL).CopyTo(data, 0);                 // begin: 5
        BitConverter.GetBytes(7UL).CopyTo(data, 200_000 - 8);       // eind: 7
        BitConverter.GetBytes(ulong.MaxValue).CopyTo(data, 8);      // overloop: -1
        var h = await MovieHash.BerekenAsync(new MemoryStream(data));
        Assert.That(h, Is.EqualTo((200_000UL + 5 + 7 - 1).ToString("x16")));
        Assert.That(await MovieHash.BerekenAsync(new MemoryStream(new byte[1000])), Is.Null, "te klein");
    }
}
