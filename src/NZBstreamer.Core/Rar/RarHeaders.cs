using System.Buffers.Binary;
using System.Text;
using NZBstreamer.Core.Yenc;

namespace NZBstreamer.Core.Rar;

internal enum RarBlokSoort { Overig, Hoofd, Bestand, Einde }

internal readonly record struct RarBlok(
    RarBlokSoort Soort,
    long DataLengte = 0,
    string? Naam = null,
    long? Grootte = null,
    bool Opgeslagen = false,
    bool Versleuteld = false,
    bool SplitVoor = false,
    bool SplitNa = false,
    bool Meerdelig = false,
    long? VolumeNummer = null,
    bool VolgendVolume = false);

internal static class RarHeaders
{
    private static readonly UTF8Encoding Utf8 = new(false, true);

    public static async ValueTask<int> LeesVersieAsync(Stream volume, CancellationToken ct)
    {
        var signatuur = new byte[7];
        await volume.ReadExactlyAsync(signatuur, ct).ConfigureAwait(false);
        if (signatuur.AsSpan(0, 6).SequenceEqual("Rar!\u001a\u0007"u8))
        {
            if (signatuur[6] == 0) return 4;
            if (signatuur[6] == 1)
            {
                await volume.ReadExactlyAsync(signatuur.AsMemory(0, 1), ct).ConfigureAwait(false);
                if (signatuur[0] == 0) return 5;
            }
        }

        throw new InvalidDataException("Het volume heeft geen geldige RAR4- of RAR5-signatuur.");
    }

    public static ValueTask<RarBlok> LeesBlokAsync(Stream volume, int versie, CancellationToken ct)
        => versie == 5 ? LeesRar5Async(volume, ct) : LeesRar4Async(volume, ct);

    private static async ValueTask<RarBlok> LeesRar5Async(Stream volume, CancellationToken ct)
    {
        // CRC32 plus maximaal drie bytes voor de headerlengte.
        var voorstuk = new byte[7];
        await volume.ReadExactlyAsync(voorstuk.AsMemory(0, 5), ct).ConfigureAwait(false);
        var einde = 5;
        while ((voorstuk[einde - 1] & 0x80) != 0)
        {
            if (einde == voorstuk.Length)
                throw new InvalidDataException("De RAR5-headerlengte gebruikt te veel bytes.");
            await volume.ReadExactlyAsync(voorstuk.AsMemory(einde++, 1), ct).ConfigureAwait(false);
        }

        var lengte = (int)LeesVint(voorstuk.AsSpan(4, einde - 4));
        var header = await LeesHeaderAsync(volume, lengte, ct).ConfigureAwait(false);
        var crc = Crc32.Bereken(voorstuk.AsSpan(4, einde - 4));
        if (Crc32.Bereken(header, crc) != BinaryPrimitives.ReadUInt32LittleEndian(voorstuk))
            throw new InvalidDataException("Het controlegetal van de RAR5-header klopt niet.");

        return ParseerRar5(header);
    }

    private static RarBlok ParseerRar5(ReadOnlySpan<byte> header)
    {
        var lezer = new VeldLezer(header);
        var type = lezer.Vint();
        var vlaggen = lezer.Vint();
        var extraLengte = (vlaggen & 1) != 0 ? lezer.Vint() : 0;
        var dataLengte = (vlaggen & 2) != 0 ? NaarLengte(lezer.Vint()) : 0;
        if (extraLengte > (ulong)lezer.Rest.Length)
            throw new InvalidDataException("Het extra veld van de RAR5-header is afgekapt.");
        var extraBegin = lezer.Rest.Length - (int)extraLengte;
        var extra = lezer.Rest[extraBegin..];
        lezer = new VeldLezer(lezer.Rest[..extraBegin]);

        switch (type)
        {
            case 1:
                var archiefVlaggen = lezer.Vint();
                var volume = (archiefVlaggen & 2) != 0 ? NaarLengte(lezer.Vint()) : 0;
                return new(RarBlokSoort.Hoofd, dataLengte, Meerdelig: (archiefVlaggen & 1) != 0, VolumeNummer: volume);
            case 2:
                return ParseerRar5Bestand(lezer, extra, vlaggen, dataLengte);
            case 4:
                throw new NotSupportedException("Dit RAR-archief heeft versleutelde headers en vereist een wachtwoord.");
            case 5:
                return new(RarBlokSoort.Einde, dataLengte, VolgendVolume: (lezer.Vint() & 1) != 0);
            default:
                return new(RarBlokSoort.Overig, dataLengte);
        }
    }

