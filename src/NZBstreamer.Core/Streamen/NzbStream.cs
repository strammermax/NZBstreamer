using System.Collections.Concurrent;
using NZBstreamer.Core.Nntp;
using NZBstreamer.Core.Nzb;
using NZBstreamer.Core.Yenc;

namespace NZBstreamer.Core.Streamen;

/// <summary>
/// Leesbare, zoekbare stream over één bestand uit een NZB. Haalt alleen de segmenten op die nodig zijn,
/// laadt <c>vooruit</c> segmenten alvast en houdt een kleine cache aan. Geen data op schijf.
/// Aanname (yEnc-standaard): alle delen behalve het laatste zijn even groot; afwijkingen worden opgevangen
/// via de begin/einde-waarden in elk deel.
/// </summary>
public sealed class NzbStream : System.IO.Stream
{
    private sealed record Deel(byte[] Data, long Begin, int Lengte);   // Begin 0-gebaseerd

    private readonly NzbBestand bestand;
    private readonly IArtikelBron bron;
    private readonly int vooruit;
    private readonly Dictionary<int, NzbSegment> perNummer;
    private readonly ConcurrentDictionary<int, Task<Deel>> cache = new();
    private readonly long deelGrootte;
    private long positie;
    private long doorlopend;          // bytes achter elkaar gelezen sinds de laatste sprong
    private long vorigeEinde = -1;

    /// <summary>Pas vooruitladen na zoveel doorlopend gelezen bytes (niet bij losse headers, zoals RAR-koppen).</summary>
    public const int DoorlopendVoorVooruit = 256 * 1024;

    private NzbStream(NzbBestand bestand, IArtikelBron bron, int vooruit, Deel eerste, long lengte)
    {
        this.bestand = bestand;
        this.bron = bron;
        this.vooruit = vooruit;
        perNummer = bestand.Segmenten.ToDictionary(s => s.Nummer);
        deelGrootte = eerste.Lengte;
        Length = lengte;
        cache[1] = Task.FromResult(eerste);
    }

    public override long Length { get; }
    public string Naam => bestand.Bestandsnaam;

    /// <summary>Opent de stream: haalt segment 1 op voor de echte bestandsgrootte en de deelgrootte.</summary>
    public static async Task<NzbStream> OpenAsync(NzbBestand bestand, IArtikelBron bron, int vooruit = 8, CancellationToken ct = default)
    {
        if (bestand.Segmenten.Count == 0 || bestand.Segmenten[0].Nummer != 1)
            throw new IOException($"Eerste segment van {bestand.Bestandsnaam} ontbreekt in de NZB.");
        var (eerste, totaal) = await HaalAsync(bron, bestand.Segmenten[0], ct).ConfigureAwait(false);
        if (eerste.Lengte == 0 || totaal <= 0) throw new IOException("Leeg eerste segment.");
        return new NzbStream(bestand, bron, Math.Max(0, vooruit), eerste, totaal);
    }

    private static async Task<(Deel, long)> HaalAsync(IArtikelBron bron, NzbSegment s, CancellationToken ct)
    {
        byte[] artikel;
        try { artikel = await bron.HaalBodyAsync(s.MessageId, ct).ConfigureAwait(false); }
        catch (ArtikelNietGevonden e) { throw new IOException($"Segment {s.Nummer} staat niet meer op de newsserver.", e); }
        var doel = new byte[artikel.Length];                     // gedecodeerd is altijd kleiner
        var info = YencDecoder.Decodeer(artikel, doel, out var n);
        return (new Deel(doel, info.Begin - 1, n), info.TotaleGrootte);
    }

    private Task<Deel> Segment(int nummer, CancellationToken ct)
    {
        if (!perNummer.TryGetValue(nummer, out var s))
            return Task.FromException<Deel>(new IOException($"Segment {nummer} ontbreekt in de NZB."));
        return cache.GetOrAdd(nummer, _ => Task.Run(async () => (await HaalAsync(bron, s, CancellationToken.None).ConfigureAwait(false)).Item1, ct));
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
    {
        if (positie >= Length || buffer.Length == 0) return 0;
        var nummer = (int)(positie / deelGrootte) + 1;
        Deel deel;
        for (var poging = 0; ; poging++)                         // corrigeer bij afwijkende deelgroottes
        {
            deel = await Segment(nummer, ct).ConfigureAwait(false);
            if (positie < deel.Begin && poging < 64 && nummer > 1) nummer--;
            else if (positie >= deel.Begin + deel.Lengte && poging < 64 && perNummer.ContainsKey(nummer + 1)) nummer++;
            else break;
        }
        if (positie < deel.Begin || positie >= deel.Begin + deel.Lengte)
            throw new IOException($"Positie {positie} valt in geen enkel segment.");

        doorlopend = positie == vorigeEinde ? doorlopend : 0;
        if (doorlopend >= DoorlopendVoorVooruit) VooruitLaden(nummer, ct);
        else Opruimen(nummer);
        var vanaf = (int)(positie - deel.Begin);
        var aantal = Math.Min(buffer.Length, deel.Lengte - vanaf);
        deel.Data.AsMemory(vanaf, aantal).CopyTo(buffer);
        positie += aantal;
        doorlopend += aantal;
        vorigeEinde = positie;
        return aantal;
    }

    private void Opruimen(int nummer)
    {
        foreach (var oud in cache.Keys)                          // cache klein houden
            if (oud < nummer - 2 || oud > nummer + vooruit + 2) cache.TryRemove(oud, out _);
    }

    private void VooruitLaden(int nummer, CancellationToken ct)
    {
        Opruimen(nummer);
        for (var i = 1; i <= vooruit; i++)
            if (perNummer.ContainsKey(nummer + i)) _ = Segment(nummer + i, ct).ContinueWith(static t => _ = t.Exception, TaskScheduler.Default);
    }

    public override int Read(byte[] buffer, int offset, int count) => ReadAsync(buffer.AsMemory(offset, count)).AsTask().GetAwaiter().GetResult();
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
}
