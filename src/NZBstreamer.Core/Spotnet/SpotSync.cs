using System.Globalization;
using System.Text.RegularExpressions;
using NZBstreamer.Core.Nntp;

namespace NZBstreamer.Core.Spotnet;

public sealed record SyncStatus(bool Bezig, long Laatste, long Hoogste, int Spots, int NieuwLaatsteRonde, DateTimeOffset? LaatsteRonde, string? Fout);

/// <summary>
/// Haalt nieuwe spotkoppen op (XOVER in blokken), controleert ze en bewaart alleen geverifieerde spots.
/// "DISPOSE &lt;messageid&gt;"-spots zijn verwijderverzoeken van de spotter zelf.
/// Eerste keer: alleen de laatste <c>eersteKeer</c> artikelen (niet de hele groep van miljoenen).
/// </summary>
public sealed partial class SpotSync(SpotIndex index, Func<IOverzichtBron> bron, string groep = "free.pt", long eersteKeer = 200_000, int blok = 5_000)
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
            var (laag, hoog) = await b.GroepAsync(groep, ct).ConfigureAwait(false);
            var laatste = index.Laatste(groep);
            var van = Math.Max(laag, laatste == 0 ? hoog - eersteKeer + 1 : laatste + 1);
            status = status with { Bezig = true, Hoogste = hoog, Fout = null };
            for (; van <= hoog; van += blok)
            {
                var tot = Math.Min(hoog, van + blok - 1);
                var regels = await b.OverzichtAsync(groep, van, tot, ct).ConfigureAwait(false);
                var (spots, weg) = Verwerk(regels);
                nieuw += await index.BewaarAsync(groep, tot, spots, weg, ct).ConfigureAwait(false);
                status = status with { NieuwLaatsteRonde = nieuw };
            }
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
