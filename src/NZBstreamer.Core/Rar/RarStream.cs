using System.Runtime.CompilerServices;

namespace NZBstreamer.Core.Rar;

public static class RarStream
{
    private static readonly ConditionalWeakTable<Stream, SemaphoreSlim> Volumesloten = new();

    /// <summary>Opent een leesvenster over de opgegeven volumes. De aanroeper blijft eigenaar van de volumes.</summary>
    public static Stream Open(RarItem item, IReadOnlyList<Stream> volumes) => Open(item, volumes, null);

    /// <summary>Als <see cref="Open(RarItem, IReadOnlyList{Stream})"/>; ontsleutelt RAR5-data (AES-256-CBC) en RAR4-data (AES-128-CBC) met <paramref name="wachtwoord"/>.</summary>
    public static Stream Open(RarItem item, IReadOnlyList<Stream> volumes, string? wachtwoord)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(volumes);
        byte[]? sleutel = null, iv = null;
        if (item.Versleuteld)
        {
            if (item.Versleuteling is not { } crypto || (!crypto.Rar4 && crypto.Iv is null))
                throw new NotSupportedException("Deze oude RAR-versleuteling kan niet gestreamd worden. Download het eerst.");
            if (string.IsNullOrEmpty(wachtwoord))
                throw new RarWachtwoordNodig("Dit RAR-bestand is versleuteld en vereist een wachtwoord.");
            if (crypto.Rar4) (sleutel, iv) = RarSleutel.Rar4(wachtwoord, crypto.Zout);
            else (sleutel, iv) = (RarSleutel.Afleiden(wachtwoord, crypto), crypto.Iv);
        }
        if (!item.Opgeslagen)
            throw new NotSupportedException("Dit RAR-bestand is gecomprimeerd. Download het eerst.");

        var delen = new List<Deel>(item.Stukken.Count);
        long einde = 0;
        foreach (var stuk in item.Stukken)
        {
            if ((uint)stuk.Volume >= (uint)volumes.Count)
                throw new InvalidDataException("Een volume van het RAR-bestand ontbreekt.");

            var bron = volumes[stuk.Volume];
            ControleerVolume(bron);
            if (stuk.Positie < 0 || stuk.Lengte < 0 || stuk.Positie > bron.Length ||
                stuk.Lengte > bron.Length - stuk.Positie || stuk.Lengte > long.MaxValue - einde)
                throw new InvalidDataException("Een RAR-bestandsdeel valt buiten het volume of is te groot.");

            if (stuk.Lengte == 0) continue;
            einde += stuk.Lengte;
            delen.Add(new Deel(bron, SlotVoor(bron), stuk.Positie, stuk.Lengte, einde));
        }

        if (sleutel is not null)
            return new AesLeesStream(new BestandStream(delen.ToArray(), einde), sleutel, iv!, item.Grootte);
        if (einde != item.Grootte)
            throw new InvalidDataException("De grootte van het RAR-bestand komt niet overeen met de delen.");

