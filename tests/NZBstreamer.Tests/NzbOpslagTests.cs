using NUnit.Framework;
using NZBstreamer.Core.Nzb;
using NZBstreamer.Core.Streamen;
using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace NZBstreamer.Tests
{
    public class NzbOpslagTests
    {
        private string tempDir;

        [SetUp]
        public void Setup()
        {
            tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
        }

        [TearDown]
        public void Cleanup()
        {
            Directory.Delete(tempDir, true);
        }

        [TestCase("0123456789abcdef", true)]
        [TestCase("0123456789ABCDEF", false)]
        [TestCase("0123456789abcde", false)]
        [TestCase("0123456789abcdefg", false)]
        [TestCase("../../secrets.json", false)]
        [TestCase("0123456789abcdeg", false)]
        public void GeldigId(string id, bool expected)
        {
            Assert.That(NzbOpslag.GeldigId(id), Is.EqualTo(expected));
        }

        [TestCase("film.mkv", true)]
        [TestCase("FILM.MP4", true)]
        [TestCase("a.b.m2ts", true)]
        [TestCase("film.rar", false)]
        [TestCase("film.nfo", false)]
        [TestCase("film", false)]
        public void IsVideo(string fileName, bool expected)
        {
            Assert.That(NzbOpslag.IsVideo(fileName), Is.EqualTo(expected));
        }

        [TestCase("film.mkv", "video/x-matroska")]
        [TestCase("x.mp4", "video/mp4")]
        [TestCase("x.webm", "video/webm")]
        [TestCase("x.mp3", "audio/mpeg")]
        [TestCase("x.flac", "audio/flac")]
        [TestCase("x.m4a", "audio/mp4")]
        [TestCase("x.ogg", "audio/ogg")]
        [TestCase("cover.jpg", "image/jpeg")]
        [TestCase("x.onbekend", "application/octet-stream")]
        public void ContentType(string fileName, string expected)
        {
            Assert.That(NzbOpslag.ContentType(fileName), Is.EqualTo(expected));
        }

        [TestCase("a.rar", true)]
        [TestCase("a.part01.rar", true)]
        [TestCase("a.r00", true)]
        [TestCase("a.r123", true)]
        [TestCase("a.par2", false)]
        [TestCase("a.vol000+01.par2", false)]
        [TestCase("a.mkv", false)]
        [TestCase("a.rar.txt", false)]
        public void IsRarVolume(string fileName, bool expected)
        {
            Assert.That(StreamSessies.IsRarVolume(fileName), Is.EqualTo(expected));
        }

        private const string GeldigeNzb = """<?xml version="1.0"?><nzb xmlns="http://www.newzbin.com/DTD/2003/nzb"><file poster="p" date="1700000000" subject="&quot;film.mkv&quot; yEnc (1/1)"><groups><group>a.b.test</group></groups><segments><segment bytes="100" number="1">a@b</segment></segments></file></nzb>""";

        [Test]
        public void Bewaar_TweeKeerGelijk_ZelfdeId_EnTeLezen()
        {
            var opslag = new NzbOpslag(tempDir);
            var (id1, _) = opslag.Bewaar(Encoding.UTF8.GetBytes(GeldigeNzb));
            var (id2, _) = opslag.Bewaar(Encoding.UTF8.GetBytes(GeldigeNzb));
            var document = opslag.Lees(id1);
            Assert.Multiple(() =>
            {
                Assert.That(id2, Is.EqualTo(id1));
                Assert.That(NzbOpslag.GeldigId(id1), Is.True);
                Assert.That(document?.Bestanden, Has.Count.EqualTo(1));
            });
        }

        [Test]
        public void Bewaar_LegeNzb_GeeftNzbFout()
        {
            var opslag = new NzbOpslag(tempDir);
            Assert.Throws<NzbFout>(() => opslag.Bewaar(Encoding.UTF8.GetBytes("""<nzb xmlns="http://www.newzbin.com/DTD/2003/nzb"/>""")));
        }

        [Test]
        public void Lees_OnbekendId_GeeftNull()
            => Assert.That(new NzbOpslag(tempDir).Lees("0123456789abcdef"), Is.Null);
    }
}
