using System.Collections.Concurrent;
using NZBstreamer.Core.Instellingen;
using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Core.Rar;

/// <summary>
/// Koppelt het wachtwoordboek aan opgeslagen NZB's (5.7): welke bekende wachtwoorden passen bij deze NZB
/// (via de spot: afzender + soort), en onthouden welk wachtwoord werkte (één keer per NZB tellen).
/// </summary>
public sealed class BekendeWachtwoorden(WachtwoordBoek boek, SpotIndex index, Func<WachtwoordInstellingen> instellingen)
{
    private readonly ConcurrentDictionary<string, byte> geteld = new();

    public int Max => Math.Clamp(instellingen().MaxKandidaten, 1, 50);

    /// <summary>Bekende kandidaten voor deze NZB (leeg als het boek uit staat).</summary>
    public IReadOnlyList<string> Voor(string nzbId)
    {
        if (!instellingen().Aan) return [];
        var h = index.Herkomst(nzbId);
        return boek.Kandidaten(h?.Afzender, h?.Categorie, Max);
    }

    /// <summary>Dit wachtwoord opende deze NZB. Streams vragen vaak opnieuw (Range): per NZB maar één keer tellen.</summary>
    public void Werkte(string nzbId, string? wachtwoord)
    {
        if (wachtwoord is null || !instellingen().Aan || !geteld.TryAdd(nzbId + "\n" + wachtwoord, 0)) return;
        var h = index.Herkomst(nzbId);
        boek.Werkte(wachtwoord, h?.Afzender, h?.Categorie);
    }
}