    private static RarBlok ParseerRar5Bestand(VeldLezer lezer, ReadOnlySpan<byte> extra, ulong vlaggen, long dataLengte)
    {
        var bestandVlaggen = lezer.Vint();
        var lengte = lezer.Vint();
        lezer.Vint(); // Attributen.
        if ((bestandVlaggen & 2) != 0) lezer.Neem(4);
        if ((bestandVlaggen & 4) != 0) lezer.Neem(4);
        var methode = lezer.Vint();
        lezer.Vint(); // Host-OS.
        var naam = DecodeerUtf8(lezer.Neem(lezer.Vint()));
        var versleuteld = false;
        while (!extra.IsEmpty)
        {
            var veld = new VeldLezer(extra);
            var recordLengte = veld.Vint();
            var inhoud = new VeldLezer(veld.Neem(recordLengte));
            var recordType = inhoud.Vint();
            versleuteld |= recordType == 1;
            if (recordType == 5) // Een link heeft geen rechtstreeks leesbare bestandsdata.
                return new(RarBlokSoort.Overig, dataLengte);
            extra = veld.Rest;
        }

        if ((bestandVlaggen & 1) != 0)
            return new(RarBlokSoort.Overig, dataLengte);

        return new(RarBlokSoort.Bestand, dataLengte, Normaliseer(naam),
            (bestandVlaggen & 8) != 0 ? null : NaarLengte(lengte),
            (methode & 0x380) == 0, versleuteld, (vlaggen & 8) != 0, (vlaggen & 16) != 0);
    }

    private static async ValueTask<RarBlok> LeesRar4Async(Stream volume, CancellationToken ct)
    {
        var voorstuk = new byte[7];
        await volume.ReadExactlyAsync(voorstuk, ct).ConfigureAwait(false);
        var vlaggen = BinaryPrimitives.ReadUInt16LittleEndian(voorstuk.AsSpan(3));
        var lengte = BinaryPrimitives.ReadUInt16LittleEndian(voorstuk.AsSpan(5)) - voorstuk.Length;
        var header = await LeesHeaderAsync(volume, lengte, ct).ConfigureAwait(false);
        return ParseerRar4(voorstuk, header, vlaggen);
    }

    private static RarBlok ParseerRar4(ReadOnlySpan<byte> voorstuk, ReadOnlySpan<byte> header, ushort vlaggen)
    {
        var type = voorstuk[2];
        // Legacy commentaren hebben een eigen checksum binnen de hoofdheader.
        var crcHeader = type == 0x73 && (vlaggen & 2) != 0 && header.Length >= 6 ? header[..6] : header;
        var crc = Crc32.Bereken(crcHeader, Crc32.Bereken(voorstuk[2..]));
        if (type != 0x75 && (ushort)crc != BinaryPrimitives.ReadUInt16LittleEndian(voorstuk))
            throw new InvalidDataException("Het controlegetal van de RAR4-header klopt niet.");

        var lezer = new VeldLezer(header);
        switch (type)
        {
            case 0x73:
                lezer.Neem(6);
                if ((vlaggen & 0x80) != 0)
                    throw new NotSupportedException("Dit RAR-archief heeft versleutelde headers en vereist een wachtwoord.");
                return new(RarBlokSoort.Hoofd, Meerdelig: (vlaggen & 1) != 0,
                    VolumeNummer: (vlaggen & 0x100) != 0 ? 0 : null);
            case 0x74:
            case 0x7a:
                return ParseerRar4Bestand(lezer, vlaggen, type == 0x7a);
            case 0x7b:
                if ((vlaggen & 2) != 0) lezer.Neem(4);
                var volume = (vlaggen & 8) != 0 ? (long?)lezer.UInt16() : null;
                return new(RarBlokSoort.Einde, VolumeNummer: volume, VolgendVolume: (vlaggen & 1) != 0);
            default:
                return new(RarBlokSoort.Overig, (vlaggen & 0x8000) != 0 ? lezer.UInt32() : 0);
        }
    }

