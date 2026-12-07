using System.Runtime.CompilerServices;
using NZBstreamer.Core.Nntp;
using NZBstreamer.Core.Nzb;
using NZBstreamer.Core.Rar;
using NZBstreamer.Core.Streamen;
using NZBstreamer.Core.Yenc;

namespace NZBstreamer.Tests;

public sealed class RarStreamTests
{
    [TestCase("r4-single", "beelden/kort.mkv", 1024)]
    [TestCase("r5-single", "beelden/kort.mkv", 1024)]
    [TestCase("r4-multi", "beelden/film-\u03a9.mkv", 61000)]
    [TestCase("r5-multi", "beelden/film-\u03a9.mkv", 61000)]
    public async Task NamenUitAlleenHetEersteVolume(string archief, string naam, int lengte)
    {
        using var volumes = OpenVolumes(archief);
        var namen = await RarArchief.NamenAsync(volumes.Streams[0], null);
        Assert.That(namen, Is.EqualTo(new[] { new RarNaam(naam, lengte, false) }));
    }

    [TestCase("r4-single", "beelden/kort.mkv", 1024, 1)]
    [TestCase("r5-single", "beelden/kort.mkv", 1024, 1)]
    [TestCase("r4-multi", "beelden/film-\u03a9.mkv", 61000, 3)]
    [TestCase("r5-multi", "beelden/film-\u03a9.mkv", 61000, 3)]
    public async Task LeestEchteArchievenEnZoektOverVolumegrenzen(string archief, string naam, int lengte, int minimaal)
    {
        using var volumes = OpenVolumes(archief);
        var item = (await RarArchief.LeesAsync(volumes.Streams)).Items.Single();
        Assert.Multiple(() =>
        {
            Assert.That(item.Naam, Is.EqualTo(naam));
            Assert.That(item.Grootte, Is.EqualTo(lengte));
            Assert.That(item.Opgeslagen, Is.True);
            Assert.That(item.Versleuteld, Is.False);
            Assert.That(item.Stukken, Has.Count.GreaterThanOrEqualTo(minimaal));
        });

        using var stream = RarStream.Open(item, volumes.Streams);
        using var werkelijk = new MemoryStream();
        await stream.CopyToAsync(werkelijk);
        Assert.That(werkelijk.ToArray(), Is.EqualTo(Verwacht(0, lengte)));
        Assert.That(stream.Length, Is.EqualTo(lengte));
        Assert.That(stream.ReadByte(), Is.EqualTo(-1));

        var random = new Random(9);
        var posities = Enumerable.Range(0, 20).Select(_ => random.Next(lengte)).ToList();
        var grens = 0L;
        foreach (var stuk in item.Stukken.SkipLast(1))
        {
            grens += stuk.Lengte;
            posities.Add((int)grens - 1);
            posities.Add((int)grens);
        }

        foreach (var positie in posities)
        {
            Assert.That(stream.Seek(positie, SeekOrigin.Begin), Is.EqualTo(positie));
            var buffer = new byte[Math.Min(64, lengte - positie)];
            stream.ReadExactly(buffer);
            Assert.That(buffer, Is.EqualTo(Verwacht(positie, buffer.Length)));
        }

        Assert.That(stream.Seek(-1, SeekOrigin.End), Is.EqualTo(lengte - 1));
        Assert.That(stream.Seek(-1, SeekOrigin.Current), Is.EqualTo(lengte - 2));
        Assert.That(stream.ReadByte(), Is.EqualTo(Verwacht(lengte - 2, 1)[0]));
        Assert.That(() => stream.Seek(-1, SeekOrigin.Begin), Throws.TypeOf<IOException>());
    }

    [TestCase("r5-compressed", "gecomprimeerd")]
    [TestCase("r5-encrypted-data", "versleuteld")]
    public async Task WeigertGecomprimeerdeOfVersleuteldeBestanden(string archief, string melding)
    {
        using var volumes = OpenVolumes(archief);
        var item = (await RarArchief.LeesAsync(volumes.Streams)).Items.Single();
        Assert.That(() => RarStream.Open(item, volumes.Streams),
            Throws.InstanceOf<NotSupportedException>().With.Message.Contains(melding));
    }

    [Test]
    public void WeigertVersleuteldeHeaders()
    {
        using var volumes = OpenVolumes("r5-encrypted");
        Assert.That(async () => await RarArchief.LeesAsync(volumes.Streams),
            Throws.InstanceOf<NotSupportedException>().With.Message.Contains("versleutelde headers"));
    }

