using System.Net.Security;
using System.Net.Sockets;
using System.Text;

namespace NZBstreamer.Core.Nntp;

/// <summary>Eén NNTP-verbinding (RFC 3977/4643): welkom, AUTHINFO, BODY met dot-unstuffing. Niet thread-safe.</summary>
public sealed class NntpVerbinding : IAsyncDisposable
{
    private readonly TcpClient tcp;
    private readonly Stream stroom;
    private readonly TimeSpan timeout;
    private readonly byte[] buffer = new byte[64 * 1024];
    private int begin, einde;

    private NntpVerbinding(TcpClient tcp, Stream stroom, TimeSpan timeout)
    {
        this.tcp = tcp;
        this.stroom = stroom;
        this.timeout = timeout;
    }

    public bool Kapot { get; private set; }

    public static async Task<NntpVerbinding> VerbindAsync(NntpInstellingen inst, CancellationToken ct)
    {
        var tcp = new TcpClient { NoDelay = true };
        try
        {
            using var limiet = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limiet.CancelAfter(inst.Timeout);
            await tcp.ConnectAsync(inst.Host, inst.Poort, limiet.Token).ConfigureAwait(false);
            Stream stroom = tcp.GetStream();
            if (inst.Ssl)
            {
                var ssl = new SslStream(stroom, leaveInnerStreamOpen: false);
                await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = inst.Host }, limiet.Token).ConfigureAwait(false);
                stroom = ssl;
            }
            if (inst.BytesOntvangen is { } tel) stroom = new TelStream(stroom, tel);
            var v = new NntpVerbinding(tcp, stroom, inst.Timeout);
            var (code, tekst) = await v.LeesStatusAsync(ct).ConfigureAwait(false);
            if (code is not (200 or 201)) throw new NntpFout(code, $"Server weigert: {tekst}");
            if (inst.Gebruiker is not null)
            {
                (code, tekst) = await v.OpdrachtAsync($"AUTHINFO USER {inst.Gebruiker}", ct).ConfigureAwait(false);
                if (code == 381) (code, tekst) = await v.OpdrachtAsync($"AUTHINFO PASS {inst.Wachtwoord}", ct).ConfigureAwait(false);
                if (code != 281) throw new NntpFout(code, $"Inloggen mislukt: {tekst}");
            }
            return v;
        }
        catch
        {
            tcp.Dispose();
            throw;
        }
    }

    public Task<byte[]> BodyAsync(string messageId, CancellationToken ct) => BodyAsync(messageId, int.MaxValue, ct);

    public async Task<byte[]> BodyAsync(string messageId, int maxBytes, CancellationToken ct)
    {
        if (maxBytes < 1) throw new ArgumentOutOfRangeException(nameof(maxBytes));
        var id = messageId.Trim().Trim('<', '>');
        if (id.Length == 0 || id.AsSpan().IndexOfAny("\r\n <>") >= 0) throw new ArgumentException("Ongeldige Message-ID", nameof(messageId));
        var (code, tekst) = await OpdrachtAsync($"BODY <{id}>", ct).ConfigureAwait(false);
        if (code == 430) throw new ArtikelNietGevonden(id);
        if (code != 222) throw new NntpFout(code, $"BODY mislukt: {tekst}");

        using var uit = new MemoryStream(Math.Min(maxBytes, 800 * 1024));
        long totaal = 0;
        var teGroot = false;
        while (true)
        {
            var (start, lengte) = await LeesRegelAsync(ct).ConfigureAwait(false);
            var regel = buffer.AsSpan(start, lengte);
            if (regel.Length == 1 && regel[0] == '.') break;
            if (regel.Length > 0 && regel[0] == '.') regel = regel[1..];      // dot-unstuffing
            totaal += regel.Length + 2L;
            if (totaal > maxBytes) { teGroot = true; continue; }
            uit.Write(regel);
            uit.Write("\r\n"u8);
        }
        if (teGroot) throw new ArtikelTeGrootException(maxBytes);
        return uit.ToArray();
    }

    /// <summary>STAT: bestaat het artikel nog (223) of niet (430)? Haalt niets op (5.8).</summary>
    public async Task<bool> StatAsync(string messageId, CancellationToken ct)
    {
        var id = messageId.Trim().Trim('<', '>');
        if (id.Length == 0 || id.AsSpan().IndexOfAny("\r\n <>") >= 0) throw new ArgumentException("Ongeldige Message-ID", nameof(messageId));
        var (code, tekst) = await OpdrachtAsync($"STAT <{id}>", ct).ConfigureAwait(false);
        return code switch { 223 => true, 430 => false, _ => throw new NntpFout(code, $"STAT mislukt: {tekst}") };
    }

    /// <summary>HEAD: headerregels (Latin-1); vervolgregels (beginnend met spatie/tab) aan de vorige geplakt.</summary>
    public async Task<List<string>> KopAsync(string messageId, CancellationToken ct)
    {
        var id = messageId.Trim().Trim('<', '>');
        if (id.Length == 0 || id.AsSpan().IndexOfAny("\r\n <>") >= 0) throw new ArgumentException("Ongeldige Message-ID", nameof(messageId));
        var (code, tekst) = await OpdrachtAsync($"HEAD <{id}>", ct).ConfigureAwait(false);
        if (code == 430) throw new ArtikelNietGevonden(id);
        if (code != 221) throw new NntpFout(code, $"HEAD mislukt: {tekst}");
        var uit = new List<string>();
        while (true)
        {
            var (start, lengte) = await LeesRegelAsync(ct).ConfigureAwait(false);
            var regel = buffer.AsSpan(start, lengte);
            if (regel.Length == 1 && regel[0] == '.') break;
            if (regel.Length > 0 && regel[0] == '.') regel = regel[1..];
            var s = Encoding.Latin1.GetString(regel);
            if (s.Length > 0 && (s[0] == ' ' || s[0] == '\t') && uit.Count > 0) uit[^1] += s;                         // RFC 5322: alleen CRLF weg
            else uit.Add(s);
        }
        return uit;
    }

    /// <summary>GROUP: kiest de groep; geeft laagste en hoogste artikelnummer.</summary>
    public async Task<(long Laag, long Hoog)> GroepAsync(string groep, CancellationToken ct)
    {
        if (groep.Length == 0 || groep.AsSpan().IndexOfAny("\r\n ") >= 0) throw new ArgumentException("Ongeldige groep", nameof(groep));
        var (code, tekst) = await OpdrachtAsync($"GROUP {groep}", ct).ConfigureAwait(false);
        if (code != 211) throw new NntpFout(code, $"GROUP mislukt: {tekst}");
        var d = tekst.Split(' ', StringSplitOptions.RemoveEmptyEntries);   // 211 aantal laag hoog groep
        return d.Length >= 4 && long.TryParse(d[2], out var laag) && long.TryParse(d[3], out var hoog)
            ? (laag, hoog) : throw new NntpFout(code, $"Onverwacht GROUP-antwoord: {tekst}");
    }

    /// <summary>XOVER van..tot in de gekozen groep. Teksten als Latin-1 (byte-getrouw, nodig voor handtekeningen).</summary>
    public async Task<List<OverzichtRegel>> XoverAsync(long van, long tot, CancellationToken ct)
    {
        var (code, tekst) = await OpdrachtAsync($"XOVER {van}-{tot}", ct).ConfigureAwait(false);
        if (code == 423 || code == 420) return [];                              // geen artikelen in dit bereik
        if (code != 224) throw new NntpFout(code, $"XOVER mislukt: {tekst}");
        var uit = new List<OverzichtRegel>();
        while (true)
        {
            var (start, lengte) = await LeesRegelAsync(ct).ConfigureAwait(false);
            var regel = buffer.AsSpan(start, lengte);
            if (regel.Length == 1 && regel[0] == '.') break;
            if (regel.Length > 0 && regel[0] == '.') regel = regel[1..];
            var v = System.Text.Encoding.Latin1.GetString(regel).Split('\t');
            if (v.Length >= 5 && long.TryParse(v[0], out var nr))
                uit.Add(new OverzichtRegel(nr, v[1], v[2], v[3], v[4]));
        }
        return uit;
    }

    private async Task<(int Code, string Tekst)> OpdrachtAsync(string regel, CancellationToken ct)
    {
        await SchrijfAsync(regel, ct).ConfigureAwait(false);
        return await LeesStatusAsync(ct).ConfigureAwait(false);
    }

    private async Task SchrijfAsync(string regel, CancellationToken ct)
    {
        using var limiet = Limiet(ct);
        try
        {
            await stroom.WriteAsync(Encoding.UTF8.GetBytes(regel + "\r\n"), limiet.Token).ConfigureAwait(false);
            await stroom.FlushAsync(limiet.Token).ConfigureAwait(false);
        }
        catch { Kapot = true; throw; }
    }

    private async Task<(int, string)> LeesStatusAsync(CancellationToken ct)
    {
        var (start, lengte) = await LeesRegelAsync(ct).ConfigureAwait(false);
        var tekst = Encoding.UTF8.GetString(buffer, start, lengte);
        if (tekst.Length < 3 || !int.TryParse(tekst.AsSpan(0, 3), out var code))
        {
            Kapot = true;
            throw new NntpFout(0, $"Onverwacht antwoord: {tekst}");
        }
        return (code, tekst);
    }

    /// <summary>Volgende regel zonder CRLF; geldig tot de volgende leesactie (verwijst in de eigen buffer).</summary>
    private async Task<(int Start, int Lengte)> LeesRegelAsync(CancellationToken ct)
    {
        using var limiet = Limiet(ct);
        try
        {
            while (true)
            {
                var p = Array.IndexOf(buffer, (byte)'\n', begin, einde - begin);
                if (p >= 0)
                {
                    var start = begin;
                    var lengte = p - begin;
                    if (lengte > 0 && buffer[p - 1] == '\r') lengte--;
                    begin = p + 1;
                    return (start, lengte);
                }
                if (begin > 0)
                {
                    Buffer.BlockCopy(buffer, begin, buffer, 0, einde - begin);
                    einde -= begin;
                    begin = 0;
                }
                if (einde == buffer.Length) throw new NntpFout(0, "Regel langer dan 64 KB");
                var n = await stroom.ReadAsync(buffer.AsMemory(einde), limiet.Token).ConfigureAwait(false);
                if (n == 0) throw new IOException("Verbinding gesloten door de server");
                einde += n;
            }
        }
        catch (Exception e) when (e is not NntpFout) { Kapot = true; throw; }
    }

    private CancellationTokenSource Limiet(CancellationToken ct)
    {
        var l = CancellationTokenSource.CreateLinkedTokenSource(ct);
        l.CancelAfter(timeout);
        return l;
    }

    public async ValueTask DisposeAsync()
    {
        try { if (!Kapot) await SchrijfAsync("QUIT", CancellationToken.None).ConfigureAwait(false); }
        catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException) { }
        await stroom.DisposeAsync().ConfigureAwait(false);
        tcp.Dispose();
    }

    private sealed class TelStream(Stream bron, Action<long> tel) : Stream
    {
        public override bool CanRead => bron.CanRead;
        public override bool CanSeek => bron.CanSeek;
        public override bool CanWrite => bron.CanWrite;
        public override long Length => bron.Length;
        public override long Position { get => bron.Position; set => bron.Position = value; }
        public override void Flush() => bron.Flush();
        public override Task FlushAsync(CancellationToken ct) => bron.FlushAsync(ct);
        public override int Read(byte[] buffer, int offset, int count) { var n = bron.Read(buffer, offset, count); if (n > 0) tel(n); return n; }
        public override int Read(Span<byte> buffer) { var n = bron.Read(buffer); if (n > 0) tel(n); return n; }
        public override int ReadByte() { var b = bron.ReadByte(); if (b >= 0) tel(1); return b; }
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default) { var n = await bron.ReadAsync(buffer, ct).ConfigureAwait(false); if (n > 0) tel(n); return n; }
        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct) { var n = await bron.ReadAsync(buffer.AsMemory(offset, count), ct).ConfigureAwait(false); if (n > 0) tel(n); return n; }
        public override void Write(byte[] buffer, int offset, int count) => bron.Write(buffer, offset, count);
        public override void Write(ReadOnlySpan<byte> buffer) => bron.Write(buffer);
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken ct = default) => bron.WriteAsync(buffer, ct);
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken ct) => bron.WriteAsync(buffer.AsMemory(offset, count), ct).AsTask();
        public override long Seek(long offset, SeekOrigin origin) => bron.Seek(offset, origin);
        public override void SetLength(long value) => bron.SetLength(value);
        protected override void Dispose(bool disposing) { if (disposing) bron.Dispose(); base.Dispose(disposing); }
        public override async ValueTask DisposeAsync() { await bron.DisposeAsync().ConfigureAwait(false); GC.SuppressFinalize(this); }
    }
}
