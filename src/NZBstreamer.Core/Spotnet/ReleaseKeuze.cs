using NZBstreamer.Core.Instellingen;

namespace NZBstreamer.Core.Spotnet;

/// <summary>
/// Kiest uit versies van dezelfde film of aflevering de beste (5.1): eerst wat binnen de grenzen valt
/// (resolutie, grootte), dan hoogste resolutie, voorkeurscodec, waardering, aantal reacties en de nieuwste.
/// </summary>
public static class ReleaseKeuze
{
    public static SpotRij? Kies(IEnumerable<SpotRij> versies, ReleaseVoorkeur voorkeur) =>
        versies.Where(v => Past(v, voorkeur))
            .OrderByDescending(v => Resolutie(v.Titel))
            .ThenByDescending(v => voorkeur.Codec is { } c && string.Equals(ReleaseNaam.Lees(v.Titel).Codec, c, StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(v => v.Waardering ?? 5.5)            // geen cijfers = middelmatig, niet slechter dan een 3
            .ThenByDescending(v => v.Reacties)
            .ThenByDescending(v => v.Datum)
            .FirstOrDefault();

    internal static bool Past(SpotRij v, ReleaseVoorkeur voorkeur) =>
        Resolutie(v.Titel) <= voorkeur.MaxResolutie
        && (voorkeur.MaxGrootteGb is not { } gb || v.Grootte <= gb * 1024L * 1024 * 1024);

    /// <summary>2160/1080/720…; onbekend = 0 (valt nooit af, maar verliest van een bekende).</summary>
    internal static int Resolutie(string titel) =>
        ReleaseNaam.Lees(titel).Resolutie is { } r && int.TryParse(r.TrimEnd('p'), out var n) ? n : 0;
}
