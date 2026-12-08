namespace NZBstreamer.Core.Rar;

public sealed record RarInhoud(IReadOnlyList<RarItem> Items);
/// <summary>Naam en grootte van een bestand in een archief, zoals het eerste volume ze noemt.</summary>
public sealed record RarNaam(string Naam, long? Grootte, bool Versleuteld);
public sealed record RarItem(string Naam, long Grootte, bool Opgeslagen, bool Versleuteld, IReadOnlyList<RarStuk> Stukken)
{
    /// <summary>Versleuteling van de bestandsdata; null als onversleuteld (of bij de oude RAR 2-versleuteling).</summary>
    public RarVersleuteling? Versleuteling { get; init; }
}
public readonly record struct RarStuk(int Volume, long Positie, long Lengte);

public static class RarArchief
{
    private const string HeadersMelding = "Dit RAR-archief heeft versleutelde headers en vereist een wachtwoord.";

    /// <summary>Leest de headers. De aanroeper blijft eigenaar van de volumes.</summary>
    public static Task<RarInhoud> LeesAsync(IReadOnlyList<Stream> volumes, CancellationToken ct = default)
        => LeesAsync(volumes, null, ct);

    /// <summary>Leest de headers; <paramref name="wachtwoord"/> is nodig als de headers versleuteld zijn (-hp).</summary>
    public static async Task<RarInhoud> LeesAsync(IReadOnlyList<Stream> volumes, string? wachtwoord, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(volumes);
        if (volumes.Count == 0)
            throw new InvalidDataException("Er zijn geen RAR-volumes opgegeven.");

        var items = new List<RarItem>();
        BestandInOpbouw? bestand = null;
        int? eersteVersie = null;
        for (var nummer = 0; nummer < volumes.Count; nummer++)
        {
            ct.ThrowIfCancellationRequested();
            var volume = volumes[nummer];
            RarStream.ControleerVolume(volume);
            var slot = RarStream.SlotVoor(volume);
            await slot.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                volume.Seek(0, SeekOrigin.Begin);
                var versie = await RarHeaders.LeesVersieAsync(volume, ct).ConfigureAwait(false);
                eersteVersie ??= versie;
                if (versie != eersteVersie)
                    throw new InvalidDataException("De RAR-volumes hebben verschillende formaatversies.");

                var hoofdGelezen = false;
                var meerdelig = false;
                var vervolgVerwacht = bestand is not null;
                byte[]? headerSleutel = null;                    // per volume: elk volume heeft een eigen versleutelingsheader
                var rar4Versleuteld = false;
                while (true)
                {
                    var blok = rar4Versleuteld
                        ? await RarHeaders.LeesVersleuteldRar4Async(volume, wachtwoord!, ct).ConfigureAwait(false)
                        : await RarHeaders.LeesBlokAsync(volume, versie, headerSleutel, ct).ConfigureAwait(false);
                    var positie = volume.Position;
                    if (blok.DataLengte > volume.Length - positie)
                        throw new InvalidDataException("Een RAR-datablok is afgekapt.");

                    if (blok.Soort == RarBlokSoort.Versleuteling)
                    {
                        if (hoofdGelezen || headerSleutel is not null)
                            throw new InvalidDataException("Onverwachte versleutelingsheader in het RAR-volume.");
                        if (string.IsNullOrEmpty(wachtwoord))
                            throw new RarWachtwoordNodig("Dit RAR-archief heeft versleutelde headers en vereist een wachtwoord.");
                        headerSleutel = RarSleutel.Afleiden(wachtwoord, blok.Crypto!);
                        continue;
                    }

                    if (!hoofdGelezen)
                    {
                        if (blok.Soort != RarBlokSoort.Hoofd)
                            throw new InvalidDataException("De hoofdheader van het RAR-volume ontbreekt.");

                        hoofdGelezen = true;
                        if (blok.HeadersVersleuteld)
                        {
                            if (string.IsNullOrEmpty(wachtwoord)) throw new RarWachtwoordNodig(HeadersMelding);
                            rar4Versleuteld = true;
                        }
                        meerdelig = blok.Meerdelig;
                        if ((!meerdelig && volumes.Count > 1) ||
                            (blok.VolumeNummer is long index && index != nummer))
                            throw new InvalidDataException("De RAR-volumes zijn onvolledig of staan in de verkeerde volgorde.");
                    }
                    else if (blok.Soort == RarBlokSoort.Einde)
                    {
                        var volgend = nummer < volumes.Count - 1;
                        if (blok.VolgendVolume != volgend || (volgend && !meerdelig) || vervolgVerwacht ||
                            (blok.VolumeNummer is long index && index != nummer))
                            throw new InvalidDataException("De RAR-volumes zijn onvolledig of staan in de verkeerde volgorde.");

                        break;
                    }
                    else if (blok.Soort == RarBlokSoort.Bestand)
                    {
                        if (blok.SplitVoor != vervolgVerwacht || (blok.SplitNa && !meerdelig) || (bestand is not null && !vervolgVerwacht))
                            throw new InvalidDataException("Een verwacht deel van een RAR-bestand ontbreekt.");

                        bestand ??= new BestandInOpbouw(blok);
                        bestand.VoegToe(blok, new RarStuk(nummer, positie, blok.DataLengte));
                        vervolgVerwacht = false;
                        if (!blok.SplitNa)
                        {
                            items.Add(bestand.MaakItem());
                            bestand = null;
                        }
                    }
                    else if (blok.Soort == RarBlokSoort.Hoofd)
                    {
                        throw new InvalidDataException("Een RAR-volume bevat meer dan één hoofdheader.");
                    }

                    if (blok.DataLengte > 0)
                        volume.Seek(blok.DataLengte, SeekOrigin.Current);
                }
            }
            catch (EndOfStreamException fout)
            {
                throw new InvalidDataException($"RAR-volume {nummer + 1} is afgekapt.", fout);
            }
            finally
            {
                slot.Release();
            }
        }

