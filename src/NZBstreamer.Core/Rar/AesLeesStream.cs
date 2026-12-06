using System.Security.Cryptography;

namespace NZBstreamer.Core.Rar;

/// <summary>
/// Ontsleutelt AES-CBC tijdens het lezen, met zoeken: blok k = AES⁻¹(C[k]) XOR C[k-1] (C[-1] = IV).
/// Daardoor hoeft bij een sprong alleen het vorige versleutelde blok gelezen te worden.
/// </summary>
internal sealed class AesLeesStream : Stream
{
    private const int MaxBlokkenPerLezing = 4096;               // 64 KB per keer
    private readonly Stream bron;
    private readonly Aes aes;
    private readonly byte[] iv;
    private long positie;

    public AesLeesStream(Stream bron, byte[] sleutel, byte[] iv, long lengte)
    {
        if (iv.Length != 16) throw new InvalidDataException("Ongeldige AES-IV.");
        if (bron.Length % 16 != 0 || lengte > bron.Length || bron.Length - lengte >= 16 && lengte != 0)
            throw new InvalidDataException("De versleutelde RAR-data heeft niet de verwachte lengte.");
        this.bron = bron;
        this.iv = iv;
        Length = lengte;
        aes = Aes.Create();
        aes.Key = sleutel;
    }

    public override long Length { get; }

    public override int Read(Span<byte> buffer)
    {
        if (positie >= Length || buffer.IsEmpty) return 0;
        var blok = positie / 16;
        var binnen = (int)(positie % 16);
        var totaalBlokken = (bron.Length / 16);
        var blokken = (int)Math.Min(Math.Min((binnen + buffer.Length + 15) / 16, MaxBlokkenPerLezing), totaalBlokken - blok);
        var vorige = new byte[16];
        if (blok == 0) iv.CopyTo(vorige, 0);
        else { bron.Position = (blok - 1) * 16; bron.ReadExactly(vorige); }
        bron.Position = blok * 16;
        var versleuteld = new byte[blokken * 16];
        bron.ReadExactly(versleuteld);
        var klaar = aes.DecryptCbc(versleuteld, vorige, PaddingMode.None);
        var aantal = (int)Math.Min(Math.Min(buffer.Length, klaar.Length - binnen), Length - positie);
        klaar.AsSpan(binnen, aantal).CopyTo(buffer);
        positie += aantal;
        return aantal;
    }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
    {
        // De bron (RarStream over NzbStreams) haalt data asynchroon op; lees eerst asynchroon in een buffer.
        if (positie >= Length || buffer.IsEmpty) return 0;
        var blok = positie / 16;
        var binnen = (int)(positie % 16);
        var blokken = (int)Math.Min(Math.Min((binnen + buffer.Length + 15) / 16, MaxBlokkenPerLezing), bron.Length / 16 - blok);
        var ruw = new byte[(blokken + 1) * 16];
        var vanaf = blok == 0 ? 0 : (blok - 1) * 16;
        bron.Position = vanaf;
        var nodig = blok == 0 ? blokken * 16 : ruw.Length;
        await bron.ReadExactlyAsync(ruw.AsMemory(0, nodig), ct).ConfigureAwait(false);
        var vorige = blok == 0 ? iv : ruw.AsSpan(0, 16).ToArray();
        var versleuteld = blok == 0 ? ruw.AsSpan(0, blokken * 16) : ruw.AsSpan(16, blokken * 16);
        var klaar = aes.DecryptCbc(versleuteld, vorige, PaddingMode.None);
        var aantal = (int)Math.Min(Math.Min(buffer.Length, klaar.Length - binnen), Length - positie);
        klaar.AsMemory(binnen, aantal).CopyTo(buffer);
        positie += aantal;
        return aantal;
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct) => ReadAsync(buffer.AsMemory(offset, count), ct).AsTask();

    public override long Seek(long offset, SeekOrigin origin)
    {
        var nieuw = origin switch { SeekOrigin.Begin => offset, SeekOrigin.Current => positie + offset, _ => Length + offset };
        ArgumentOutOfRangeException.ThrowIfNegative(nieuw, nameof(offset));
        return positie = nieuw;
    }

    public override long Position { get => positie; set => Seek(value, SeekOrigin.Begin); }
    public override bool CanRead => true;
    public override bool CanSeek => true;
    public override bool CanWrite => false;
    public override void Flush() { }
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing) { aes.Dispose(); bron.Dispose(); }
        base.Dispose(disposing);
    }
}
