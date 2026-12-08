using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using NZBstreamer.Core.Nntp;
using NZBstreamer.Core.Nzb;
using NZBstreamer.Core.Rar;

namespace NZBstreamer.Core.Streamen;

/// <param name="Wachtwoord">Het wachtwoord dat het archief opende (null = geen nodig). Nooit naar de client sturen.</param>
public sealed record Afspeelbaar(string Naam, long Grootte, bool InRar, string? Wachtwoord = null);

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

    /// <param name="wachtwoord">Voor RAR met wachtwoord: eerst dit, dan de NZB-metadata (<c>password</c>), dan <paramref name="beschrijving"/>.</param>
    /// <param name="beschrijving">Spottekst waarin een wachtwoord kan staan ("wachtwoord: …").</param>
    /// <param name="bekend">Daarna: bekende wachtwoorden uit het wachtwoordboek (5.7).</param>
    /// <param name="max">Hoeveel kandidaten maximaal.</param>
    public async Task<(Stream Stroom, Afspeelbaar Info)> OpenAsync(string sleutel, NzbDocument nzb, string? bestand, string? wachtwoord, CancellationToken ct, string? beschrijving = null,
        IEnumerable<string>? bekend = null, int max = WachtwoordKandidaten.Maximum)
    {
        Opruimen();
        var kandidaten = WachtwoordKandidaten.MaakTot(max, [wachtwoord, WachtwoordUit(nzb)], WachtwoordKandidaten.UitTekst(beschrijving), bekend ?? []);
        var sessiesleutel = $"{sleutel}|{bestand}|{Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(string.Join('\n', kandidaten))))}";
        var lui = sessies.GetOrAdd(sessiesleutel, _ => new Lazy<Task<Sessie>>(() => MaakAsync(nzb, bestand, kandidaten)));
        Sessie s;
        try { s = await lui.Value.WaitAsync(ct).ConfigureAwait(false); }
        catch when (lui.Value.IsFaulted) { sessies.TryRemove(new(sessiesleutel, lui)); throw; }
        Interlocked.Exchange(ref s.LaatstGebruikt, Environment.TickCount64);
        return (await s.Open().ConfigureAwait(false), s.Info);
    }

    private async Task<Sessie> MaakAsync(NzbDocument nzb, string? bestand, IReadOnlyList<string> kandidaten)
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
        // Headers: eerst zonder wachtwoord; zijn ze versleuteld, dan de kandidaten één voor één (controlewaarde = snel).
        string? wachtwoord = null;
        RarInhoud inhoud;
        try { inhoud = await RarArchief.LeesAsync(volumes, null, ct).ConfigureAwait(false); }
        catch (RarWachtwoordNodig) when (kandidaten.Count > 0)
        {
            (inhoud, wachtwoord) = await ProbeerAsync(kandidaten, async k => await RarArchief.LeesAsync(volumes, k, ct).ConfigureAwait(false)).ConfigureAwait(false);
        }
        var item = (bestand is null
                ? inhoud.Items.Where(i => NzbOpslag.IsVideo(i.Naam)).MaxBy(i => i.Grootte)
                : inhoud.Items.FirstOrDefault(i => i.Naam == bestand || Path.GetFileName(i.Naam) == bestand))
            ?? throw new GeenVideo("Geen videobestand in het RAR-archief.");
        if (item.Versleuteld && wachtwoord is null && kandidaten.Count > 0)
            (_, wachtwoord) = await ProbeerAsync(kandidaten, async k => { await RarStream.ControleerWachtwoordAsync(item, volumes, k, ct).ConfigureAwait(false); return true; }).ConfigureAwait(false);
        else await RarStream.ControleerWachtwoordAsync(item, volumes, wachtwoord, ct).ConfigureAwait(false);   // ook: store/versleuteld, gooit NotSupportedException
        return new Sessie(new(Path.GetFileName(item.Naam), item.Grootte, true, wachtwoord), () => Task.FromResult(RarStream.Open(item, volumes, wachtwoord)));
    }

    /// <summary>Wat zit er in het RAR-archief? Wachtwoorden in dezelfde volgorde als bij afspelen.</summary>
    public async Task<IReadOnlyList<RarNaam>> InhoudAsync(NzbDocument nzb, string? wachtwoord, CancellationToken ct, string? beschrijving = null,
        IEnumerable<string>? bekend = null, int max = WachtwoordKandidaten.Maximum)
    {
        var delen = nzb.Bestanden.Where(b => IsRarVolume(b.Bestandsnaam)).ToList();     // al gesorteerd (NzbDocument.Sorteer)
        if (delen.Count == 0) throw new GeenVideo("Geen RAR-archief in deze NZB.");
        var kandidaten = WachtwoordKandidaten.MaakTot(max, [wachtwoord, WachtwoordUit(nzb)], WachtwoordKandidaten.UitTekst(beschrijving), bekend ?? []);

        // Bij meer delen staan latere bestanden (bijv. de rest van een album) alleen in de volgende delen.
        if (delen.Count > 1)
        {
            var volumes = new List<Stream>(delen.Count);
            try
            {
                foreach (var deel in delen) volumes.Add(await NzbStream.OpenAsync(deel, bron(), ct: ct).ConfigureAwait(false));
                var inhoud = await MetWachtwoordAsync(kandidaten, k => RarArchief.LeesAsync(volumes, k, ct)).ConfigureAwait(false);
                return inhoud.Items.Select(i => new RarNaam(i.Naam, i.Grootte, i.Versleuteld)).ToList();
            }
            catch (Exception e) when (e is IOException or InvalidDataException or NntpFout) { }   // onvolledig: dan alleen het eerste deel
            finally
            {
                foreach (var v in volumes) await v.DisposeAsync().ConfigureAwait(false);
            }
        }

        await using var volume = await NzbStream.OpenAsync(delen[0], bron(), ct: ct).ConfigureAwait(false);
        return await MetWachtwoordAsync(kandidaten, k => RarArchief.NamenAsync(volume, k, ct)).ConfigureAwait(false);
    }

    /// <summary>Eerst zonder wachtwoord; zijn de headers versleuteld, dan de kandidaten.</summary>
    private static async Task<T> MetWachtwoordAsync<T>(IReadOnlyList<string> kandidaten, Func<string?, Task<T>> lees)
    {
        try { return await lees(null).ConfigureAwait(false); }
        catch (RarWachtwoordNodig) when (kandidaten.Count > 0)
        {
            return (await ProbeerAsync(kandidaten, k => lees(k)).ConfigureAwait(false)).Item1;
        }
    }

    /// <summary>Probeert de kandidaten; de eerste zonder <see cref="RarWachtwoordFout"/> wint. Anders: wachtwoord klopt niet.</summary>
    private static async Task<(T, string)> ProbeerAsync<T>(IReadOnlyList<string> kandidaten, Func<string, Task<T>> poging)
    {
        foreach (var k in kandidaten)
        {
            try { return (await poging(k).ConfigureAwait(false), k); }
            catch (RarWachtwoordFout) { }
        }
        throw new RarWachtwoordFout();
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

    /// <summary>Wachtwoord uit de NZB-kop (<c>&lt;meta type="password"&gt;</c>), als dat er is.</summary>
    public static string? WachtwoordUit(NzbDocument nzb)
        => nzb.Metadata.TryGetValue("password", out var w) && !string.IsNullOrWhiteSpace(w) ? w.Trim() : null;

    public static bool IsRarVolume(string naam) => RarVolume().IsMatch(naam);

    [GeneratedRegex(@"\.(rar|r\d{2,3})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RarVolume();
}

public sealed class GeenVideo(string melding) : Exception(melding);
