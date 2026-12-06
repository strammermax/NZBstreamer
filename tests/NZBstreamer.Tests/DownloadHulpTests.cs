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

        [TestCase("x.part2.rar|x.part1.rar|x.part3.rar", "x.part1.rar")]
        [TestCase("x.part02.rar|x.part01.rar", "x.part01.rar")]
        [TestCase("x.r00|x.r01|x.rar", "x.rar")]
        [TestCase("x.7z.002|x.7z.001", "x.7z.001")]
        [TestCase("film.zip|x.nfo", "film.zip")]
        [TestCase("film.mkv|x.nfo", null)]
        public void EersteArchief_KiestBeginVanHetArchief(string namen, string? verwacht)
            => Assert.That(DownloadBeheer.EersteArchief(namen.Split('|').Select(B))?.Bestandsnaam, Is.EqualTo(verwacht));
    }
}