    [TestCase("r4-multi")]
    [TestCase("r5-multi")]
    public void WeigertOntbrekendEnAfgekaptVolume(string archief)
    {
        using var volumes = OpenVolumes(archief);
        var delen = volumes.Streams.ToArray();
        Assert.That(async () => await RarArchief.LeesAsync(delen[..^1]), Throws.TypeOf<InvalidDataException>());
        Assert.That(async () => await RarArchief.LeesAsync([delen[0], .. delen[2..]]), Throws.TypeOf<InvalidDataException>());

        using var afgekapt = new MemoryStream();
        delen[0].Position = 0;
        var helft = new byte[delen[0].Length / 2];
        delen[0].ReadExactly(helft);
        afgekapt.Write(helft);
        delen[0] = afgekapt;
        Assert.That(async () => await RarArchief.LeesAsync(delen), Throws.TypeOf<InvalidDataException>());
    }

    [TestCase("r4-multi")]
    [TestCase("r5-multi")]
    public async Task ScanLeestAlleenHeaders(string archief)
    {
        using var volumes = OpenVolumes(archief);
        var metingen = volumes.Streams.Select(bron => new TelStream(bron)).ToArray();
        try
        {
            var inhoud = await RarArchief.LeesAsync(metingen);
            Assert.That(inhoud.Items, Has.Count.EqualTo(1));
            Assert.That(metingen.Select(bron => bron.Gelezen), Is.All.LessThan(1024));
        }
        finally
        {
            foreach (var meting in metingen) meting.Dispose();
        }
    }

    [Test]
    public async Task SluitenVanLeesvensterSluitVolumesNiet()
    {
        using var volumes = OpenVolumes("r5-single");
        var item = (await RarArchief.LeesAsync(volumes.Streams)).Items.Single();
        RarStream.Open(item, volumes.Streams).Dispose();
        using var opnieuw = RarStream.Open(item, volumes.Streams);
        Assert.That(opnieuw.ReadByte(), Is.EqualTo(0));
    }

    [Test]
    public async Task GedeeldeVolumesOndersteunenOnafhankelijkeLeesvensters()
    {
        using var volumes = OpenVolumes("r5-multi");
        var item = (await RarArchief.LeesAsync(volumes.Streams)).Items.Single();
        using var links = RarStream.Open(item, volumes.Streams);
        using var rechts = RarStream.Open(item, volumes.Streams);
        links.Position = 120;
        rechts.Position = item.Stukken[0].Lengte - 40;
        var beginRechts = (int)rechts.Position;
        var a = new byte[128];
        var b = new byte[192];

        await Task.WhenAll(links.ReadExactlyAsync(a).AsTask(), rechts.ReadExactlyAsync(b).AsTask());
        Assert.Multiple(() =>
        {
            Assert.That(a, Is.EqualTo(Verwacht(120, a.Length)));
            Assert.That(b, Is.EqualTo(Verwacht(beginRechts, b.Length)));
        });
    }

    [Test]
    public async Task LeestOverEchteNzbStreamsMetGesegmenteerdeArtikelen()
    {
        using var bestanden = OpenVolumes("r4-multi");
        var volumes = new List<NzbStream>();
        try
        {
            foreach (var bron in bestanden.Streams)
            {
                var lengte = (int)bron.Length;
                var archief = new byte[lengte];
                await bron.ReadExactlyAsync(archief);
                var artikelen = new TestArtikelBron();
                var segmenten = new List<NzbSegment>();
                const int deelgrootte = 4096;
                for (var begin = 0; begin < lengte; begin += deelgrootte)
                {
                    var deel = archief.AsSpan(begin, Math.Min(deelgrootte, lengte - begin)).ToArray();
                    var nummer = segmenten.Count + 1;
                    var id = $"rar-{nummer}@test";
                    segmenten.Add(new NzbSegment(nummer, deel.Length, id));
                    artikelen.VoegToe(id, YencDecoderTests.Encodeer(deel, "volume.rar", deel: nummer, begin: begin + 1, totaal: lengte));
                }

                var bestand = new NzbBestand("volume.rar", "", DateTimeOffset.UnixEpoch, [], segmenten, "volume.rar", lengte, []);
                volumes.Add(await NzbStream.OpenAsync(bestand, artikelen, vooruit: 0));
            }

            var item = (await RarArchief.LeesAsync(volumes)).Items.Single();
            using var stream = RarStream.Open(item, volumes);
            var beginOvergang = (int)item.Stukken[0].Lengte - 32;
            stream.Position = beginOvergang;
            var buffer = new byte[128];
            await stream.ReadExactlyAsync(buffer);
            Assert.That(buffer, Is.EqualTo(Verwacht(beginOvergang, buffer.Length)));
        }
        finally
        {
            foreach (var volume in volumes)
                await volume.DisposeAsync();
        }
    }

