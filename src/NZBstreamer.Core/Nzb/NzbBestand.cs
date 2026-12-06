using System.Collections;

namespace NZBstreamer.Core.Nzb;

public sealed record NzbBestand(
    string Onderwerp,
    string Poster,
    DateTimeOffset Datum,
    IReadOnlyList<string> Groepen,
    IReadOnlyList<NzbSegment> Segmenten,
    string Bestandsnaam,
    long TotaleGrootte,
    IReadOnlyList<int> OntbrekendeSegmenten);

public readonly record struct NzbSegment(int Nummer, long Bytes, string MessageId);

public sealed class NzbFout(string bericht, Exception? oorzaak = null) : Exception(bericht, oorzaak);

// Bewaar de gaten impliciet, ook als een NZB een zeer hoog segmentnummer opgeeft.
internal sealed class OntbrekendeSegmenten(IReadOnlyList<NzbSegment> segmenten) : IReadOnlyList<int>
{
    public int Count => segmenten.Count == 0 ? 0 : segmenten[^1].Nummer - segmenten.Count;

    public int this[int index]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);

            var links = 0;
            var rechts = segmenten.Count - 1;
            while (links < rechts)
            {
                var midden = links + (rechts - links) / 2;
                var gaten = segmenten[midden].Nummer - midden - 1;
                if (gaten <= index)
                    links = midden + 1;
                else
                    rechts = midden;
            }

            return links + index + 1;
        }
    }

    public IEnumerator<int> GetEnumerator()
    {
        var vorig = 0;
        foreach (var segment in segmenten)
        {
            for (var nummer = vorig + 1; nummer < segment.Nummer; nummer++)
                yield return nummer;
            vorig = segment.Nummer;
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
