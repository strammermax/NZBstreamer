using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace NZBstreamer.Core.Rar;

/// <summary>Versleutelingsgegevens uit een header (archiefversleuteling of bestandsversleuteling).</summary>
public sealed record RarVersleuteling(int KdfLog, byte[] Zout, byte[]? Iv, byte[]? Controle)
{
    /// <summary>RAR 3/4: AES-128 met 8 bytes zout; sleutel en IV komen allebei uit het wachtwoord.</summary>
    public bool Rar4 { get; init; }
}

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

    private static readonly ConcurrentDictionary<string, (byte[], byte[])> CacheRar4 = new();

    /// <summary>
    /// RAR 3/4-sleutelafleiding: SHA-1 over 2^18 keer (wachtwoord in UTF-16LE + zout + 3 bytes rondenummer).
    /// Het formaat kent geen wachtwoordcontrole; een fout wachtwoord geeft gewoon onzin.
    /// </summary>
    public static (byte[] Sleutel, byte[] Iv) Rar4(string wachtwoord, ReadOnlySpan<byte> zout)
    {
        var cachesleutel = $"{Convert.ToHexString(zout)}|{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(wachtwoord)))}";
        if (CacheRar4.TryGetValue(cachesleutel, out var bekend)) return bekend;

        const int rondes = 0x40000, perStap = rondes / 16;
        byte[] ruw = [.. Encoding.Unicode.GetBytes(wachtwoord.Length > 127 ? wachtwoord[..127] : wachtwoord), .. zout];
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA1);
        var buffer = new byte[perStap * (ruw.Length + 3)];
        var iv = new byte[16];
        var vulling = 0;
        long totaal = 0;
        for (var i = 0; i < rondes; i++)
        {
            ruw.CopyTo(buffer, vulling);
            vulling += ruw.Length;
            Rar29Eigenaardigheid(ruw, (int)(totaal & 63));
            buffer[vulling++] = (byte)i;
            buffer[vulling++] = (byte)(i >> 8);
            buffer[vulling++] = (byte)(i >> 16);
            totaal += ruw.Length + 3;
            if (i % perStap != 0 && i % perStap != perStap - 1) continue;
            sha.AppendData(buffer, 0, vulling);
            vulling = 0;
            if (i % perStap == 0) iv[i / perStap] = sha.GetCurrentHash()[19];
        }
        var hash = sha.GetHashAndReset();
        var sleutel = new byte[16];
        for (var i = 0; i < 16; i++) sleutel[i] = hash[i / 4 * 4 + 3 - i % 4];
        if (CacheRar4.Count > 200) CacheRar4.Clear();
        return CacheRar4[cachesleutel] = (sleutel, iv);
    }

    /// <summary>
    /// RAR 2.9 overschrijft bij lange wachtwoorden (vanaf 29 tekens) zijn eigen invoer: elk blok van 64 bytes dat
    /// rechtstreeks uit de invoer is verwerkt, wordt de laatste 16 woorden van het SHA-1-schema. Zonder dit na te
    /// doen klopt de sleutel niet. (Gedrag zoals in de vrije UnRAR-broncode beschreven.)
    /// </summary>
    private static void Rar29Eigenaardigheid(byte[] data, int alInBlok)
    {
        if (alInBlok + data.Length <= 63) return;
        Span<uint> w = stackalloc uint[80];
        for (var begin = 64 - alInBlok; begin + 63 < data.Length; begin += 64)
        {
            var blok = data.AsSpan(begin, 64);
            for (var t = 0; t < 16; t++) w[t] = System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(blok[(t * 4)..]);
            for (var t = 16; t < 80; t++) w[t] = System.Numerics.BitOperations.RotateLeft(w[t - 3] ^ w[t - 8] ^ w[t - 14] ^ w[t - 16], 1);
            for (var t = 0; t < 16; t++) System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(blok[(t * 4)..], w[64 + t]);
        }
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
