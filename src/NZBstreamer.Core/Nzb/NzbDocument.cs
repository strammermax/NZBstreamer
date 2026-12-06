using System.Globalization;
using System.Text.RegularExpressions;

namespace NZBstreamer.Core.Nzb;

public sealed partial record NzbDocument(
    IReadOnlyList<NzbBestand> Bestanden,
    IReadOnlyDictionary<string, string> Metadata)
{
    public NzbDocument Sorteer() => this with
    {
        Bestanden = Array.AsReadOnly(Bestanden
            .Select(bestand => (Bestand: bestand, Sleutel: Sorteersleutel(bestand.Bestandsnaam)))
            .OrderBy(item => item.Bestand.Bestandsnaam.EndsWith(".par2", StringComparison.OrdinalIgnoreCase))
            .ThenBy(item => item.Sleutel.Naam, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Sleutel.Deel)
            .ThenBy(item => item.Bestand.Bestandsnaam, StringComparer.OrdinalIgnoreCase)
            .Select(item => item.Bestand)
            .ToArray())
    };

    private static (string Naam, long Deel) Sorteersleutel(string naam)
    {
        var match = Volumenaam().Match(naam);
        if (!match.Success)
            return (naam, 0);

        var deel = long.Parse(match.Groups["nummer"].ValueSpan, CultureInfo.InvariantCulture);
        var extensie = match.Groups["zevenzip"].Success ? ".7z" : ".rar";
        return (naam[..match.Index] + extensie, deel + 1);
    }

    [GeneratedRegex(@"(?:\.part(?<nummer>[0-9]{1,18})\.rar|\.r(?<nummer>[0-9]{2})|(?<zevenzip>\.7z)\.(?<nummer>[0-9]{1,18}))$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Volumenaam();
}
