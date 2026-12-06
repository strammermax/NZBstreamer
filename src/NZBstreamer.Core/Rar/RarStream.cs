using System.Runtime.CompilerServices;

namespace NZBstreamer.Core.Rar;

public static class RarStream
{
    private static readonly ConditionalWeakTable<Stream, SemaphoreSlim> Volumesloten = new();

    /// <summary>Opent een leesvenster over de opgegeven volumes. De aanroeper blijft eigenaar van de volumes.</summary>
    public static Stream Open(RarItem item, IReadOnlyList<Stream> volumes) => Open(item, volumes, null);

    /// <summary>Als <see cref="Open(RarItem, IReadOnlyList{Stream})"/>; ontsleutelt RAR5-data (AES-256-CBC) met <paramref name="wachtwoord"/>.</summary>
    public static Stream Open(RarItem item, IReadOnlyList<Stream> volumes, string? wachtwoord)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(volumes);
        byte[]? sleutel = null;
        if (item.Versleuteld)
        {
            if (item.Versleuteling is not { Iv: { } } crypto)
                throw new NotSupportedException("Dit RAR-bestand is versleuteld met RAR4; dat kan nog niet gestreamd worden. Download het eerst.");
            if (string.IsNullOrEmpty(wachtwoord))
                throw new RarWachtwoordNodig("Dit RAR-bestand is versleuteld en vereist een wachtwoord.");
            sleutel = RarSleutel.Afleiden(wachtwoord, crypto);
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
            return new AesLeesStream(new BestandStream(delen.ToArray(), einde), sleutel, item.Versleuteling!.Iv!, item.Grootte);
        if (einde != item.Grootte)
            throw new InvalidDataException("De grootte van het RAR-bestand komt niet overeen met de delen.");

        return new BestandStream(delen.ToArray(), einde);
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
