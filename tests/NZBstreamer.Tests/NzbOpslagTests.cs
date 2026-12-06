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

        [Test]
        public async Task Bewaar_TweeKeerGelijk_IdEnDocumentGelijk()
        {
            var nzbBytes = Encoding.UTF8.GetBytes("<nzb xmlns=\"http://www.newzbin.com/DTD/2003/nzb\"><file><segment bytes=\"100\" number=\"1\" url=\"http://example.com/segment1\"/></file></nzb>");
            var opslag = new NzbOpslag(tempDir);

            var result1 = await opslag.Bewaar(nzbBytes);
            var result2 = await opslag.Bewaar(nzbBytes);

            Assert.That(result1.Id, Is.EqualTo(result2.Id));

            var document = await opslag.Lees(result1.Id);
            Assert.That(document, Is.Not.Null);
            Assert.That(document.Bestanden.Count, Is.EqualTo(1));
        }

        [Test]
        public async Task Bewaar_LegemNZB_GeeftNzbFout()
        {
            var nzbBytes = Encoding.UTF8.GetBytes("<nzb xmlns=\"http://www.newzbin.com/DTD/2003/nzb\"/>");
            var opslag = new NzbOpslag(tempDir);

            var ex = await Assert.ThrowsAsync<NzbFout>(async () => await opslag.Bewaar(nzbBytes));
            Assert.That(ex, Is.Not.Null);
        }

        [Test]
        public async Task Lees_OnbekendId_GeeftNull()
        {
            var opslag = new NzbOpslag(tempDir);

            var document = await opslag.Lees("onbekend");
            Assert.That(document, Is.Null);
        }
    }
}
