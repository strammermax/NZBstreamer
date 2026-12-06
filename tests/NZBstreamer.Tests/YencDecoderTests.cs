using System.Text;
using NZBstreamer.Core.Yenc;

namespace NZBstreamer.Tests;

public class YencDecoderTests
{
    /// <summary>Eenvoudige yEnc-encoder voor de tests (128 tekens per regel, kritieke tekens ge-escaped).</summary>
    internal static byte[] Encodeer(byte[] data, string naam, int deel = 1, long begin = 1, long? totaal = null, bool metCrc = true)
    {
        var sb = new MemoryStream();
        void Schrijf(string s) => sb.Write(Encoding.ASCII.GetBytes(s));
        var grootte = totaal ?? data.Length;
        Schrijf(deel > 1 || grootte != data.Length
            ? $"=ybegin part={deel} line=128 size={grootte} name={naam}\r\n=ypart begin={begin} end={begin + data.Length - 1}\r\n"
            : $"=ybegin line=128 size={grootte} name={naam}\r\n");
        var kolom = 0;
        foreach (var b in data)
        {
            var e = (byte)(b + 42);
            if (e is 0 or 10 or 13 or 61 || (kolom == 0 && e is 9 or 32 or 46) || (kolom == 127 && e is 9 or 32))
            {
                sb.WriteByte((byte)'=');
                kolom++;
                e = (byte)(e + 64);
            }
            sb.WriteByte(e);
            if (++kolom >= 128)
            {
                Schrijf("\r\n");
                kolom = 0;
            }
        }
        if (kolom > 0) Schrijf("\r\n");
        var crc = Crc32.Bereken(data).ToString("x8");
        Schrijf(metCrc ? $"=yend size={data.Length} part={deel} pcrc32={crc}\r\n" : $"=yend size={data.Length}\r\n");
        return sb.ToArray();
    }

    [Test]
    public void AlleBytewaarden_KomenOngeschondenTerug()
    {
        var data = Enumerable.Range(0, 256 * 40).Select(i => (byte)i).ToArray();
        var doel = new byte[data.Length];
        var deel = YencDecoder.Decodeer(Encodeer(data, "film.mkv"), doel, out var n);
        Assert.Multiple(() =>
        {
            Assert.That(n, Is.EqualTo(data.Length));
            Assert.That(doel, Is.EqualTo(data));
            Assert.That(deel.Naam, Is.EqualTo("film.mkv"));
            Assert.That(deel.Crc, Is.Not.Null);
        });
    }

    [Test]
    public void WillekeurigeData_RondReis([Values(1, 1000, 716_800)] int grootte)
    {
        var data = new byte[grootte];
        new Random(grootte).NextBytes(data);
        var doel = new byte[grootte];
        YencDecoder.Decodeer(Encodeer(data, "x.rar"), doel, out var n);
        Assert.That(doel.AsSpan(0, n).SequenceEqual(data), Is.True);
    }

    [Test]
    public void Multipart_LeestBeginEnEinde()
    {
        var data = new byte[500];
        new Random(7).NextBytes(data);
        var deel = YencDecoder.Decodeer(Encodeer(data, "film.part01.rar", deel: 3, begin: 1001, totaal: 50_000), new byte[600], out _);
        Assert.Multiple(() =>
        {
            Assert.That(deel.Deel, Is.EqualTo(3));
            Assert.That(deel.Begin, Is.EqualTo(1001));
            Assert.That(deel.Einde, Is.EqualTo(1500));
            Assert.That(deel.TotaleGrootte, Is.EqualTo(50_000));
            Assert.That(deel.Naam, Is.EqualTo("film.part01.rar"));
        });
    }

    [Test]
    public void BeschadigdeData_GeeftCrcFout()
    {
        var data = new byte[2000];
        new Random(1).NextBytes(data);
        var artikel = Encodeer(data, "x.bin");
        var p = Array.IndexOf(artikel, (byte)'\n') + 10;            // ergens in de eerste dataregel
        artikel[p] = artikel[p] == (byte)'A' ? (byte)'B' : (byte)'A';
        Assert.Throws<YencFout>(() => YencDecoder.Decodeer(artikel, new byte[4000], out _));
    }

    [Test]
    public void AfgekaptArtikel_GeeftFout()
    {
        var artikel = Encodeer(new byte[300], "x.bin");
        var afgekapt = artikel.AsSpan(0, artikel.Length - 40).ToArray();   // =yend ontbreekt
        Assert.Throws<YencFout>(() => YencDecoder.Decodeer(afgekapt, new byte[400], out _));
    }

    [Test]
    public void ZonderCrc_WordtAlleenDeLengteGecontroleerd()
    {
        var data = new byte[100];
        var deel = YencDecoder.Decodeer(Encodeer(data, "x.bin", metCrc: false), new byte[100], out var n);
        Assert.Multiple(() =>
        {
            Assert.That(n, Is.EqualTo(100));
            Assert.That(deel.Crc, Is.Null);
        });
    }

    [Test]
    public void Crc32_BekendeWaarde()
        => Assert.That(Crc32.Bereken("123456789"u8), Is.EqualTo(0xCBF43926u));
}
