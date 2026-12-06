using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using NZBstreamer.Core.Nntp;
using NZBstreamer.Core.Nzb;
using NZBstreamer.Core.Rar;

namespace NZBstreamer.Core.Streamen;

public sealed record Afspeelbaar(string Naam, long Grootte, bool InRar);

/// <summary>
/// Opent het af te spelen bestand van een NZB: een los videobestand, of het grootste videobestand in een RAR-archief
/// (store). Per NZB wordt de geopende toestand (volumes, RAR-index, segmentcache) kort bewaard, zodat de vele
/// Range-aanvragen van een speler niet telkens alle RAR-headers opnieuw ophalen.
/// </summary>
public sealed partial class StreamSessies(Func<IArtikelBron> bron, TimeSpan? houdVast = null, int maxSessies = 8)
{
    private sealed class Sessie(Afspeelbaar info, Func<Task<Stream>> open)
    {
        public Afspeelbaar Info { get; } = info;
        public Func<Task<Stream>> Open { get; } = open;
        public long LaatstGebruikt = Environment.TickCount64;
    }

    private readonly ConcurrentDictionary<string, Lazy<Task<Sessie>>> sessies = new();
    private readonly long houdVastMs = (long)(houdVast ?? TimeSpan.FromMinutes(15)).TotalMilliseconds;

    public async Task<(Stream Stroom, Afspeelbaar Info)> OpenAsync(string sleutel, NzbDocument nzb, string? bestand, CancellationToken ct)
    {
        Opruimen();
        var lui = sessies.GetOrAdd($"{sleutel}|{bestand}", _ => new Lazy<Task<Sessie>>(() => MaakAsync(nzb, bestand)));
        Sessie s;
        try { s = await lui.Value.WaitAsync(ct).ConfigureAwait(false); }
        catch when (lui.Value.IsFaulted) { sessies.TryRemove(new($"{sleutel}|{bestand}", lui)); throw; }
        Interlocked.Exchange(ref s.LaatstGebruikt, Environment.TickCount64);
        return (await s.Open().ConfigureAwait(false), s.Info);
    }

    private async Task<Sessie> MaakAsync(NzbDocument nzb, string? bestand)
    {
        var ct = CancellationToken.None;                           // gedeeld door meerdere aanvragen
        var los = bestand is null ? NzbOpslag.KiesVideo(nzb) : nzb.Bestanden.FirstOrDefault(b => b.Bestandsnaam == bestand && !IsRarVolume(b.Bestandsnaam));
        if (los is not null)
        {
            var eerste = await NzbStream.OpenAsync(los, bron(), ct: ct).ConfigureAwait(false);
            var gebruikt = 0;
            // Eerste aanvraag krijgt de al geopende stream; latere een nieuwe (eigen positie, segment 1 staat dan op de server-cache).
            return new Sessie(new(los.Bestandsnaam, eerste.Length, false),
                async () => Interlocked.Exchange(ref gebruikt, 1) == 0 ? (Stream)eerste : await NzbStream.OpenAsync(los, bron(), ct: ct).ConfigureAwait(false));
        }

        var delen = nzb.Bestanden.Where(b => IsRarVolume(b.Bestandsnaam)).ToList();   // al gesorteerd (NzbDocument.Sorteer)
        if (delen.Count == 0) throw new GeenVideo("Geen videobestand of RAR-archief in deze NZB.");
        var volumes = await Task.WhenAll(delen.Select(d => NzbStream.OpenAsync(d, bron(), ct: ct))).ConfigureAwait(false);
        var inhoud = await RarArchief.LeesAsync(volumes, ct).ConfigureAwait(false);
        var item = (bestand is null
                ? inhoud.Items.Where(i => NzbOpslag.IsVideo(i.Naam)).MaxBy(i => i.Grootte)
                : inhoud.Items.FirstOrDefault(i => i.Naam == bestand || Path.GetFileName(i.Naam) == bestand))
            ?? throw new GeenVideo("Geen videobestand in het RAR-archief.");
        _ = RarStream.Open(item, volumes);                          // controleert store/versleuteld; gooit NotSupportedException
        return new Sessie(new(Path.GetFileName(item.Naam), item.Grootte, true), () => Task.FromResult(RarStream.Open(item, volumes)));
    }

    /// <summary>Alle sessies vergeten (bijv. na nieuwe newsserver-instellingen).</summary>
    public void Leeg() => sessies.Clear();

    private void Opruimen()
    {
        var nu = Environment.TickCount64;
        foreach (var (k, v) in sessies)
            if (v.IsValueCreated && v.Value.IsCompletedSuccessfully && nu - Interlocked.Read(ref v.Value.Result.LaatstGebruikt) > houdVastMs)
                sessies.TryRemove(k, out _);
        while (sessies.Count > maxSessies)
        {
            var oudste = sessies.Where(p => p.Value.IsValueCreated && p.Value.Value.IsCompletedSuccessfully)
                .MinBy(p => p.Value.Value.Result.LaatstGebruikt);
            if (oudste.Key is null) break;
            sessies.TryRemove(oudste.Key, out _);
        }
    }

    public static bool IsRarVolume(string naam) => RarVolume().IsMatch(naam);

    [GeneratedRegex(@"\.(rar|r\d{2,3})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RarVolume();
}

public sealed class GeenVideo(string melding) : Exception(melding);
