using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using NZBstreamer.Core.Rar;

namespace NZBstreamer.Tests;

/// <summary>RAR5 met wachtwoord ("test"): alleen data versleuteld (-p) en ook headers versleuteld (-hp).</summary>
public class RarWachtwoordTests
{
    private static byte[] Kort => Enumerable.Range(0, 1024).Select(i => (byte)((i * 17 + (i >> 8)) % 251)).ToArray();

    private static Stream[] Open(string archief, [CallerFilePath] string pad = "")
        => [File.OpenRead(Path.Combine(Path.GetDirectoryName(pad)!, "testdata", "rar", archief + ".rar"))];

    private static async Task<byte[]> LeesAlles(Stream s)
    {
        var uit = new MemoryStream();
        await s.CopyToAsync(uit, 100);                              // kleine buffer: veel losse, niet-uitgelijnde lezingen
        return uit.ToArray();
    }

    [TestCase("r5-encrypted-data")]
    [TestCase("r5-encrypted")]
    public async Task GoedWachtwoord_GeeftOriginele(string archief)
    {
        var v = Open(archief);
        try
        {
            var item = (await RarArchief.LeesAsync(v, "test", CancellationToken.None)).Items.Single();
            await using var s = RarStream.Open(item, v, "test");
            Assert.Multiple(async () =>
            {
                Assert.That(item.Naam, Is.EqualTo("beelden/kort.mkv"));
                Assert.That(s.Length, Is.EqualTo(1024));
                Assert.That(await LeesAlles(s), Is.EqualTo(Kort));
            });
        }
        finally { foreach (var x in v) x.Dispose(); }
    }

    [Test]
    public async Task DataVersleuteld_FoutWachtwoord_GeeftWachtwoordFout()
    {
        var v = Open("r5-encrypted-data");
        try
        {
            var item = (await RarArchief.LeesAsync(v)).Items.Single();
            Assert.That(() => RarStream.Open(item, v, "fout"), Throws.TypeOf<RarWachtwoordFout>());
            Assert.That(() => RarStream.Open(item, v), Throws.InstanceOf<RarWachtwoordNodig>());
        }
        finally { foreach (var x in v) x.Dispose(); }
    }

    [Test]
    public void HeadersVersleuteld_ZonderOfFoutWachtwoord()
    {
        var v = Open("r5-encrypted");
        try
        {
            Assert.That(async () => await RarArchief.LeesAsync(v), Throws.InstanceOf<RarWachtwoordNodig>());
            Assert.That(async () => await RarArchief.LeesAsync(v, "fout", CancellationToken.None), Throws.TypeOf<RarWachtwoordFout>());
        }
        finally { foreach (var x in v) x.Dispose(); }
    }

    [Test]
    public void Pbkdf2_KomtOvereenMetDotNet()
    {
        var zout = RandomNumberGenerator.GetBytes(16);
        var (sleutel, _) = RarSleutel.Pbkdf2(Encoding.UTF8.GetBytes("geheim"), zout, 1 << 10);
        Assert.That(sleutel, Is.EqualTo(Rfc2898DeriveBytes.Pbkdf2("geheim"u8, zout, 1 << 10, HashAlgorithmName.SHA256, 32)));
    }

    [Test]
    public async Task AesStream_ZoekenOpWillekeurigePosities()
    {
        var data = new byte[100_003];
        new Random(9).NextBytes(data);
        var sleutel = RandomNumberGenerator.GetBytes(32);
        var iv = RandomNumberGenerator.GetBytes(16);
        using var aes = Aes.Create();
        aes.Key = sleutel;
        var opgevuld = new byte[(data.Length + 15) / 16 * 16];
        data.CopyTo(opgevuld, 0);
        var versleuteld = aes.EncryptCbc(opgevuld, iv, PaddingMode.None);
        await using var s = new AesLeesStream(new MemoryStream(versleuteld), sleutel, iv, data.Length);
        var r = new Random(3);
        for (var i = 0; i < 200; i++)
        {
            var waar = r.Next(data.Length);
            var buf = new byte[r.Next(1, 70_000)];
            s.Position = waar;
            var n = i % 2 == 0 ? await s.ReadAsync(buf) : s.Read(buf);
            Assert.That(buf.AsSpan(0, n).SequenceEqual(data.AsSpan(waar, n)), Is.True, $"positie {waar}");
            Assert.That(n, Is.GreaterThan(0));
        }
        s.Position = data.Length;
        Assert.That(await s.ReadAsync(new byte[10]), Is.EqualTo(0));
    }
}