    [Test]
    public async Task Rar5GebruiktStuklengtesWanneerUitgepakteGrootteOnbekendIs()
    {
        using var volumes = OpenVolumes("r5-single");
        var origineel = new byte[volumes.Streams[0].Length];
        await volumes.Streams[0].ReadExactlyAsync(origineel);

        // Zet de vlag in de echte bestandsheader en geef het genegeerde grootteveld een andere waarde.
        using var lezer = new MemoryStream(origineel);
        using var schrijver = new BinaryWriter(lezer, System.Text.Encoding.UTF8, leaveOpen: true);
        var gewijzigd = false;
        lezer.Position = 8;
        while (lezer.Position < lezer.Length)
        {
            var crcPositie = (int)lezer.Position;
            lezer.Position += 4;
            var headerLengte = LeesVint(lezer);
            var headerBegin = lezer.Position;
            var type = LeesVint(lezer);
            var vlaggen = LeesVint(lezer);
            if ((vlaggen & 1) != 0) _ = LeesVint(lezer);
            var dataLengte = (vlaggen & 2) != 0 ? LeesVint(lezer) : 0;
            if (type == 2)
            {
                origineel[lezer.Position] |= 8;
                _ = LeesVint(lezer);
                origineel[lezer.Position] ^= 1;
                var einde = (int)headerBegin + headerLengte;
                lezer.Position = crcPositie;
                schrijver.Write(Crc32.Bereken(origineel.AsSpan(crcPositie + 4, einde - crcPositie - 4)));
                gewijzigd = true;
                break;
            }
            lezer.Position = headerBegin + headerLengte + dataLengte;
        }

        Assert.That(gewijzigd, Is.True);
        lezer.Position = 0;
        var item = (await RarArchief.LeesAsync([lezer])).Items.Single();
        Assert.That(item.Grootte, Is.EqualTo(1024));
    }

    private static int LeesVint(Stream bron)
    {
        var waarde = 0;
        for (var bits = 0; bits < 28; bits += 7)
        {
            var deel = bron.ReadByte();
            if (deel < 0) break;
            waarde |= (deel & 0x7f) << bits;
            if ((deel & 0x80) == 0) return waarde;
        }
        throw new InvalidDataException("Ongeldig testarchief.");
    }

    private sealed class TestArtikelBron : IArtikelBron
    {
        private readonly Dictionary<string, byte[]> artikelen = [];

        public void VoegToe(string id, byte[] artikel) => artikelen.Add(id, artikel);

        public Task<byte[]> HaalBodyAsync(string id, CancellationToken ct = default)
            => Task.FromResult(artikelen[id]);
    }

    private static byte[] Verwacht(int positie, int lengte) => Enumerable.Range(positie, lengte)
        .Select(i => (byte)((i * 17 + (i >> 8)) % 251)).ToArray();

    private static Volumes OpenVolumes(string archief, [CallerFilePath] string testbestand = "")
    {
        var map = Path.Combine(Path.GetDirectoryName(testbestand)!, "testdata", "rar");
        return new Volumes(Directory.EnumerateFiles(map, $"{archief}*.rar", SearchOption.TopDirectoryOnly)
            .Where(pad => Path.GetFileName(pad) == $"{archief}.rar" ||
                          Path.GetFileName(pad).StartsWith($"{archief}.part", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(File.OpenRead)
            .ToArray());
    }

    private sealed class Volumes(Stream[] streams) : IDisposable
    {
        public IReadOnlyList<Stream> Streams => streams;

        public void Dispose()
        {
            foreach (var stream in streams) stream.Dispose();
        }
    }

    private sealed class TelStream(Stream bron) : Stream
    {
        public long Gelezen { get; private set; }
        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;
        public override long Length => bron.Length;
        public override long Position { get => bron.Position; set => bron.Position = value; }
        public override long Seek(long offset, SeekOrigin origin) => bron.Seek(offset, origin);

        public override int Read(byte[] buffer, int offset, int count)
        {
            var gelezen = bron.Read(buffer, offset, count);
            Gelezen += gelezen;
            return gelezen;
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var gelezen = await bron.ReadAsync(buffer, cancellationToken);
            Gelezen += gelezen;
            return gelezen;
        }

        public override void Flush() => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