        if (bestand is not null)
            throw new InvalidDataException("Het laatste deel van een RAR-bestand ontbreekt.");
        return new RarInhoud(items.AsReadOnly());
    }

    /// <summary>
    /// Alleen de bestandsnamen uit het eerste volume: leest niet door in de volgende delen, dus er hoeven maar een paar
    /// artikelen opgehaald te worden. Stopt bij het eerste bestand dat in een volgend volume doorloopt.
    /// </summary>
    public static async Task<IReadOnlyList<RarNaam>> NamenAsync(Stream volume, string? wachtwoord, CancellationToken ct = default)
    {
        const int maximum = 500;
        var namen = new List<RarNaam>();
        var slot = RarStream.SlotVoor(volume);
        await slot.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            volume.Seek(0, SeekOrigin.Begin);
            var versie = await RarHeaders.LeesVersieAsync(volume, ct).ConfigureAwait(false);
            byte[]? headerSleutel = null;
            var rar4Versleuteld = false;
            while (namen.Count < maximum && volume.Position < volume.Length)
            {
                var blok = rar4Versleuteld
                    ? await RarHeaders.LeesVersleuteldRar4Async(volume, wachtwoord!, ct).ConfigureAwait(false)
                    : await RarHeaders.LeesBlokAsync(volume, versie, headerSleutel, ct).ConfigureAwait(false);
                if (blok.Soort == RarBlokSoort.Einde) break;
                if (blok.HeadersVersleuteld)
                {
                    if (string.IsNullOrEmpty(wachtwoord)) throw new RarWachtwoordNodig(HeadersMelding);
                    rar4Versleuteld = true;
                }
                if (blok.Soort == RarBlokSoort.Versleuteling)
                {
                    if (headerSleutel is not null) throw new InvalidDataException("Onverwachte versleutelingsheader in het RAR-volume.");
                    if (string.IsNullOrEmpty(wachtwoord))
                        throw new RarWachtwoordNodig("Dit RAR-archief heeft versleutelde headers en vereist een wachtwoord.");
                    headerSleutel = RarSleutel.Afleiden(wachtwoord, blok.Crypto!);
                    continue;
                }
                if (blok.Soort == RarBlokSoort.Bestand && !blok.SplitVoor && blok.Naam is { Length: > 0 } naam)
                    namen.Add(new RarNaam(naam, blok.Grootte, blok.Versleuteld));
                if (blok.Soort == RarBlokSoort.Bestand && blok.SplitNa) break;
                if (blok.DataLengte > 0)
                {
                    if (blok.DataLengte > volume.Length - volume.Position) break;
                    volume.Seek(blok.DataLengte, SeekOrigin.Current);
                }
            }
        }
        catch (EndOfStreamException fout) when (namen.Count == 0)
        {
            throw new InvalidDataException("Het eerste RAR-volume is afgekapt.", fout);
        }
        catch (EndOfStreamException) { }
        finally { slot.Release(); }
        return namen;
    }

    private sealed class BestandInOpbouw(RarBlok eerste)
    {
        private readonly List<RarStuk> stukken = [];
        private long? grootte = eerste.Grootte;
        private long dataLengte;
        private bool versleuteld = eerste.Versleuteld;

        public void VoegToe(RarBlok blok, RarStuk stuk)
        {
            if (blok.Naam != eerste.Naam || blok.Opgeslagen != eerste.Opgeslagen)
                throw new InvalidDataException("Aansluitende RAR-bestandsdelen horen niet bij hetzelfde bestand.");

            grootte ??= blok.Grootte;
            versleuteld |= blok.Versleuteld;
            if (stuk.Lengte > long.MaxValue - dataLengte)
                throw new InvalidDataException("Het RAR-bestand is te groot.");

            dataLengte += stuk.Lengte;
            stukken.Add(stuk);
        }

        public RarItem MaakItem()
        {
            var lengte = grootte ?? dataLengte;
            if (eerste.Opgeslagen && !versleuteld && lengte != dataLengte)
                throw new InvalidDataException("De bestandsgrootte in de RAR-header wijkt af van de beschikbare data.");

            return new RarItem(eerste.Naam!, lengte, eerste.Opgeslagen, versleuteld, stukken.AsReadOnly()) { Versleuteling = eerste.Crypto };
        }
    }
}
