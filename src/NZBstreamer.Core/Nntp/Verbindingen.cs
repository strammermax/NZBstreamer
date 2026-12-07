using System.Diagnostics;
using System.Net;
using NZBstreamer.Core.Instellingen;

namespace NZBstreamer.Core.Nntp;

public sealed record TestUitslag(bool Ok, int? Code, string Melding, long Ms);

/// <summary>
/// Beheert twee pools op dezelfde newsserver: <see cref="Sync"/> (spots/reacties) en <see cref="Stream"/> (streamen/downloaden).
/// Samen nooit meer dan het maximum van het abonnement. Na een wijziging worden de pools vervangen.
/// </summary>
public sealed class Verbindingen(InstellingenOpslag opslag, IUsenetVerbruik? verbruik = null) : IAsyncDisposable
{
    private readonly Lock slot = new();
    private (NntpPool Sync, NntpPool Stream)? pools;

    public bool Ingesteld => !string.IsNullOrWhiteSpace(opslag.LeesInstellingen().Verbindingen.Host);

    public IArtikelBron Sync => Pools().Sync;
    public IArtikelBron Stream => Pools().Stream;
    /// <summary>Headers ophalen (spots) via de sync-pool.</summary>
    public IOverzichtBron Overzicht => Pools().Sync;

    private (NntpPool Sync, NntpPool Stream) Pools()
    {
        lock (slot)
        {
            if (pools is { } p) return p;
            var v = opslag.LeesInstellingen().Verbindingen;
            if (string.IsNullOrWhiteSpace(v.Host)) throw new InvalidOperationException("Er is nog geen newsserver ingesteld.");
            var ww = opslag.LeesGeheimen().NewsWachtwoord;
            Action<long>? tel = verbruik is null ? null : verbruik.BytesOntvangen;
            var nntp = Maak(v, ww, Math.Max(v.SyncVerbindingen, v.StreamVerbindingen)) with { BytesOntvangen = tel };
            pools = (new NntpPool(nntp with { MaxVerbindingen = Math.Max(1, v.SyncVerbindingen) }), new NntpPool(nntp with { MaxVerbindingen = Math.Max(1, v.StreamVerbindingen) }));
            return pools.Value;
        }
    }

    /// <summary>Nieuwe instellingen: oude pools sluiten; de volgende aanvraag bouwt nieuwe.</summary>
    public async Task VernieuwAsync()
    {
        (NntpPool, NntpPool)? oud;
        lock (slot) { oud = pools; pools = null; }
        if (oud is var (a, b)) { await a.DisposeAsync(); await b.DisposeAsync(); }
    }

    public static NntpInstellingen Maak(VerbindingInstellingen v, string? wachtwoord, int max)
        => new(v.Host.Trim(), v.Poort, v.Ssl, string.IsNullOrWhiteSpace(v.Gebruiker) ? null : v.Gebruiker.Trim(), wachtwoord, Math.Max(1, max));

    /// <summary>Verbindt en logt in (geen artikelen). Fouten worden een uitslag, geen uitzondering.</summary>
    public static async Task<TestUitslag> TestAsync(VerbindingInstellingen v, string? wachtwoord, CancellationToken ct = default)
    {
        var klok = Stopwatch.StartNew();
        try
        {
            var inst = Maak(v, wachtwoord, 1);
            await using var verbinding = await NntpVerbinding.VerbindAsync(inst with { Timeout = TimeSpan.FromSeconds(10) }, ct);
            return new TestUitslag(true, null, "Verbonden en ingelogd", klok.ElapsedMilliseconds);
        }
        catch (NntpFout e) { return new TestUitslag(false, e.Code, e.Message, klok.ElapsedMilliseconds); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return new TestUitslag(false, null, "Geen antwoord binnen 10 seconden", klok.ElapsedMilliseconds); }
        catch (Exception e) when (e is IOException or System.Net.Sockets.SocketException or System.Security.Authentication.AuthenticationException)
        {
            return new TestUitslag(false, null, $"Verbinden mislukt: {e.Message}", klok.ElapsedMilliseconds);
        }
    }

    /// <summary>Controle van invoer; leeg = goed. Sleutel = veldnaam (camelCase, zoals de API).</summary>
    public static Dictionary<string, string> Controleer(VerbindingInstellingen v)
    {
        var f = new Dictionary<string, string>();
        if (string.IsNullOrWhiteSpace(v.Host) || v.Host.Trim().Length > 253 || v.Host.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)))
            f["host"] = "Vul een geldige servernaam in.";
        if (v.Poort is < 1 or > 65535) f["poort"] = "Poort moet tussen 1 en 65535 liggen.";
        if (!v.Ssl && !IsLokaal(v.Host)) f["ssl"] = "Zonder SSL alleen voor tests op deze computer.";
        if (v.Gebruiker is { } g && g.Any(char.IsControl)) f["gebruiker"] = "Ongeldige gebruikersnaam.";
        if (v.MaxVerbindingen is < 2 or > 100) f["maxVerbindingen"] = "Maximum moet tussen 2 en 100 liggen.";
        if (v.SyncVerbindingen is < 1 or > 4) f["syncVerbindingen"] = "Synchroniseren: 1 tot 4 verbindingen.";
        else if (v.SyncVerbindingen >= v.MaxVerbindingen) f["syncVerbindingen"] = "Laat minstens één verbinding over voor streamen.";
        if (v.RetentieJaren is < 0 or > 50) f["retentieJaren"] = "Retentie tussen 0 en 50 jaar.";
        return f;
    }

    private static bool IsLokaal(string host)
        => host.Trim() is "localhost" || (IPAddress.TryParse(host.Trim(), out var ip) && IPAddress.IsLoopback(ip));

    public async ValueTask DisposeAsync() => await VernieuwAsync();
}
