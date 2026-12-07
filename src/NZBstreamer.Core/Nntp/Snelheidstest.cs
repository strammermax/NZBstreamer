using System.Diagnostics;
using NZBstreamer.Core.Nzb;

namespace NZBstreamer.Core.Nntp;

public sealed record SnelheidMeting(int Verbindingen, double MBps, int Segmenten, string? Fout = null);

/// <summary>
/// Meet per aantal verbindingen hoeveel MB/s de newsserver levert (idee uit onze plugin UsenetTurbo). Haalt echte
/// segmenten van een NZB op, elke ronde andere, zodat de servercache de meting niet vertekent.
/// </summary>
public static class Snelheidstest
{
    public static async Task<List<SnelheidMeting>> MeetAsync(NntpInstellingen basis, NzbDocument nzb, IReadOnlyList<int> stappen, TimeSpan perStap, CancellationToken ct, Action<long>? bytesOntvangen = null)
    {
        var segmenten = nzb.Bestanden.OrderByDescending(b => b.TotaleGrootte).SelectMany(b => b.Segmenten).Select(s => s.MessageId).ToList();
        var uit = new List<SnelheidMeting>();
        var volgende = 0;
        foreach (var n in stappen)
        {
            ct.ThrowIfCancellationRequested();
            await using var pool = new NntpPool(basis with { MaxVerbindingen = n, BytesOntvangen = bytesOntvangen });
            long bytes = 0;
            var aantal = 0;
            string? fout = null;
            var klok = Stopwatch.StartNew();
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
            stop.CancelAfter(perStap);
            try
            {
                await Parallel.ForEachAsync(Enumerable.Range(0, n), new ParallelOptions { MaxDegreeOfParallelism = n }, async (_, c) =>
                {
                    while (!stop.IsCancellationRequested)
                    {
                        var i = Interlocked.Increment(ref volgende) - 1;
                        if (i >= segmenten.Count) return;
                        try
                        {
                            var body = await pool.HaalBodyAsync(segmenten[i], stop.Token).ConfigureAwait(false);
                            Interlocked.Add(ref bytes, body.Length);
                            Interlocked.Increment(ref aantal);
                        }
                        catch (ArtikelNietGevonden) { }
                    }
                }).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
            catch (NntpFout e) { fout = e.Message; }
            catch (IOException e) { fout = e.Message; }
            var sec = Math.Max(0.001, klok.Elapsed.TotalSeconds);
            uit.Add(new SnelheidMeting(n, Math.Round(bytes / 1048576.0 / sec, 1), aantal, fout));
            if (volgende >= segmenten.Count) break;                          // NZB op
        }
        return uit;
    }
}
