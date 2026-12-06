using NZBstreamer.Core.Instellingen;
using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Core.Bibliotheek;

/// <summary>Wat een automatische ronde deed (voor log en tests).</summary>
public sealed record AutoUitslag(int Toegevoegd, int Verwijderd, int Overgeslagen);

/// <summary>
/// Automatische bibliotheek (5.4, zoals de terugkijkperiode van MovieSeriesStreamer): films en afleveringen (categorie
/// beeld) van de laatste <c>TerugkijkDagen</c> die nog niet in de bibliotheek staan, krijgen de beste versie volgens de
/// releasevoorkeur. Wat automatisch kwam en ouder is dan de periode, gaat er weer uit; met de hand toegevoegd blijft.
/// </summary>
public sealed class AutoBibliotheek(SpotIndex index, StrmBibliotheek bibliotheek, TimeProvider? tijd = null)
{
    /// <summary>
    /// Eén ronde. <paramref name="haalNzb"/> haalt de NZB van een spot (messageId → nzbId, null = mislukt of verdacht);
    /// <paramref name="info"/> geeft optioneel titel en jaar (TMDB).
    /// </summary>
    public async Task<AutoUitslag> RondeAsync(BibliotheekInstellingen b, ReleaseVoorkeur voorkeur,
        Func<string, CancellationToken, Task<string?>> haalNzb, Func<string, CancellationToken, Task<(string? Titel, int? Jaar)>>? info = null,
        CancellationToken ct = default)
    {
        if (!b.Ingesteld) return new(0, 0, 0);
        var dagen = Math.Clamp(b.TerugkijkDagen, 1, 365);
        var grens = (tijd ?? TimeProvider.System).GetUtcNow().AddDays(-dagen);

        // Opruimen: automatisch toegevoegd en ouder dan de periode.
        var weg = 0;
        foreach (var item in bibliotheek.Lijst().Where(i => i.Automatisch && i.Toegevoegd < grens))
            if (bibliotheek.Verwijder(b.Map!, item.NzbId)) weg++;
        if (!b.Automatisch) return new(0, weg, 0);

        int erbij = 0, over = 0, max = Math.Clamp(b.MaxPerRonde, 1, 100);
        for (var pagina = 1; erbij < max && pagina <= 50; pagina++)
        {
            var lijst = index.Zoek(new SpotZoekVraag(Categorie: 0, Gegroepeerd: true, Pagina: pagina, PerPagina: 100)).Spots;
            if (lijst.Count == 0) break;
            foreach (var rij in lijst)
            {
                if (rij.Datum < grens) return new(erbij, weg, over);           // nieuwste eerst: de rest is te oud
                if (rij.Groep is not { } groep || bibliotheek.HeeftGroep(groep)) continue;
                var versies = index.Zoek(new SpotZoekVraag(Groep: groep, PerPagina: 200)).Spots;
                if (ReleaseKeuze.Kies(versies, voorkeur) is not { } beste) { over++; continue; }
                var nzbId = await haalNzb(beste.MessageId, ct).ConfigureAwait(false);
                if (nzbId is null) { over++; continue; }
                var (titel, jaar) = info is null ? (null, null) : await info(beste.Titel, ct).ConfigureAwait(false);
                bibliotheek.VoegToe(b.Map!, b.BasisUrl!, nzbId, beste.Titel, titel, jaar, groep, automatisch: true);
                if (++erbij >= max) break;
            }
        }
        return new(erbij, weg, over);
    }
}
