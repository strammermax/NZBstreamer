using System.Security.Cryptography;

namespace NZBstreamer.Core;

/// <summary>
/// Versleutelen met een wachtwoord: AES-GCM met een sleutel uit PBKDF2-SHA256 (600 000 rondes).
/// Opbouw: kop + zout(16) + nonce(12) + tag(16) + versleutelde inhoud. De kop zegt wat voor bestand het is.
/// </summary>
public static class Kluis
{
    private const int Rondes = 600_000;

    public static byte[] Versleutel(ReadOnlySpan<byte> kop, byte[] inhoud, string wachtwoord)
    {
        var uit = new byte[kop.Length + 44 + inhoud.Length];
        kop.CopyTo(uit);
        RandomNumberGenerator.Fill(uit.AsSpan(kop.Length, 28));
        var zout = uit.AsSpan(kop.Length, 16).ToArray();
        using var aes = new AesGcm(Sleutel(wachtwoord, zout), 16);
        aes.Encrypt(uit.AsSpan(kop.Length + 16, 12), inhoud, uit.AsSpan(kop.Length + 44), uit.AsSpan(kop.Length + 28, 16));
        return uit;
    }

    /// <summary>Heeft het bestand deze kop (en genoeg lengte)?</summary>
    public static bool Herkent(ReadOnlySpan<byte> kop, ReadOnlySpan<byte> bestand) => bestand.Length >= kop.Length + 44 && bestand.StartsWith(kop);

    /// <summary>Null = verkeerd wachtwoord of beschadigd. Roep eerst <see cref="Herkent"/> aan.</summary>
    public static byte[]? Ontsleutel(ReadOnlySpan<byte> kop, byte[] bestand, string wachtwoord)
    {
        var platte = new byte[bestand.Length - kop.Length - 44];
        try
        {
            using var aes = new AesGcm(Sleutel(wachtwoord, bestand.AsSpan(kop.Length, 16).ToArray()), 16);
            aes.Decrypt(bestand.AsSpan(kop.Length + 16, 12), bestand.AsSpan(kop.Length + 44), bestand.AsSpan(kop.Length + 28, 16), platte);
            return platte;
        }
        catch (CryptographicException) { return null; }
    }

    private static byte[] Sleutel(string wachtwoord, byte[] zout) => Rfc2898DeriveBytes.Pbkdf2(wachtwoord, zout, Rondes, HashAlgorithmName.SHA256, 32);
}
