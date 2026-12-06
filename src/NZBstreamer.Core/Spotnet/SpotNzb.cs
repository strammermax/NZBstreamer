using NZBstreamer.Core.Nntp;
using NZBstreamer.Core.Nzb;
using NZBstreamer.Core.Streamen;

namespace NZBstreamer.Core.Spotnet;

public enum SpotNzbUitslag { Ok, Geen, Uitvoerbaar }

/// <summary>
/// De NZB van een spot ophalen en bewaren (voor de knop in de client en de automatische bibliotheek, 5.4).
/// Bevat de NZB een programma (.exe e.d.), dan wordt de spot verborgen: vrijwel zeker malware.
/// Gooit <see cref="ArtikelNietGevonden"/>, <see cref="NntpFout"/>, <see cref="NzbFout"/> of InvalidDataException.
/// </summary>
public static class SpotNzb
{
    public static async Task<(SpotNzbUitslag Uitslag, string? Id, NzbDocument? Nzb)> HaalAsync(
        SpotVoorlader voorlader, IArtikelBron bron, NzbOpslag opslag, SpotIndex index, string messageId, CancellationToken ct)
    {
        if (await voorlader.DetailAsync(messageId, ct).ConfigureAwait(false) is not { Nzb.Count: > 0 } s) return (SpotNzbUitslag.Geen, null, null);
        var bytes = await SpotDetail.LeesBinairAsync(bron, s.Nzb, gecomprimeerd: true, NzbOpslag.MaxGrootte, ct).ConfigureAwait(false);
        var (id, nzb) = opslag.Bewaar(bytes);
        await index.ZetNzbSpotAsync(id, messageId, ct).ConfigureAwait(false);
        if (SpotIndex.HeeftUitvoerbaar(nzb.Bestanden.Select(b => b.Bestandsnaam)))
        {
            await index.VerbergAsync(messageId, "uitvoerbaar bestand", ct).ConfigureAwait(false);
            return (SpotNzbUitslag.Uitvoerbaar, id, nzb);
        }
        return (SpotNzbUitslag.Ok, id, nzb);
    }
}
