using NUnit.Framework;
using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Tests
{
    public class SpotFormaatTests
    {
        [TestCase("a=Cb", "a\nb")]
        [TestCase("a=Bb", "a\rb")]
        [TestCase("a=Ab", "a\0b")]
        [TestCase("a=Db", "a=b")]
        [TestCase("abc", "abc")]
        [TestCase("x=Dy=Cz", "x=y\nz")]
        public void Ontsnap_GeeftTekst(string invoer, string verwacht)
            => Assert.That(SpotFormaat.Ontsnap(invoer), Is.EqualTo(verwacht));

        [TestCase("ab-sc", "ab/c")]
        [TestCase("ab-pc", "ab+c")]
        [TestCase("abc", "abc=")]
        [TestCase("ab", "ab==")]
        [TestCase("abcd", "abcd")]
        public void NaarBase64_GeeftBase64(string invoer, string verwacht)
            => Assert.That(SpotFormaat.NaarBase64(invoer), Is.EqualTo(verwacht));

        [TestCase("AQAB", new byte[] { 1, 0, 1 })]
        [TestCase("!!!", null)]
        public void Base64Bytes_GeeftBytes(string invoer, byte[]? verwacht)
            => Assert.That(SpotFormaat.Base64Bytes(invoer), Is.EqualTo(verwacht));

        [TestCase(5)]
        [TestCase(48)]
        public void SpotterId_ZonderSpecialeTekens_EnVast(int lengte)
        {
            var invoer = Enumerable.Range(1, lengte).Select(i => (byte)i).ToArray();
            var id = SpotFormaat.SpotterId(invoer);
            Assert.Multiple(() =>
            {
                Assert.That(id, Does.Not.Contain('/').And.Not.Contain('+').And.Not.Contain('='));
                Assert.That(id, Is.Not.Empty);
                Assert.That(SpotFormaat.SpotterId(invoer), Is.EqualTo(id));
            });
        }
    }
}
