using System.Globalization;
using System.Text.RegularExpressions;
using NZBstreamer.Core.Nntp;

namespace NZBstreamer.Core.Spotnet;

public sealed record SyncStatus(bool Bezig, long Laatste, long Hoogste, int Spots, int NieuwLaatsteRonde, DateTimeOffset? LaatsteRonde, string? Fout);

/// <summary>
/// Haalt nieuwe spotkoppen op (XOVER in blokken), controleert ze en bewaart alleen geverifieerde spots.
/// "DISPOSE &lt;messageid&gt;"-spots zijn verwijderverzoeken van de spotter zelf.
/// Eerste keer: vanaf <c>periodeDagen</c> geleden (binair zoeken op datum), null = alles wat de server heeft;
/// zonder periode-instelling de laatste <c>eersteKeer</c> artikelen.
/// </summary>
public sealed partial class SpotSync(SpotIndex index, Func<IOverzichtBron> bron, string groep = "free.pt", long eersteKeer = 200_000, int blok = 5_000, string? reactieGroep = "free.usenet", Func<(bool Ingesteld, int? Dagen)>? periode = null)
{
    private readonly SemaphoreSlim een = new(1, 1);
    private volatile SyncStatus status = new(false, 0, 0, 0, 0, null, null);

    public SyncStatus Status => status with { Laatste = index.Laatste(groep), Spots = index.Aantal() };

    /// <summary>Eén ronde tot de hoogste. Draait er al een, dan gebeurt er niets.</summary>
    public async Task<int> RondeAsync(CancellationToken ct = default)
    {
        if (!await een.WaitAsync(0, ct).ConfigureAwait(false)) return 0;
        var nieuw = 0;
        try
        {
            var b = bron();
            status = status with { Bezig = true, Fout = null };
            await GroepAsync(b, groep, (tot, regels) =>
            {
                var (spots, weg) = Verwerk(regels);
                return index.BewaarAsync(groep, tot, spots, weg, ct);
            }, n => status = status with { NieuwLaatsteRonde = nieuw += n }, h => status = status with { Hoogste = h }, ct).ConfigureAwait(false);
            // Reacties: alleen de koppen (spot + waardering); de tekst komt bij het openen van een spot.
            if (reactieGroep is not null)
                try
                {
                    await GroepAsync(b, reactieGroep, (tot, regels) =>
                    index.BewaarReactiesAsync(reactieGroep, tot, regels.Select(SpotReacties.UitOverzicht).OfType<(Reactie, string)>().ToList(), ct),
                    _ => { }, _ => { }, ct).ConfigureAwait(false);
                }
                catch (NntpFout e) when (e.Code == 411) { }               // server heeft geen reactiegroep: geen reacties
            status = status with { Bezig = false, NieuwLaatsteRonde = nieuw, LaatsteRonde = DateTimeOffset.UtcNow };
            return nieuw;
        }
        catch (Exception e) when (e is NntpFout or IOException or InvalidOperationException)
        {
            status = status with { Bezig = false, Fout = e.Message, LaatsteRonde = DateTimeOffset.UtcNow };
            return nieuw;
        }
        finally { een.Release(); }
    }

    /// <summary>XOVER in blokken vanaf het laatst verwerkte nummer (eerste keer: de laatste <c>eersteKeer</c>).</summary>
    private async Task GroepAsync(IOverzichtBron b, string g, Func<long, List<OverzichtRegel>, Task<int>> bewaar, Action<int> nieuw, Action<long> hoogste, CancellationToken ct)
    {
        var (laag, hoog) = await b.GroepAsync(g, ct).ConfigureAwait(false);
        hoogste(hoog);
        var laatste = index.Laatste(g);
        var begin = laatste > 0 ? laatste + 1
            : periode?.Invoke() is { Ingesteld: true } p
                ? p.Dagen is { } dagen ? await BeginVanafAsync(b, g, laag, hoog, DateTimeOffset.UtcNow.AddDays(-dagen), ct).ConfigureAwait(false) : laag
                : hoog - eersteKeer + 1;
        for (var van = Math.Max(laag, begin); van <= hoog; van += blok)
        {
            var tot = Math.Min(hoog, van + blok - 1);
            nieuw(await bewaar(tot, await b.OverzichtAsync(g, van, tot, ct).ConfigureAwait(false)).ConfigureAwait(false));
        }
    }

    /// <summary>Binair zoeken naar het eerste artikel op of na <paramref name="vanaf"/> (artikelnummers lopen op in tijd).</summary>
    internal static async Task<long> BeginVanafAsync(IOverzichtBron b, string g, long laag, long hoog, DateTimeOffset vanaf, CancellationToken ct)
    {
        long lo = laag, hi = hoog;
        while (hi - lo > 1000)
        {
            var mid = lo + (hi - lo) / 2;
            var regels = await b.OverzichtAsync(g, mid, Math.Min(hi, mid + 50), ct).ConfigureAwait(false);
            if (regels.FirstOrDefault(r => r.Datum.Length > 0) is not { } r) { lo = mid; continue; }   // gat: verder naar boven
            if (Datum(r.Datum) < vanaf) lo = mid; else hi = mid;
        }
        return lo;
    }

    internal static (List<SpotKop> Spots, List<(string, string)> Weg) Verwerk(IEnumerable<OverzichtRegel> regels)
    {
        var spots = new List<SpotKop>();
        var weg = new List<(string, string)>();
        foreach (var r in regels)
        {
            var kop = SpotKopLezer.Lees(r.Onderwerp, r.Van, Datum(r.Datum), r.MessageId);
            if (kop is not { Geverifieerd: true }) continue;
            if (Dispose().Match(kop.Titel) is { Success: true } m)
            {
                if (kop.SpotterId is not null) weg.Add((m.Groups[1].Value, kop.SpotterId));
                continue;
            }
            spots.Add(kop);
        }
        return (spots, weg);
    }

    /// <summary>RFC 5322-datum, zonder commentaar zoals "(UTC)"; onleesbaar = nu.</summary>
    internal static DateTimeOffset Datum(string tekst)
    {
        var t = Commentaar().Replace(tekst, "").Trim();
        if (DateTimeOffset.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeUniversal, out var d)) return d;
        // "Tue, 14 Nov 2023 22:13:20 GMT" e.d.
        return DateTimeOffset.TryParseExact(t.Replace("GMT", "+0000").Replace("UT ", "+0000 "), ["ddd, d MMM yyyy H:mm:ss zzz", "d MMM yyyy H:mm:ss zzz", "ddd, d MMM yyyy H:mm:ss zz00"],
            CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out d) ? d : DateTimeOffset.UtcNow;
    }

    [GeneratedRegex(@"\([^)]*\)")] private static partial Regex Commentaar();
    [GeneratedRegex(@"^DISPOSE\s+<?([^\s<>]+@[^\s<>]+)>?", RegexOptions.IgnoreCase)] private static partial Regex Dispose();
}
