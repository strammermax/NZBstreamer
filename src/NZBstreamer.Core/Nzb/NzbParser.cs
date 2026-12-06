using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;

namespace NZBstreamer.Core.Nzb;

public static partial class NzbParser
{
    private const string StandaardNamespace = "http://www.newzbin.com/DTD/2003/nzb";
    private const string HttpsNamespace = "https://www.newzbin.com/DTD/2003/nzb";   // sommige indexers

    public static NzbDocument Lees(Stream invoer)
    {
        ArgumentNullException.ThrowIfNull(invoer);
        var instellingen = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Ignore,   // echte NZB's hebben een DOCTYPE; negeren = niets uitvouwen of ophalen
            XmlResolver = null,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true,
            IgnoreWhitespace = true
        };

        try
        {
            using var xml = XmlReader.Create(invoer, instellingen);
            xml.MoveToContent();
            if (xml.NodeType != XmlNodeType.Element || xml.LocalName != "nzb" ||
                xml.NamespaceURI is not ("" or StandaardNamespace or HttpsNamespace))
                throw new NzbFout("Het document moet beginnen met een geldig NZB-element.");

            var ruimte = xml.NamespaceURI;
            var bestanden = new List<NzbBestand>();
            var metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            LeesKinderen(xml, ruimte, element =>
            {
                switch (element.LocalName)
                {
                    case "head":
                        LeesMetadata(element, ruimte, metadata);
                        break;
                    case "file":
                        bestanden.Add(LeesBestand(element, ruimte));
                        break;
                    default:
                        element.Skip();
                        break;
                }
            });

            // Lees ook na het NZB-element door om ongeldige XML te detecteren.
            while (xml.Read()) { }

            return new NzbDocument(bestanden.AsReadOnly(), new ReadOnlyDictionary<string, string>(metadata));
        }
        catch (XmlException fout)
        {
            throw new NzbFout($"Ongeldige NZB-XML op regel {fout.LineNumber}, kolom {fout.LinePosition}.", fout);
        }
        catch (OverflowException fout)
        {
            throw new NzbFout("De totale segmentgrootte van een NZB-bestand is te groot.", fout);
        }
    }

    private static void LeesMetadata(XmlReader xml, string ruimte, Dictionary<string, string> metadata)
    {
        LeesKinderen(xml, ruimte, element =>
        {
            var type = element.LocalName == "meta" ? element.GetAttribute("type") : null;
            if (string.IsNullOrWhiteSpace(type))
            {
                element.Skip();
                return;
            }

            metadata[type] = element.ReadElementContentAsString();
        });
    }

    private static NzbBestand LeesBestand(XmlReader xml, string ruimte)
    {
        var onderwerp = xml.GetAttribute("subject");
        if (string.IsNullOrWhiteSpace(onderwerp))
            throw new NzbFout("Een NZB-bestand mist een geldig onderwerp (subject).");

        var poster = xml.GetAttribute("poster") ?? "";
        var seconden = LeesGetal(xml, "date");
        if (seconden is < -62135596800 or > 253402300799)
            throw new NzbFout("De datum van een NZB-bestand valt buiten het ondersteunde bereik.");

        var groepen = new List<string>();
        var segmenten = new List<NzbSegment>();
        var nummers = new HashSet<int>();
        var gesorteerd = true;
        long totaleGrootte = 0;

        LeesKinderen(xml, ruimte, element =>
        {
            switch (element.LocalName)
            {
                case "groups":
                    LeesKinderen(element, ruimte, groep =>
                    {
                        if (groep.LocalName == "group")
                            groepen.Add(groep.ReadElementContentAsString().Trim());
                        else
                            groep.Skip();
                    });
                    break;
                case "segments":
                    LeesKinderen(element, ruimte, LeesSegment);
                    break;
                default:
                    element.Skip();
                    break;
            }
        });

        if (!gesorteerd)
            segmenten.Sort(static (links, rechts) => links.Nummer.CompareTo(rechts.Nummer));

        var segmentlijst = segmenten.AsReadOnly();
        IReadOnlyList<int> gaten = segmenten.Count > 0 && segmenten[^1].Nummer != segmenten.Count
            ? new OntbrekendeSegmenten(segmentlijst)
            : Array.Empty<int>();

        return new NzbBestand(onderwerp, poster, DateTimeOffset.FromUnixTimeSeconds(seconden),
            groepen.AsReadOnly(), segmentlijst, BepaalBestandsnaam(onderwerp), totaleGrootte, gaten);

        void LeesSegment(XmlReader element)
        {
            if (element.LocalName != "segment")
            {
                element.Skip();
                return;
            }

            var nummer = LeesGetal(element, "number");
            if (nummer is <= 0 or > int.MaxValue)
                throw new NzbFout("Een NZB-segment moet een geldig positief nummer hebben.");

            if (!nummers.Add((int)nummer))
            {
                element.Skip();
                return;
            }

            var bytes = LeesGetal(element, "bytes");
            if (bytes < 0)
                throw new NzbFout("De grootte van een NZB-segment mag niet negatief zijn.");

            var messageId = element.ReadElementContentAsString().Trim();
            if (messageId.Length >= 2 && messageId[0] == '<' && messageId[^1] == '>')
                messageId = messageId[1..^1].Trim();
            if (messageId.Length == 0 || messageId.AsSpan().ContainsAny('<', '>') ||
                messageId.AsSpan().ContainsAny(" \t\r\n"))
                throw new NzbFout("Een NZB-segment mist een geldig bericht-ID.");

            if (segmenten.Count != 0 && segmenten[^1].Nummer > nummer)
                gesorteerd = false;

            totaleGrootte = checked(totaleGrootte + bytes);
            segmenten.Add(new NzbSegment((int)nummer, bytes, messageId));
        }
    }

    private static void LeesKinderen(XmlReader xml, string ruimte, Action<XmlReader> leesKind)
    {
        if (xml.IsEmptyElement)
        {
            xml.Read();
            return;
        }

        xml.Read();
        while (xml.MoveToContent() == XmlNodeType.Element)
        {
            if (xml.NamespaceURI == ruimte)
                leesKind(xml);
            else
                xml.Skip();
        }

        if (xml.NodeType != XmlNodeType.EndElement)
            throw new NzbFout("Onverwachte tekst of een ontbrekende afsluiting in de NZB.");

        xml.Read();
    }

    private static long LeesGetal(XmlReader xml, string attribuut)
    {
        if (long.TryParse(xml.GetAttribute(attribuut), NumberStyles.Integer, CultureInfo.InvariantCulture, out var getal))
            return getal;

        throw new NzbFout($"Het attribuut '{attribuut}' op NZB-element '{xml.LocalName}' mist een geldig geheel getal.");
    }

    private static string BepaalBestandsnaam(string onderwerp)
    {
        var begin = onderwerp.IndexOf('"');
        var einde = begin < 0 ? -1 : onderwerp.IndexOf('"', begin + 1);
        if (einde > begin + 1)
            return onderwerp[(begin + 1)..einde];

        var match = Bestandswoord().Match(onderwerp);
        return match.Success ? match.Value : onderwerp.Trim();
    }

    [GeneratedRegex(@"[^\s""<>/\\]+\.[a-z0-9]{1,10}(?=$|[\s""\])>,;])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.RightToLeft)]
    private static partial Regex Bestandswoord();
}
