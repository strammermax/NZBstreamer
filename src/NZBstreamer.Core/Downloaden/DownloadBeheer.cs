using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using NZBstreamer.Core.Nntp;
using NZBstreamer.Core.Nzb;
using NZBstreamer.Core.Streamen;
using NZBstreamer.Core.Yenc;

namespace NZBstreamer.Core.Downloaden;

/// <summary>Fase: wachten, downloaden, herstellen, uitpakken, klaar, fout. Gedaan/Totaal in bytes (downloaden en uitpakken);
/// bij uitpakken is Totaal de grootte van het archief, dus bij benadering. Ontbrekend = kapotte of ontbrekende stukjes.</summary>
public sealed record DownloadStatus(string Fase, int Procent, string? Melding = null, bool WachtwoordNodig = false, string? Video = null, long Grootte = 0, long Gedaan = 0, long Totaal = 0, int Ontbrekend = 0, double Snelheid = 0, long? RestSeconden = null);

/// <summary>Eén bestand van een klare download; <c>Nr</c> is het volgnummer waarmee het opgehaald wordt.</summary>
public sealed record DownloadBestand(int Nr, string Naam, long Grootte);

/// <summary>
/// "Eerst downloaden, dan afspelen" voor releases die niet te streamen zijn (gecomprimeerde RAR, 7z, ZIP).
/// Stappen: bestanden ophalen (zonder PAR2) → alleen bij beschadigde/ontbrekende stukken PAR2 ophalen en herstellen
/// → uitpakken zonder uitvoerbare bestanden → grootste video afspelen. Per NZB een map onder <c>data/download/{id}</c>;
/// na een herstart blijft een klare download bruikbaar (bestand <c>video.txt</c>).
/// </summary>
/// <param name="werkte">Melding (download-id, wachtwoord) als een wachtwoord het archief opende (wachtwoordboek, 5.7).</param>
public sealed partial class DownloadBeheer(string map, Func<IArtikelBron> bron, Func<IUitpakker?> uitpakker, Func<IHersteller?> hersteller, int parallel = 8, Action<string, string>? werkte = null, string? downloadMap = null)
{
    private string? ingesteldeDownloadMap = string.IsNullOrWhiteSpace(downloadMap) ? null : Path.GetFullPath(downloadMap);
    private sealed class Taak
    {
        public volatile DownloadStatus Status = new("wachten", 0);
        public readonly CancellationTokenSource Stop = new();
        public readonly object VoortgangSlot = new();
        public long LaatsteBytes;
        public long LaatsteMeting;
        public double Snelheid;
        public string? Fase;
    }

    private readonly ConcurrentDictionary<string, Taak> taken = new();

    /// <summary>Vrije ruimte op de schijf waarop de downloadmap staat, ook als dat een Linux-mountpoint is.</summary>
    public long VrijeRuimte()
    {
        var pad = Path.GetFullPath(MapWortel);
        var vergelijking = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var schijf = DriveInfo.GetDrives()
            .Where(d => d.IsReady)
            .Where(d => pad.StartsWith(Path.GetFullPath(d.RootDirectory.FullName).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, vergelijking)
                || string.Equals(pad, Path.GetFullPath(d.RootDirectory.FullName), vergelijking))
            .OrderByDescending(d => d.RootDirectory.FullName.Length)
            .FirstOrDefault();
        return (schijf ?? new DriveInfo(Path.GetPathRoot(pad)!)).AvailableFreeSpace;
    }

    public string? DownloadMap => Volatile.Read(ref ingesteldeDownloadMap);

    /// <summary>De effectieve downloadmap, inclusief de standaardmap in de datamap.</summary>
    public string DownloadMapPad => Path.GetFullPath(MapWortel);

