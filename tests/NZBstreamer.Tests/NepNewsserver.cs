using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace NZBstreamer.Tests;

/// <summary>Minimale NNTP-server op 127.0.0.1 voor tests (geen TLS). Artikelen: Message-ID → body (bytes).</summary>
public sealed class NepNewsserver : IAsyncDisposable
{
    private readonly TcpListener luisteraar = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource stop = new();
    private readonly Task lus;
    private int verbindingen, maxTegelijk, tegelijk;

    public ConcurrentDictionary<string, byte[]> Artikelen { get; } = new();

    /// <summary>Overzicht per groep: artikelnummer → XOVER-velden (onderwerp, van, datum, message-id), Latin-1.</summary>
    public ConcurrentDictionary<string, SortedDictionary<long, string[]>> Groepen { get; } = new();

    private int heads;
    /// <summary>Aantal HEAD-opdrachten (om caching te testen).</summary>
    public int Heads => Volatile.Read(ref heads);

    /// <summary>Headers per Message-ID (voor HEAD), Latin-1 regels.</summary>
    public ConcurrentDictionary<string, List<string>> Koppen { get; } = new();
    public string? Gebruiker { get; init; }
    public string? Wachtwoord { get; init; }
    /// <summary>Sluit de verbinding na zoveel BODY-opdrachten (0 = nooit): test voor herstel.</summary>
    public int SluitNaBodies { get; set; }
    public int Poort => ((IPEndPoint)luisteraar.LocalEndpoint).Port;
    public int Verbindingen => Volatile.Read(ref verbindingen);
    public int MaxTegelijk => Volatile.Read(ref maxTegelijk);

    public NepNewsserver()
    {
        luisteraar.Start();
        lus = Task.Run(AccepteerAsync);
    }

    private async Task AccepteerAsync()
    {
        try
        {
            while (!stop.IsCancellationRequested)
            {
                var client = await luisteraar.AcceptTcpClientAsync(stop.Token);
                _ = Task.Run(() => BedienAsync(client));
            }
        }
        catch (OperationCanceledException) { }
    }

    private async Task BedienAsync(TcpClient client)
    {
        Interlocked.Increment(ref verbindingen);
        var nu = Interlocked.Increment(ref tegelijk);
        int oud;
        while (nu > (oud = Volatile.Read(ref maxTegelijk)) && Interlocked.CompareExchange(ref maxTegelijk, nu, oud) != oud) { }
        try
        {
            using var _ = client;
            var s = client.GetStream();
            using var lezer = new StreamReader(s, Encoding.ASCII);
            async Task Zeg(string t) => await s.WriteAsync(Encoding.ASCII.GetBytes(t + "\r\n"));
            await Zeg("200 NepNews klaar");
            var bodies = 0;
            string? gebruiker = null, groep = null;
            while (await lezer.ReadLineAsync() is { } regel)
            {
                if (regel.StartsWith("AUTHINFO USER ")) { gebruiker = regel[14..]; await Zeg("381 wachtwoord"); }
                else if (regel.StartsWith("AUTHINFO PASS "))
                    await Zeg(gebruiker == Gebruiker && regel[14..] == Wachtwoord ? "281 ok" : "481 fout");
                else if (regel.StartsWith("BODY <") && regel.EndsWith('>'))
                {
                    if (Gebruiker is not null && gebruiker is null) { await Zeg("480 inloggen vereist"); continue; }
                    if (SluitNaBodies > 0 && ++bodies > SluitNaBodies) return;   // verbinding verbreken
                    if (!Artikelen.TryGetValue(regel[6..^1], out var body)) { await Zeg("430 niet gevonden"); continue; }
                    var uit = new MemoryStream();
                    uit.Write(Encoding.ASCII.GetBytes($"222 0 {regel[5..]}\r\n"));
                    foreach (var r in Regels(body))
                    {
                        if (r.Length > 0 && r[0] == '.') uit.WriteByte((byte)'.');   // dot-stuffing
                        uit.Write(r);
                        uit.Write("\r\n"u8);
                    }
                    uit.Write(".\r\n"u8);
                    await s.WriteAsync(uit.ToArray());
                }
                else if (regel.StartsWith("STAT <") && regel.EndsWith('>'))
                    await Zeg(Artikelen.ContainsKey(regel[6..^1]) ? $"223 0 {regel[5..]}" : "430 niet gevonden");
                else if (regel.StartsWith("HEAD <") && regel.EndsWith('>'))
                {
                    Interlocked.Increment(ref heads);
                    if (!Koppen.TryGetValue(regel[6..^1], out var kop)) { await Zeg("430 niet gevonden"); continue; }
                    var uit = new MemoryStream();
                    uit.Write(Encoding.ASCII.GetBytes($"221 0 {regel[5..]}\r\n"));
                    foreach (var k in kop) uit.Write(Encoding.Latin1.GetBytes(k + "\r\n"));
                    uit.Write(".\r\n"u8);
                    await s.WriteAsync(uit.ToArray());
                }
                else if (regel.StartsWith("GROUP "))
                {
                    groep = regel[6..];
                    if (!Groepen.TryGetValue(groep, out var g)) { await Zeg("411 geen groep"); groep = null; continue; }
                    await Zeg(g.Count == 0 ? $"211 0 0 0 {groep}" : $"211 {g.Count} {g.Keys.First()} {g.Keys.Last()} {groep}");
                }
                else if (regel.StartsWith("XOVER "))
                {
                    if (groep is null) { await Zeg("412 geen groep gekozen"); continue; }
                    var d = regel[6..].Split('-');
                    long van = long.Parse(d[0]), tot = long.Parse(d[1]);
                    var uit = new MemoryStream();
                    uit.Write("224 overzicht\r\n"u8);
                    foreach (var (nr, v) in Groepen[groep].Where(p => p.Key >= van && p.Key <= tot))
                        uit.Write(Encoding.Latin1.GetBytes($"{nr}\t{v[0]}\t{v[1]}\t{v[2]}\t{v[3]}\t\t100\t1\r\n"));
                    uit.Write(".\r\n"u8);
                    await s.WriteAsync(uit.ToArray());
                }
                else if (regel == "QUIT") { await Zeg("205 doei"); return; }
                else await Zeg("500 onbekend");
            }
        }
        catch (IOException) { }
        finally { Interlocked.Decrement(ref tegelijk); }
    }

    private static IEnumerable<byte[]> Regels(byte[] body)
    {
        var start = 0;
        for (var i = 0; i < body.Length; i++)
        {
            if (body[i] != '\n') continue;
            var eind = i > start && body[i - 1] == '\r' ? i - 1 : i;
            yield return body[start..eind];
            start = i + 1;
        }
        if (start < body.Length) yield return body[start..];
    }

    public async ValueTask DisposeAsync()
    {
        stop.Cancel();
        luisteraar.Stop();
        try { await lus; } catch (Exception e) when (e is OperationCanceledException or SocketException or ObjectDisposedException) { }
        stop.Dispose();
    }
}
