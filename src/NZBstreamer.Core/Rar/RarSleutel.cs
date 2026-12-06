using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace NZBstreamer.Core.Rar;

/// <summary>Versleutelingsgegevens uit een RAR5-header (archiefversleuteling of bestandsversleuteling).</summary>
public sealed record RarVersleuteling(int KdfLog, byte[] Zout, byte[]? Iv, byte[]? Controle);

public class RarWachtwoordNodig(string melding) : NotSupportedException(melding);
public sealed class RarWachtwoordFout() : RarWachtwoordNodig("Het wachtwoord voor dit RAR-archief klopt niet.");

/// <summary>
/// RAR5-sleutelafleiding: PBKDF2-HMAC-SHA256 met 2^KdfLog rondes geeft de AES-256-sleutel; dezelfde keten
/// 32 rondes verder geeft de wachtwoordcontrole (8 bytes, gevouwen met XOR).
/// </summary>
public static class RarSleutel
{
    private const int MaxKdfLog = 24;
    private static readonly ConcurrentDictionary<string, byte[]> Cache = new();

    /// <summary>Leidt de sleutel af en controleert het wachtwoord als de header een controlewaarde heeft.</summary>
    public static byte[] Afleiden(string wachtwoord, RarVersleuteling v)
    {
        if (v.KdfLog > MaxKdfLog) throw new InvalidDataException("De RAR5-sleutelafleiding vraagt te veel rondes.");
        var cachesleutel = $"{v.KdfLog}|{Convert.ToHexString(v.Zout)}|{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(wachtwoord)))}";
        if (Cache.TryGetValue(cachesleutel, out var bekend)) return bekend;   // alleen goede wachtwoorden komen in de cache

        var (sleutel, controle) = Pbkdf2(Encoding.UTF8.GetBytes(wachtwoord), v.Zout, 1 << v.KdfLog);
        if (v.Controle is { Length: >= 8 } c && !CryptographicOperations.FixedTimeEquals(controle, c.AsSpan(0, 8)))
            throw new RarWachtwoordFout();
        Cache[cachesleutel] = sleutel;
        return sleutel;
    }

    internal static (byte[] Sleutel, byte[] Controle) Pbkdf2(byte[] wachtwoord, byte[] zout, int rondes)
    {
        using var hmac = new HMACSHA256(wachtwoord);
        var blok = new byte[zout.Length + 4];
        zout.CopyTo(blok, 0);
        blok[^1] = 1;                                          // blokindex 1 (big-endian)
        var u = hmac.ComputeHash(blok);
        var f = (byte[])u.Clone();
        byte[]? sleutel = null;
        var totaal = rondes + 32;
        for (var i = 1; i < totaal; i++)
        {
            if (i == rondes) sleutel = (byte[])f.Clone();
            u = hmac.ComputeHash(u);
            for (var j = 0; j < f.Length; j++) f[j] ^= u[j];
        }
        sleutel ??= (byte[])f.Clone();
        var controle = new byte[8];
        for (var i = 0; i < f.Length; i++) controle[i % 8] ^= f[i];
        return (sleutel, controle);
    }
}
