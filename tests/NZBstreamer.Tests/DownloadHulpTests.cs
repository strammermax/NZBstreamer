using NUnit.Framework;
using NZBstreamer.Core.Downloaden;
using NZBstreamer.Core.Nzb;
using System.Collections.Generic;
using System;

namespace NZBstreamer.Tests
{
    public class DownloadHulpTests
    {
        private static NzbBestand B(string naam) => new(naam, "p", DateTimeOffset.UnixEpoch, ["a.b.test"], [new NzbSegment(1, 100, naam + "@t")], naam, 100, []);

        [TestCase("a.par2", ExpectedResult = true)]
        [TestCase("A.PAR2", ExpectedResult = true)]
        [TestCase("a.vol00+01.par2", ExpectedResult = true)]
        [TestCase("a.rar", ExpectedResult = false)]
        [TestCase("a.par", ExpectedResult = false)]
        [TestCase("par2.txt", ExpectedResult = false)]
        public bool IsPar2_ShouldReturnCorrectResult(string fileName)
        {
            return DownloadBeheer.IsPar2(fileName);
        }

        [Test]
        public void EersteArchief_ShouldReturnCorrectFile()
        {
            var testCases = new Dictionary<List<NzbBestand>, string?>
            {
                { new List<NzbBestand> { B("x.part2.rar"), B("x.part1.rar"), B("x.part3.rar") }, "x.part1.rar" },
                { new List<NzbBestand> { B("x.part02.rar"), B("x.part01.rar") }, "x.part01.rar" },
                { new List<NzbBestand> { B("x.r00"), B("x.r01"), B("x.rar") }, "x.rar" },
                { new List<NzbBestand> { B("x.7z.002"), B("x.7z.001") }, "x.7z.001" },
                { new List<NzbBestand> { B("film.zip"), B("x.nfo") }, "film.zip" },
                { new List<NzbBestand> { B("film.mkv"), B("x.nfo") }, null }
            };

            foreach (var testCase in testCases)
            {
                var result = DownloadBeheer.EersteArchief(testCase.Key);
                Assert.AreEqual(testCase.Value, result?.Bestandsnaam);
            }
        }
    }
}