        return new BestandStream(delen.ToArray(), einde);
    }

    /// <summary>
    /// Opent en controleert het wachtwoord. RAR5 heeft een controlewaarde; RAR4 niet, daar kijken we of het begin van
    /// het bestand past bij de extensie. Bij een onbekende extensie kan dat niet en geloven we het wachtwoord.
    /// </summary>
    public static async Task ControleerWachtwoordAsync(RarItem item, IReadOnlyList<Stream> volumes, string? wachtwoord, CancellationToken ct = default)
    {
        await using var stream = Open(item, volumes, wachtwoord);
        if (item.Versleuteling is not { Rar4: true }) return;
        var begin = new byte[(int)Math.Min(item.Grootte, 200)];
        await stream.ReadExactlyAsync(begin, ct).ConfigureAwait(false);
        if (!PastBijExtensie(Path.GetExtension(item.Naam).ToLowerInvariant(), begin)) throw new RarWachtwoordFout();
    }

    private static bool PastBijExtensie(string extensie, ReadOnlySpan<byte> b)
    {
        bool Op(int waar, ReadOnlySpan<byte> teken, ReadOnlySpan<byte> data) => data.Length >= waar + teken.Length && data.Slice(waar, teken.Length).SequenceEqual(teken);
        return extensie switch
        {
            ".mkv" or ".webm" => Op(0, [0x1A, 0x45, 0xDF, 0xA3], b),
            ".mp4" or ".m4v" or ".mov" => Op(4, "ftyp"u8, b) || Op(4, "moov"u8, b) || Op(4, "mdat"u8, b) || Op(4, "wide"u8, b),
            ".avi" or ".wav" => Op(0, "RIFF"u8, b),
            ".ts" => Op(0, [0x47], b) && (b.Length <= 188 || b[188] == 0x47),
            ".m2ts" => Op(4, [0x47], b),
            ".mpg" or ".mpeg" or ".vob" => Op(0, [0, 0, 1], b),
            ".wmv" => Op(0, [0x30, 0x26, 0xB2, 0x75], b),
            ".flac" => Op(0, "fLaC"u8, b),
            _ => true,
        };
    }

    internal static void ControleerVolume(Stream bron)
    {
        if (bron is null || !bron.CanRead || !bron.CanSeek)
            throw new ArgumentException("Elk RAR-volume moet een leesbare en zoekbare stream zijn.");
    }

    // Meerdere leesvensters kunnen dezelfde volumes delen. Houd seek en read bij elkaar.
    internal static SemaphoreSlim SlotVoor(Stream bron) => Volumesloten.GetValue(bron, static _ => new(1, 1));

    private readonly record struct Deel(Stream Bron, SemaphoreSlim Slot, long Positie, long Lengte, long Einde);

    private sealed class BestandStream(Deel[] delen, long lengte) : Stream
    {
        private long positie;
        private bool gesloten;

        public override bool CanRead => !gesloten;
        public override bool CanSeek => !gesloten;
        public override bool CanWrite => false;

        public override long Length
        {
            get { ControleerOpen(); return lengte; }
        }

        public override long Position
        {
            get { ControleerOpen(); return positie; }
            set { Seek(value, SeekOrigin.Begin); }
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            ControleerOpen();
            var basis = origin switch
            {
                SeekOrigin.Begin => 0,
                SeekOrigin.Current => positie,
                SeekOrigin.End => lengte,
                _ => throw new ArgumentOutOfRangeException(nameof(origin))
            };

            if (offset < -basis || offset > long.MaxValue - basis)
                throw new IOException("De zoekpositie ligt buiten het bereik van de RAR-stream.");

            positie = basis + offset;
            return positie;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            ValidateBufferArguments(buffer, offset, count);
            return Read(buffer.AsSpan(offset, count));
        }

        public override int Read(Span<byte> buffer)
        {
            ControleerOpen();
            var totaal = 0;
            while (!buffer.IsEmpty && positie < lengte)
            {
                var deel = ZoekDeel();
                var aantal = (int)Math.Min(buffer.Length, deel.Einde - positie);
                int gelezen;
                deel.Slot.Wait();
                try
                {
                    ZetBronpositie(deel);
                    gelezen = deel.Bron.Read(buffer[..aantal]);
                }
                finally
                {
                    deel.Slot.Release();
                }

                VerwerkGelezen(gelezen);
                totaal += gelezen;
                buffer = buffer[gelezen..];
            }
            return totaal;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            ValidateBufferArguments(buffer, offset, count);
            return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            ControleerOpen();
            cancellationToken.ThrowIfCancellationRequested();
            var totaal = 0;
            while (!buffer.IsEmpty && positie < lengte)
            {
                var deel = ZoekDeel();
                var aantal = (int)Math.Min(buffer.Length, deel.Einde - positie);
                int gelezen;
                await deel.Slot.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    ZetBronpositie(deel);
                    gelezen = await deel.Bron.ReadAsync(buffer[..aantal], cancellationToken).ConfigureAwait(false);
                }
                finally
                {
                    deel.Slot.Release();
                }

                VerwerkGelezen(gelezen);
                totaal += gelezen;
                buffer = buffer[gelezen..];
            }
            return totaal;
        }

        private Deel ZoekDeel()
        {
            var links = 0;
            var rechts = delen.Length - 1;
            while (links < rechts)
            {
                var midden = links + (rechts - links) / 2;
                if (positie < delen[midden].Einde)
                    rechts = midden;
                else
                    links = midden + 1;
            }
            return delen[links];
        }

        private void ZetBronpositie(Deel deel)
        {
            var doel = deel.Positie + (positie - (deel.Einde - deel.Lengte));
            if (deel.Bron.Position != doel)
                deel.Bron.Seek(doel, SeekOrigin.Begin);
        }

        private void VerwerkGelezen(int aantal)
        {
            if (aantal == 0)
                throw new InvalidDataException("De data van een RAR-bestandsdeel is afgekapt.");
            positie += aantal;
        }

        public override void Flush() => ControleerOpen();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        private void ControleerOpen() => ObjectDisposedException.ThrowIf(gesloten, this);

        protected override void Dispose(bool disposing)
        {
            gesloten = true;
            base.Dispose(disposing);
        }
    }
}
