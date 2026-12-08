using System.Collections.Concurrent;

namespace NZBstreamer.Core.Nntp;

/// <summary>
/// Adapter voor <see cref="IArtikelBron"/>: hergebruikt maximaal <c>MaxVerbindingen</c> verbindingen.
/// Een kapotte verbinding wordt weggegooid en het verzoek één keer opnieuw geprobeerd op een nieuwe.
/// </summary>
public sealed class NntpPool(NntpInstellingen instellingen) : IArtikelBron, IOverzichtBron, IAsyncDisposable
{
    private readonly SemaphoreSlim plaatsen = new(instellingen.MaxVerbindingen, instellingen.MaxVerbindingen);
    private readonly ConcurrentBag<NntpVerbinding> vrij = [];
    private int open;

    /// <summary>Aantal open verbindingen (voor status en tests).</summary>
    public int Open => Volatile.Read(ref open);

    public Task<byte[]> HaalBodyAsync(string messageId, CancellationToken ct = default)
        => MetVerbindingAsync(v => v.BodyAsync(messageId, ct), ct);

    public Task<byte[]> HaalBodyAsync(string messageId, int maxBytes, CancellationToken ct = default)
        => MetVerbindingAsync(v => v.BodyAsync(messageId, maxBytes, ct), ct);

    public Task<bool> BestaatAsync(string messageId, CancellationToken ct = default)
        => MetVerbindingAsync(v => v.StatAsync(messageId, ct), ct);

    public Task<List<string>> HaalKopAsync(string messageId, CancellationToken ct = default)
        => MetVerbindingAsync(v => v.KopAsync(messageId, ct), ct);

    public Task<(long Laag, long Hoog)> GroepAsync(string groep, CancellationToken ct = default)
        => MetVerbindingAsync(v => v.GroepAsync(groep, ct), ct);

    /// <summary>GROUP + XOVER op dezelfde verbinding.</summary>
    public Task<List<OverzichtRegel>> OverzichtAsync(string groep, long van, long tot, CancellationToken ct = default)
        => MetVerbindingAsync(async v => { await v.GroepAsync(groep, ct).ConfigureAwait(false); return await v.XoverAsync(van, tot, ct).ConfigureAwait(false); }, ct);

    private async Task<T> MetVerbindingAsync<T>(Func<NntpVerbinding, Task<T>> werk, CancellationToken ct)
    {
        await plaatsen.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            for (var poging = 1; ; poging++)
            {
                // Tweede poging: de andere stilstaande verbindingen zijn dan meestal ook door de server gesloten.
                if (poging > 1)
                    while (vrij.TryTake(out var oud)) await WeggooienAsync(oud).ConfigureAwait(false);
                var v = vrij.TryTake(out var bestaand) ? bestaand : await NieuwAsync(ct).ConfigureAwait(false);
                try
                {
                    var uitslag = await werk(v).ConfigureAwait(false);
                    vrij.Add(v);
                    return uitslag;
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
