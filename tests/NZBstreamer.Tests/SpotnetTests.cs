using System.Security.Cryptography;
using System.Text;
using NZBstreamer.Core.Nntp;
using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Tests;

public class SpotnetTests
{
    private static string NaarSpotBase64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace("/", "-s").Replace("+", "-p");

    [Test]
    public void SpotBase64_HeenEnTerug()
    {
        var b = RandomNumberGenerator.GetBytes(50);
        Assert.That(SpotFormaat.Base64Bytes(NaarSpotBase64(b)), Is.EqualTo(b));
    }

    [Test]
    public void Ontsnap_ZetSpotnetCodesTerug()
        => Assert.That(SpotFormaat.Ontsnap("a=Cb=Bc=Ad=D"), Is.EqualTo("a\nb\rc\0d="));

    [TestCase("a9b4d15z0", new[] { "a9", "b4", "d15", "z0" })]
    [TestCase("a09b04c00d05d15d11", new[] { "a9", "b4", "c0", "d5", "d15", "d11" })]
    [TestCase("A1x7B2", new[] { "a1", "b2" })]
    [TestCase("", new string[0])]
    public void SubCats_BeideFormaten(string lijst, string[] verwacht)
        => Assert.That(SpotKopLezer.SubCats(lijst), Is.EqualTo(verwacht));

    [Test]
    public void Rsa_ControleertPkcs1Sha1()
    {
        using var rsa = RSA.Create(1024);
        var bericht = Encoding.Latin1.GetBytes("Hallo spot");
        var h = rsa.SignData(bericht, HashAlgorithmName.SHA1, RSASignaturePadding.Pkcs1);
        var p = rsa.ExportParameters(false);
        var fout = (byte[])h.Clone();
        fout[^1] ^= 1;
        Assert.Multiple(() =>
        {
            Assert.That(SpotRsa.Controleer(bericht, h, p.Modulus!, p.Exponent!), Is.True);
            Assert.That(SpotRsa.Controleer(bericht, fout, p.Modulus!, p.Exponent!), Is.False);
            Assert.That(SpotRsa.Controleer("Andere tekst"u8.ToArray(), h, p.Modulus!, p.Exponent!), Is.False);
        });
    }

    /// <summary>Maakt een From-header zoals een Spotnet-ondertekenserver dat doet, met een eigen testsleutel als keyid 2.</summary>
    private static (string Van, Dictionary<int, string> Sleutels) Ondertekend(string titel, string poster, string velden)
    {
        using var rsa = RSA.Create(1024);
        var h = rsa.SignData(Encoding.Latin1.GetBytes(titel + velden + poster), HashAlgorithmName.SHA1, RSASignaturePadding.Pkcs1);
        var van = $"{poster} <abc@{velden}.{NaarSpotBase64(h)}>";
        return (van, new() { [2] = Convert.ToBase64String(rsa.ExportParameters(false).Modulus!) });
    }

    [Test]
    public void SpotKop_Ondertekend_WordtGelezenEnGeverifieerd()
    {
        var (van, sleutels) = Ondertekend("Een Film (2024) 1080p", "Spotter", "12a9b4d15z0.4294967296.x.1700000000.0.0");
        var kop = SpotKopLezer.Lees("Een Film (2024) 1080p | tag1", van, DateTimeOffset.FromUnixTimeSeconds(1700000000), "<abc@spot.net>", sleutels);
        Assert.That(kop, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(kop!.Geverifieerd, Is.True);
            Assert.That(kop.Titel, Is.EqualTo("Een Film (2024) 1080p"));
            Assert.That(kop.Tag, Is.EqualTo("tag1"));
            Assert.That(kop.Poster, Is.EqualTo("Spotter"));
            Assert.That(kop.Categorie, Is.Zero);
            Assert.That(kop.KeyId, Is.EqualTo(2));
            Assert.That(kop.SubCats, Is.EqualTo(new[] { "a9", "b4", "d15", "z0" }));
            Assert.That(kop.Grootte, Is.EqualTo(4294967296L));
            Assert.That(kop.MessageId, Is.EqualTo("abc@spot.net"));
        });
    }

    [Test]
    public void SpotKop_AangepasteTitel_NietGeverifieerd()
    {
        var (van, sleutels) = Ondertekend("Echt", "Spotter", "12a9.100.x.1700000000.0.0");
        var kop = SpotKopLezer.Lees("Nep", van, DateTimeOffset.FromUnixTimeSeconds(1700000000), "abc@spot.net", sleutels);
        Assert.That(kop?.Geverifieerd, Is.False);
    }

    [Test]
    public void SpotKop_EchteSleutelsZijnGeldigeRsaModuli()
    {
        foreach (var (id, m) in SpotKopLezer.Sleutels)
            Assert.That(Convert.FromBase64String(m), Has.Length.EqualTo(48), $"keyid {id}");     // 384 bits
    }

    [TestCase("Geen spot <iemand@example.com>")]
    [TestCase("Zonder adres")]
    [TestCase("X <a@12a9.100>")]
    public void SpotKop_GeenSpot_GeeftNull(string van)
        => Assert.That(SpotKopLezer.Lees("Titel", van, DateTimeOffset.UnixEpoch, "a@b", new Dictionary<int, string>()), Is.Null);

    [Test]
    public async Task Overzicht_GroupEnXover()
    {
        await using var server = new NepNewsserver();
        server.Groepen["free.pt"] = new SortedDictionary<long, string[]>
        {
            [10] = ["Film één", "Spotter <a@12a9.100.x.1.0.0.sig>", "Tue, 14 Nov 2023 22:13:20 +0000", "<m10@spot.net>"],
            [11] = ["Film twee", "Spotter <a@12a9.100.x.1.0.0.sig>", "Tue, 14 Nov 2023 22:13:20 +0000", "<m11@spot.net>"],
            [12] = ["Film drie", "Spotter <a@12a9.100.x.1.0.0.sig>", "Tue, 14 Nov 2023 22:13:20 +0000", "<m12@spot.net>"],
        };
        await using var pool = new NntpPool(new NntpInstellingen("127.0.0.1", server.Poort, false, null, null, 2));
        var (laag, hoog) = await pool.GroepAsync("free.pt");
        var regels = await pool.OverzichtAsync("free.pt", 11, 12);
        Assert.Multiple(() =>
        {
            Assert.That((laag, hoog), Is.EqualTo((10L, 12L)));
            Assert.That(regels.Select(r => r.Nummer), Is.EqualTo(new[] { 11L, 12L }));
            Assert.That(regels[0].Onderwerp, Is.EqualTo("Film twee"));
            Assert.That(regels[1].MessageId, Is.EqualTo("<m12@spot.net>"));
        });
    }
}