    private static RarBlok ParseerRar4Bestand(VeldLezer lezer, ushort vlaggen, bool service)
    {
        ulong gepakt = lezer.UInt32();
        ulong lengte = lezer.UInt32();
        lezer.Neem(10); // Host, CRC, tijd en extractorversie.
        var methode = lezer.Neem(1)[0];
        var naamLengte = lezer.UInt16();
        lezer.Neem(4); // Attributen.
        if ((vlaggen & 0x100) != 0)
        {
            gepakt |= (ulong)lezer.UInt32() << 32;
            lengte |= (ulong)lezer.UInt32() << 32;
        }

        var dataLengte = NaarLengte(gepakt);
        var naamveld = lezer.Neem(naamLengte);
        if (service || (vlaggen & 0xe0) == 0xe0)
            return new(RarBlokSoort.Overig, dataLengte);

        var naam = (vlaggen & 0x200) == 0 ? Encoding.Latin1.GetString(naamveld) : Rar4Naam.Decodeer(naamveld);
        return new(RarBlokSoort.Bestand, dataLengte, Normaliseer(naam), NaarLengte(lengte),
            methode == 0x30, (vlaggen & 4) != 0, (vlaggen & 1) != 0, (vlaggen & 2) != 0);
    }

    private static async ValueTask<byte[]> LeesHeaderAsync(Stream volume, int lengte, CancellationToken ct)
    {
        if (lengte < 0 || lengte > volume.Length - volume.Position)
            throw new InvalidDataException("De RAR-header is afgekapt of heeft een ongeldige lengte.");
        var bytes = new byte[lengte];
        await volume.ReadExactlyAsync(bytes, ct).ConfigureAwait(false);
        return bytes;
    }

    internal static string DecodeerUtf8(ReadOnlySpan<byte> bytes)
    {
        try
        {
            return Utf8.GetString(bytes);
        }
        catch (DecoderFallbackException fout)
        {
            throw new InvalidDataException("De RAR-bestandsnaam bevat ongeldige UTF-8.", fout);
        }
    }

    private static string Normaliseer(string naam)
    {
        if (naam.Length == 0 || naam.Contains('\0'))
            throw new InvalidDataException("De RAR-bestandsnaam ontbreekt of is ongeldig.");
        return naam.Replace('\\', '/');
    }

    private static long NaarLengte(ulong waarde)
        => waarde <= long.MaxValue ? (long)waarde : throw new InvalidDataException("Een lengte in de RAR-header is te groot.");

    private static ulong LeesVint(ReadOnlySpan<byte> data) => new VeldLezer(data).Vint();

    private ref struct VeldLezer(ReadOnlySpan<byte> data)
    {
        public ReadOnlySpan<byte> Rest { get; private set; } = data;

        public ReadOnlySpan<byte> Neem(ulong lengte)
        {
            if (lengte > (ulong)Rest.Length)
                throw new InvalidDataException("Een veld in de RAR-header is afgekapt.");
            var waarde = Rest[..(int)lengte];
            Rest = Rest[(int)lengte..];
            return waarde;
        }

        public ushort UInt16() => BinaryPrimitives.ReadUInt16LittleEndian(Neem(2));
        public uint UInt32() => BinaryPrimitives.ReadUInt32LittleEndian(Neem(4));

        public ulong Vint()
        {
            ulong waarde = 0;
            for (var verschuiving = 0; verschuiving <= 63; verschuiving += 7)
            {
                var deel = Neem(1)[0];
                if (verschuiving == 63 && deel > 1)
                    break;
                waarde |= (ulong)(deel & 0x7f) << verschuiving;
                if ((deel & 0x80) == 0)
                    return waarde;
            }

            throw new InvalidDataException("Een getal in de RAR-header is te groot.");
        }
    }
}
