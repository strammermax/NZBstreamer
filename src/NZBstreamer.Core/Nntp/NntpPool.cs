using System.Collections.Concurrent;

namespace NZBstreamer.Core.Nntp;

/// <summary>
/// Adapter voor <see cref="IArtikelBron"/>: hergebruikt maximaal <c>MaxVerbindingen</c> verbindingen.
/// Een kapotte verbinding wordt weggegooid en het verzoek één keer opnieuw geprobeerd op een nieuwe.
/// </summary>
public sealed class NntpPool(NntpInstellingen instellingen) : IArtikelBron, IAsyncDisposable
{
    private readonly SemaphoreSlim plaatsen = new(instellingen.MaxVerbindingen, instellingen.MaxVerbindingen);
    private readonly ConcurrentBag<NntpVerbinding> vrij = [];
    private int open;

    /// <summary>Aantal open verbindingen (voor status en tests).</summary>
    public int Open => Volatile.Read(ref open);

    public async Task<byte[]> HaalBodyAsync(string messageId, CancellationToken ct = default)
    {
        await plaatsen.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            for (var poging = 1; ; poging++)
            {
                var v = vrij.TryTake(out var bestaand) ? bestaand : await NieuwAsync(ct).ConfigureAwait(false);
                try
                {
                    var body = await v.BodyAsync(messageId, ct).ConfigureAwait(false);
                    vrij.Add(v);
                    return body;
                }
                catch (NntpFout) when (!v.Kapot)
                {
                    vrij.Add(v);          // bijv. 430: verbinding is nog goed
                    throw;
                }
                catch (Exception e) when (v.Kapot && poging == 1 && !ct.IsCancellationRequested && e is IOException or NntpFout or OperationCanceledException)
                {
                    await WeggooienAsync(v).ConfigureAwait(false);   // opnieuw op een verse verbinding
                }
                catch
                {
                    await WeggooienAsync(v).ConfigureAwait(false);
                    throw;
                }
            }
        }
        finally
        {
            plaatsen.Release();
        }
    }

    private async Task<NntpVerbinding> NieuwAsync(CancellationToken ct)
    {
        var v = await NntpVerbinding.VerbindAsync(instellingen, ct).ConfigureAwait(false);
        Interlocked.Increment(ref open);
        return v;
    }

    private async Task WeggooienAsync(NntpVerbinding v)
    {
        Interlocked.Decrement(ref open);
        await v.DisposeAsync().ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        while (vrij.TryTake(out var v)) await WeggooienAsync(v).ConfigureAwait(false);
        plaatsen.Dispose();
    }
}
