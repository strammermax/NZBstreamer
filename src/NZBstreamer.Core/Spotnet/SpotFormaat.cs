using System.Numerics;
using System.Security.Cryptography;
using System.Text;

namespace NZBstreamer.Core.Spotnet;

/// <summary>
/// Kleine coderingen van het Spotnet-formaat. Gebaseerd op Spotweb (BSD-3-Clause, zie THIRD-PARTY.md):
/// <c>Services_Format_Util</c>.
/// </summary>
public static class SpotFormaat
{
    /// <summary>Spotnet-base64: <c>-s</c> = <c>/</c>, <c>-p</c> = <c>+</c>, zonder opvulling.</summary>
    public static string NaarBase64(string spot)
    {
        var s = spot.Replace("-s", "/").Replace("-p", "+");
        return s.Length % 4 == 0 ? s : s + new string('=', 4 - s.Length % 4);
    }

    public static byte[]? Base64Bytes(string spot)
    {
        try { return Convert.FromBase64String(NaarBase64(spot)); }
        catch (FormatException) { return null; }
    }

    /// <summary>Binaire stukken (bijv. NZB in een spot) zijn zo gecodeerd: =A \0, =B \r, =C \n, =D =.</summary>
    public static string Ontsnap(string s) => s.Replace("=C", "\n").Replace("=B", "\r").Replace("=A", "\0").Replace("=D", "=");

    /// <summary>Spotter-id: base64 van de CRC32 (little-endian) van de publieke sleutel, zonder / + =.</summary>
    public static string SpotterId(byte[] publiekeSleutel)
    {
        var crc = Yenc.Crc32.Bereken(publiekeSleutel);
        var b = new[] { (byte)crc, (byte)(crc >> 8), (byte)(crc >> 16), (byte)(crc >> 24) };
        return Convert.ToBase64String(b).Replace("/", "").Replace("+", "").Replace("=", "");
    }
}

/// <summary>
/// RSA PKCS#1 v1.5 met SHA-1 controleren. Zelf uitgerekend: de Spotnet-sleutels zijn 384 bits, die .NET/OpenSSL weigeren.
/// Alleen controleren (publieke sleutel), nooit ondertekenen.
/// </summary>
public static class SpotRsa
{
    private static readonly byte[] Sha1Prefix = [0x30, 0x21, 0x30, 0x09, 0x06, 0x05, 0x2b, 0x0e, 0x03, 0x02, 0x1a, 0x05, 0x00, 0x04, 0x14];

    public static bool Controleer(byte[] bericht, byte[] handtekening, byte[] modulus, byte[] exponent)
    {
        if (modulus.Length == 0 || handtekening.Length == 0 || handtekening.Length > modulus.Length) return false;
        var n = new BigInteger(modulus, isUnsigned: true, isBigEndian: true);
        var s = new BigInteger(handtekening, isUnsigned: true, isBigEndian: true);
        if (s >= n) return false;
        var m = BigInteger.ModPow(s, new BigInteger(exponent, isUnsigned: true, isBigEndian: true), n);
        var k = modulus.Length;
        var em = new byte[k];
        var mb = m.ToByteArray(isUnsigned: true, isBigEndian: true);
        if (mb.Length > k) return false;
        mb.CopyTo(em, k - mb.Length);

        // EM = 00 01 FF..FF 00 || DigestInfo(SHA-1) || hash
        var hash = SHA1.HashData(bericht);
        var t = Sha1Prefix.Length + hash.Length;
        if (k < t + 11 || em[0] != 0 || em[1] != 1) return false;
        var nul = k - t - 1;
        for (var i = 2; i < nul; i++) if (em[i] != 0xFF) return false;
        return em[nul] == 0 && em.AsSpan(nul + 1, Sha1Prefix.Length).SequenceEqual(Sha1Prefix)
            && CryptographicOperations.FixedTimeEquals(em.AsSpan(k - hash.Length), hash);
    }

    public static bool Controleer(string bericht, string handtekeningSpot, string modulusBase64, string exponentBase64 = "AQAB")
        => SpotFormaat.Base64Bytes(handtekeningSpot) is { } h
           && Controleer(Encoding.Latin1.GetBytes(bericht), h, Convert.FromBase64String(modulusBase64), Convert.FromBase64String(exponentBase64));
}