    public void ZetDownloadMap(string? pad)
    {
        var volledig = string.IsNullOrWhiteSpace(pad) ? null : Path.GetFullPath(pad);
        if (string.Equals(volledig, Volatile.Read(ref ingesteldeDownloadMap), OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) return;
        if (taken.Values.Any(t => t.Status.Fase is "wachten" or "downloaden" or "herstellen" or "uitpakken"))
            throw new InvalidOperationException("De downloadmap kan niet worden gewijzigd zolang er downloads lopen.");
        Volatile.Write(ref ingesteldeDownloadMap, volledig);
    }

    private string MapWortel => Volatile.Read(ref ingesteldeDownloadMap) ?? Path.Combine(map, "download");

    /// <summary>Wat een download ongeveer nodig heeft: archief + uitgepakt + marge (PAR2 telt niet mee).</summary>
    public static long Nodig(NzbDocument nzb) => (long)(Math.Max(1, nzb.Bestanden.Where(b => !IsPar2(b.Bestandsnaam)).Sum(b => b.TotaleGrootte)) * Factor);

    /// <summary>Ruimtefactor: archief (1) + uitgepakt (1) + marge.</summary>
    public const double Factor = 2.2;

    private string Map(string id) => Path.Combine(MapWortel, id);

    /// <summary>Start (of hergebruikt) de download. Een mislukte download start opnieuw.</summary>
    /// <param name="alles">Ook zonder video geslaagd (boeken, muziek, …); uitvoerbare bestanden blijven geweerd.</param>
    public DownloadStatus Start(string id, NzbDocument nzb, IReadOnlyList<string> wachtwoorden, bool alles = false)
    {
        if (Status(id) is { Fase: not "fout" } bestaand) return bestaand;
        var taak = new Taak();
        taken[id] = taak;
        _ = Task.Run(async () =>
        {
            try { taak.Status = await VoerUitAsync(id, nzb, wachtwoorden, taak, alles).ConfigureAwait(false); }
            catch (OperationCanceledException) { taak.Status = new("fout", 0, "Gestopt."); }
            catch (Exception e) when (e is IOException or NntpFout or InvalidDataException or UnauthorizedAccessException)
            // Geen paden van de server naar de gebruiker.
            { taak.Status = new("fout", 0, e.Message.Contains(Path.GetFullPath(MapWortel), StringComparison.OrdinalIgnoreCase) ? "Een bestand op de server kon niet worden geschreven of gelezen." : e.Message); }
        });
        return taak.Status;
    }

    public DownloadStatus? Status(string id)
    {
        if (taken.TryGetValue(id, out var t)) return t.Status;
        var vlag = Path.Combine(Map(id), "video.txt");
        if (!File.Exists(vlag))
        {
            var lijst = Bestanden(id);
            return lijst.Count == 0 ? null : new("klaar", 100, Grootte: lijst.Sum(b => b.Grootte));
        }
        var pad = Path.Combine(Map(id), File.ReadAllText(vlag).Trim());
        return File.Exists(pad) ? new("klaar", 100, null, false, Path.GetFileName(pad), new FileInfo(pad).Length) : null;
    }

    /// <summary>Pad van de afspeelbare video, of null als de download nog niet klaar is.</summary>
    public string? VideoPad(string id)
    {
        if (Status(id) is not { Fase: "klaar" }) return null;
        var vlag = Path.Combine(Map(id), "video.txt");
        if (!File.Exists(vlag)) return Paden(id).Where(p => NzbOpslag.IsVideo(Path.GetFileName(p))).MaxBy(p => new FileInfo(p).Length);
        var pad = Path.GetFullPath(Path.Combine(Map(id), File.ReadAllText(vlag).Trim()));
        return pad.StartsWith(Path.GetFullPath(Map(id)) + Path.DirectorySeparatorChar, StringComparison.Ordinal) && File.Exists(pad) ? pad : null;
    }

    /// <summary>De bestanden van een klare download die met <c>alles</c> is gestart.</summary>
    public List<DownloadBestand> Bestanden(string id)
        => Paden(id).Select((pad, nr) => new DownloadBestand(nr, Path.GetFileName(pad), new FileInfo(pad).Length)).ToList();

    /// <summary>Losse ondertitelbestanden die na het uitpakken bij een afgeronde download horen.</summary>
    public List<DownloadBestand> OndertitelBestanden(string id)
        => Paden(id).Select((pad, nr) => (pad, nr)).Where(x => Ondertitels.IsOndertitel(x.pad))
            .Select(x => new DownloadBestand(x.nr, Path.GetFileName(x.pad), new FileInfo(x.pad).Length)).ToList();

    /// <summary>Pad van bestand <paramref name="nr"/>, of null.</summary>
    public string? BestandPad(string id, int nr) => Paden(id) is var p && nr >= 0 && nr < p.Count ? p[nr] : null;

    private List<string> Paden(string id)
    {
        var lijst = Path.Combine(Map(id), "bestanden.txt");
        if (!File.Exists(lijst)) return [];
        var basis = Path.GetFullPath(Map(id)) + Path.DirectorySeparatorChar;
        return File.ReadAllLines(lijst)
            .Select(regel => Path.GetFullPath(Path.Combine(Map(id), regel)))
            .Where(p => p.StartsWith(basis, StringComparison.Ordinal) && File.Exists(p) && new FileInfo(p).LinkTarget is null)
            .ToList();
    }

    private static bool IsUitvoerbaar(string naam) => ZevenZip.Uitgesloten.Any(u => naam.EndsWith(u[1..], StringComparison.OrdinalIgnoreCase));

    /// <summary>Alle downloads: lopend en op schijf.</summary>
    public IEnumerable<string> Ids()
    {
        var wortel = MapWortel;
        var schijf = Directory.Exists(wortel) ? Directory.EnumerateDirectories(wortel).Select(d => Path.GetFileName(d)) : [];
        return schijf.Union(taken.Keys, StringComparer.Ordinal);
    }

    /// <summary>Schijfgebruik en laatste wijziging van een download.</summary>
    public (long Bytes, DateTimeOffset Datum) Omvang(string id)
    {
        var d = new DirectoryInfo(Map(id));
        if (!d.Exists) return (0, DateTimeOffset.UtcNow);
        try { return (d.EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true }).Sum(f => f.Length), d.LastWriteTimeUtc); }
        catch (IOException) { return (0, d.LastWriteTimeUtc); }        // de download is net bezig met opruimen
    }

    /// <summary>Wist één bestand van een klare download; was het het laatste, dan de hele download.</summary>
    /// <param name="naam">Moet bij het nummer passen: na een verwijdering schuiven de nummers op.</param>
    public bool VerwijderBestand(string id, int nr, string naam)
    {
        if (BestandPad(id, nr) is not { } pad || Path.GetFileName(pad) != naam) return false;
        File.Delete(pad);
        if (Paden(id).Count == 0) Verwijder(id);
        return true;
    }

    /// <summary>Stopt de download en wist alles (opruimen na kijken).</summary>
    public void Verwijder(string id)
    {
        if (taken.TryRemove(id, out var t)) t.Stop.Cancel();
        for (var i = 0; i < 5; i++)
        {
            try { if (Directory.Exists(Map(id))) Directory.Delete(Map(id), recursive: true); return; }
            catch (IOException) { Thread.Sleep(200); }        // proces laat bestand net los
        }
    }

    private async Task<DownloadStatus> VoerUitAsync(string id, NzbDocument nzb, IReadOnlyList<string> wachtwoorden, Taak taak, bool alles)
    {
        var ct = taak.Stop.Token;
        var basis = Map(id);
        var bestanden = Path.Combine(basis, "bestanden");
        var uitgepakt = Path.Combine(basis, "uitgepakt");
        if (Directory.Exists(basis)) Directory.Delete(basis, recursive: true);
        Directory.CreateDirectory(bestanden);

        var par2 = nzb.Bestanden.Where(b => IsPar2(b.Bestandsnaam)).ToList();
        var gewoon = nzb.Bestanden.Where(b => !IsPar2(b.Bestandsnaam)).ToList();

        var totaal = Math.Max(1, gewoon.Sum(b => b.TotaleGrootte));
        var nodig = Nodig(nzb);
        var vrij = VrijeRuimte();
        if (vrij < nodig) return new("fout", 0, $"Te weinig schijfruimte: {vrij >> 20} MB vrij, ongeveer {nodig >> 20} MB nodig.");

        var namen = UniekeNamen(nzb.Bestanden);
        var echteNamen = new ConcurrentDictionary<NzbBestand, string>(ReferenceEqualityComparer.Instance);
        long binnen = 0;
        var beschadigd = await HaalAsync(gewoon, bestanden, namen, echteNamen, (n, kapot) =>
        {
            var nu = Math.Min(Interlocked.Add(ref binnen, n), totaal);
            taak.Status = Voortgang(taak,"downloaden",nu,totaal,kapot);
        }, ct).ConfigureAwait(false);

        if (beschadigd > 0)
        {
            if (par2.Count == 0) return new("fout", 0, $"{beschadigd} stukken ontbreken en er is geen PAR2 om te herstellen.");
            if (hersteller() is not { } h) return new("fout", 0, $"{beschadigd} stukken ontbreken; installeer par2 om te herstellen.");
            taak.Status = new("herstellen", 0, Ontbrekend: beschadigd);
            await HaalAsync(par2, bestanden, namen, echteNamen, (_, _) => { }, ct).ConfigureAwait(false);
            var index = namen[par2.OrderBy(b => b.TotaleGrootte).First()];
            if (!await h.HerstelAsync(Path.Combine(bestanden, index), ct).ConfigureAwait(false))
                return new("fout", 0, "Herstellen met PAR2 is mislukt: te veel stukken ontbreken.");
        }

        string? video = null;
        var resultaat = bestanden;
        if (NzbOpslag.KiesVideo(nzb) is { } los)
            video = Path.Combine("bestanden", namen[los]);
        else if (EersteArchief(gewoon) is not null || !alles)
        {
            if (EersteArchief(gewoon) is not { } archief) return new("fout", 0, "Geen video of archief in deze NZB.");
            if (uitpakker() is not { } u) return new("fout", 0, "Installeer 7-Zip om deze release uit te pakken.");
            taak.Status = new("uitpakken", 0, Totaal: totaal, Ontbrekend: beschadigd);
            var uitslag = (UitpakUitslag.Mislukt, "");
            foreach (var ww in wachtwoorden.Count == 0 ? [null] : wachtwoorden.Cast<string?>())
            {
                if (Directory.Exists(uitgepakt)) Directory.Delete(uitgepakt, recursive: true);
                uitslag = await MetVoortgangAsync(u.PakUitAsync(Path.Combine(bestanden, namen[archief]), uitgepakt, ww, ct), uitgepakt, totaal, beschadigd, taak).ConfigureAwait(false);
                if (uitslag.Item1 == UitpakUitslag.WachtwoordFout) continue;
                if (uitslag.Item1 == UitpakUitslag.Ok && ww is not null && werkte is not null
                    && await u.VersleuteldAsync(Path.Combine(bestanden, namen[archief]), ct).ConfigureAwait(false) == true)
                    werkte(id, ww);         // alleen als het archief echt een wachtwoord had
                break;
            }
            if (uitslag.Item1 == UitpakUitslag.WachtwoordFout)
                return new("fout", 0, wachtwoorden.Count == 0 ? "Dit archief heeft een wachtwoord." : "Het wachtwoord voor dit archief klopt niet.", WachtwoordNodig: true);
            if (uitslag.Item1 == UitpakUitslag.Mislukt) return new("fout", 0, uitslag.Item2);
            var gevonden = Directory.Exists(uitgepakt)
                ? Directory.EnumerateFiles(uitgepakt, "*", SearchOption.AllDirectories).Where(NzbOpslag.IsVideo).MaxBy(f => new FileInfo(f).Length)
                : null;
            if (gevonden is null && !alles) return new("fout", 0, "Geen videobestand in het archief.");
            Directory.Delete(bestanden, recursive: true);              // archief niet meer nodig
            video = gevonden is null ? null : Path.GetRelativePath(basis, gevonden);
            resultaat = uitgepakt;
        }

        // Zonder aanhalingstekens in het onderwerp is de naam uit de NZB vaak maar het laatste woord; de yEnc-kop heeft de hele.
        if (resultaat == bestanden)
            foreach (var b in gewoon)
            {
                if (b.Onderwerp.Contains('"') || !echteNamen.TryGetValue(b, out var echt) || echt.Length == 0) continue;
                var van = Path.Combine(bestanden, namen[b]);
                var naar = Path.Combine(bestanden, Veilig(echt));
                if (!File.Exists(van) || File.Exists(naar)) continue;
                File.Move(van, naar);
                if (video == Path.Combine("bestanden", namen[b])) video = Path.Combine("bestanden", Veilig(echt));
            }

        string? melding = null;
        if (alles)
        {
            // Koppelingen nooit volgen: een archief mag niet naar bestanden buiten de downloadmap wijzen.
            var gevonden = Directory.Exists(resultaat)
                ? Directory.EnumerateFiles(resultaat, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint }).Order(StringComparer.OrdinalIgnoreCase).ToList()
                : [];
            var geweerd = gevonden.Where(f => IsUitvoerbaar(f) || IsPar2(f)).ToList();
            var overgeslagen = geweerd.Count(IsUitvoerbaar);
            foreach (var f in geweerd) File.Delete(f);
            var over = gevonden.Except(geweerd).Select(f => Path.GetRelativePath(basis, f)).ToList();
            if (overgeslagen > 0) melding = $"{overgeslagen} uitvoerbare bestanden overgeslagen.";
            if (over.Count == 0) return new("fout", 0, melding ?? "Er zijn geen bestanden om op te slaan.");
            await File.WriteAllLinesAsync(Path.Combine(basis, "bestanden.txt"), over, ct).ConfigureAwait(false);
        }

        if (video is null) return new("klaar", 100, melding, Grootte: Bestanden(id).Sum(b => b.Grootte));
        await File.WriteAllTextAsync(Path.Combine(basis, "video.txt"), video, ct).ConfigureAwait(false);
        var pad = Path.Combine(basis, video);
        return new("klaar", 100, melding, false, Path.GetFileName(pad), new FileInfo(pad).Length);
    }

    /// <summary>Meet tijdens het uitpakken elke halve seconde hoeveel er al in de doelmap staat.</summary>
    private static async Task<T> MetVoortgangAsync<T>(Task<T> uitpakken, string doel, long totaal, int ontbrekend, Taak taak)
    {
        while (await Task.WhenAny(uitpakken, Task.Delay(500)).ConfigureAwait(false) != uitpakken)
        {
            long nu;
            try { nu = Directory.Exists(doel) ? new DirectoryInfo(doel).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) : 0; }
            catch (IOException) { continue; }                 // uitpakker is net met het bestand bezig
            nu = Math.Min(nu, totaal);
            taak.Status = Voortgang(taak,"uitpakken",nu,totaal,ontbrekend);
        }
        return await uitpakken.ConfigureAwait(false);
    }

    private static DownloadStatus Voortgang(Taak taak,string fase,long gedaan,long totaal,int ontbrekend)
    {
        lock(taak.VoortgangSlot)
        {
            var nu=Environment.TickCount64;
            if(taak.Fase!=fase){taak.Fase=fase;taak.LaatsteBytes=gedaan;taak.LaatsteMeting=nu;taak.Snelheid=0;}
            else if(nu-taak.LaatsteMeting>=500)
            {
                var gemeten=Math.Max(0,gedaan-taak.LaatsteBytes)*1000d/(nu-taak.LaatsteMeting);
                taak.Snelheid=taak.Snelheid==0?gemeten:taak.Snelheid*.65+gemeten*.35;
                taak.LaatsteBytes=gedaan;taak.LaatsteMeting=nu;
            }
            var rest=taak.Snelheid>0&&totaal>gedaan?(long)Math.Ceiling((totaal-gedaan)/taak.Snelheid):(long?)null;
            return new(fase,(int)(gedaan*100/Math.Max(1,totaal)),Gedaan:gedaan,Totaal:totaal,Ontbrekend:ontbrekend,Snelheid:taak.Snelheid,RestSeconden:rest);
        }
    }

    /// <summary>Haalt alle segmenten parallel op en schrijft ze op hun plek. Geeft het aantal ontbrekende/kapotte segmenten.</summary>
    private async Task<int> HaalAsync(IReadOnlyList<NzbBestand> lijst, string doel, IReadOnlyDictionary<NzbBestand, string> namen,
        ConcurrentDictionary<NzbBestand, string> echteNamen, Action<long, int> voortgang, CancellationToken ct)
    {
        var beschadigd = lijst.Sum(b => b.OntbrekendeSegmenten.Count);
        var handles = lijst.ToDictionary(b => b, b => File.OpenHandle(Path.Combine(doel, namen[b]), FileMode.Create, FileAccess.Write, FileShare.Read, FileOptions.Asynchronous));
        try
        {
            var werk = lijst.SelectMany(b => b.Segmenten.Select(s => (b, s)));
            var b0 = bron();
            await Parallel.ForEachAsync(werk, new ParallelOptions { MaxDegreeOfParallelism = parallel, CancellationToken = ct }, async (w, c) =>
            {
                try
                {
                    var artikel = await b0.HaalBodyAsync(w.s.MessageId, c).ConfigureAwait(false);
                    var buf = new byte[artikel.Length];
                    var info = YencDecoder.Decodeer(artikel, buf, out var n);
                    echteNamen.TryAdd(w.b, info.Naam);
                    await RandomAccess.WriteAsync(handles[w.b], buf.AsMemory(0, n), info.Begin - 1, c).ConfigureAwait(false);
                    voortgang(n, Volatile.Read(ref beschadigd));
                }
                catch (Exception e) when (e is ArtikelNietGevonden or YencFout)
                {
                    voortgang(w.s.Bytes, Interlocked.Increment(ref beschadigd));
                }
            }).ConfigureAwait(false);
        }
        finally { foreach (var h in handles.Values) h.Dispose(); }
        return beschadigd;
    }

    /// <summary>Per bestand een eigen veilige naam: dubbele namen in een NZB krijgen een volgnummer.</summary>
    private static Dictionary<NzbBestand, string> UniekeNamen(IReadOnlyList<NzbBestand> lijst)
    {
        var namen = new Dictionary<NzbBestand, string>(ReferenceEqualityComparer.Instance);
        var bezet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var b in lijst)
        {
            var naam = Veilig(b.Bestandsnaam);
            for (var nr = 2; !bezet.Add(naam); nr++)
                naam = $"{Path.GetFileNameWithoutExtension(Veilig(b.Bestandsnaam))} ({nr}){Path.GetExtension(Veilig(b.Bestandsnaam))}";
            namen[b] = naam;
        }
        return namen;
    }

    /// <summary>Het archief waar 7-Zip mee moet beginnen: .part1.rar, .rar, .7z(.001) of .zip.</summary>
    public static NzbBestand? EersteArchief(IEnumerable<NzbBestand> lijst)
    {
        var l = lijst.ToList();
        return l.FirstOrDefault(b => DeelEen().IsMatch(b.Bestandsnaam))
            ?? l.FirstOrDefault(b => b.Bestandsnaam.EndsWith(".rar", StringComparison.OrdinalIgnoreCase) && !DeelN().IsMatch(b.Bestandsnaam))
            ?? l.FirstOrDefault(b => b.Bestandsnaam.EndsWith(".7z", StringComparison.OrdinalIgnoreCase) || b.Bestandsnaam.EndsWith(".7z.001", StringComparison.OrdinalIgnoreCase))
            ?? l.FirstOrDefault(b => b.Bestandsnaam.EndsWith(".zip", StringComparison.OrdinalIgnoreCase));
    }

    public static bool IsPar2(string naam) => naam.EndsWith(".par2", StringComparison.OrdinalIgnoreCase);

    /// <summary>Alleen de bestandsnaam, zonder mappen of ongeldige tekens (NZB-namen zijn niet te vertrouwen).</summary>
    internal static string Veilig(string naam)
    {
        var n = Path.GetFileName(naam.Replace('\\', '/'));
        foreach (var c in Path.GetInvalidFileNameChars()) n = n.Replace(c, '_');
        return n is "" or "." or ".." ? "_" : n;
    }

    [GeneratedRegex(@"\.part0*1\.rar$", RegexOptions.IgnoreCase)] private static partial Regex DeelEen();
    [GeneratedRegex(@"\.part\d+\.rar$", RegexOptions.IgnoreCase)] private static partial Regex DeelN();
}
