using NUnit.Framework;
using NZBstreamer.Core.Spotnet;
using System.Diagnostics;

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

        [Test, TestCaseSource(nameof(SpotterIdTestCases))]
        public void SpotterId_GeeftCorrectId(byte[] invoer, string verwacht)
        {
            var id = SpotFormaat.SpotterId(invoer);
            Debug.WriteLine($"SpotterId({string.Join(", ", invoer)}) = {id}");
            Assert.That(id, Is.EqualTo(verwacht));
            Assert.That(id, Does.Not.Contain('/'));
            Assert.That(id, Does.Not.Contain('+'));
            Assert.That(id, Does.Not.Contain('='));
        }

        private static object[] SpotterIdTestCases()
        {
            return new object[]
            {
                new object[] { new byte[] { 1, 2, 3, 4, 5 }, "AAAAAQAAAAEAAAAA" },
                new object[] { new byte[48], "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" }
            };
        }
    }
}
