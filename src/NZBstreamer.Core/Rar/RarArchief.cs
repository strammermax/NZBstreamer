namespace NZBstreamer.Core.Rar;

public sealed record RarInhoud(IReadOnlyList<RarItem> Items);
public sealed record RarItem(string Naam, long Grootte, bool Opgeslagen, bool Versleuteld, IReadOnlyList<RarStuk> Stukken);
public readonly record struct RarStuk(int Volume, long Positie, long Lengte);

public static class RarArchief
{
    /// <summary>Leest de headers. De aanroeper blijft eigenaar van de volumes.</summary>
    public static async Task<RarInhoud> LeesAsync(IReadOnlyList<Stream> volumes, CancellationToken ct = default)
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
                while (true)
                {
                    var blok = await RarHeaders.LeesBlokAsync(volume, versie, ct).ConfigureAwait(false);
                    var positie = volume.Position;
                    if (blok.DataLengte > volume.Length - positie)
                        throw new InvalidDataException("Een RAR-datablok is afgekapt.");

                    if (!hoofdGelezen)
                    {
                        if (blok.Soort != RarBlokSoort.Hoofd)
                            throw new InvalidDataException("De hoofdheader van het RAR-volume ontbreekt.");

                        hoofdGelezen = true;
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

            return new RarItem(eerste.Naam!, lengte, eerste.Opgeslagen, versleuteld, stukken.AsReadOnly());
        }
    }
}
