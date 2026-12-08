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

    [Test]
    public async Task UitgepakteSrt_WordtVeiligAlsVttGelezen()
    {
        var map = Path.Combine(Path.GetTempPath(), "nzb-ondertitel-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(map);
        try
        {
            var pad = Path.Combine(map, "Subs", "Film.nl.srt");
            Directory.CreateDirectory(Path.GetDirectoryName(pad)!);
            await File.WriteAllTextAsync(pad, "1\n00:00:01,000 --> 00:00:02,000\nHallo\n");
            var vtt = await Ondertitels.AlsVttUitBestandAsync(pad);
            Assert.That(vtt, Does.StartWith("WEBVTT"));
            Assert.That(vtt, Does.Contain("Hallo"));
            Assert.That(await Ondertitels.AlsVttUitBestandAsync(Path.Combine(map, "video.mkv")), Is.Null);
            await File.WriteAllBytesAsync(Path.Combine(map, "oversized.nl.srt"), new byte[Ondertitels.MaxGrootte + 1]);
            Assert.That(await Ondertitels.AlsVttUitBestandAsync(Path.Combine(map, "oversized.nl.srt")), Is.Null);
        }
        finally { Directory.Delete(map, recursive: true); }
    }

    [Test]
    public async Task IngebouwdeTekstsporen_WordenGesorteerdEnNaarVttOmgezet()
    {
        var ffmpeg = NZBstreamer.Core.Downloaden.Programma.Zoek(["ffmpeg"], []);
        var ffprobe = IngebouwdeOndertitels.ZoekProbe();
        if (ffmpeg is null || ffprobe is null) Assert.Ignore("ffmpeg/ffprobe is niet beschikbaar.");
        var map = Path.Combine(Path.GetTempPath(), "nzb-sporen-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(map);
        try
        {
            var nl = Path.Combine(map, "nl.srt");
            var en = Path.Combine(map, "en.srt");
            var mkv = Path.Combine(map, "proef.mkv");
            await File.WriteAllTextAsync(nl, "1\n00:00:00,000 --> 00:00:01,000\nHallo\n");
            await File.WriteAllTextAsync(en, "1\n00:00:00,000 --> 00:00:01,000\nHello\n");
            var (code, output) = await NZBstreamer.Core.Downloaden.Programma.DraaiAsync(ffmpeg!, ["-hide_banner", "-loglevel", "error", "-y", "-f", "lavfi", "-i", "color=c=black:s=160x90:d=2", "-i", nl, "-i", en,
                "-map", "0:v", "-map", "1:0", "-map", "2:0", "-c:v", "mpeg4", "-c:s", "srt", "-metadata:s:s:0", "language=nld", "-metadata:s:s:0", "title=Nederlands", "-metadata:s:s:1", "language=eng", "-metadata:s:s:1", "title=English", "-shortest", mkv], CancellationToken.None);
            Assert.That(code, Is.Zero, output);

            var sporen = await IngebouwdeOndertitels.LijstAsync(mkv, ffprobe!, CancellationToken.None);
            Assert.That(sporen.Select(s => s.Taal), Is.EqualTo(new[] { "nl", "en" }));
            var vtt = await IngebouwdeOndertitels.AlsVttAsync(mkv, sporen[0].Nr, ffmpeg!, CancellationToken.None);
            Assert.That(vtt, Does.StartWith("WEBVTT"));
            Assert.That(vtt, Does.Contain("Hallo"));
            Assert.That(await IngebouwdeOndertitels.AlsVttAsync(mkv, 99, ffmpeg!, CancellationToken.None), Is.Null);
        }
        finally { Directory.Delete(map, recursive: true); }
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
