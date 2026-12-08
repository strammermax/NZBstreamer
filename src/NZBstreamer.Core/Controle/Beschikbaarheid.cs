using Microsoft.Data.Sqlite;
using NZBstreamer.Core.Nntp;
using NZBstreamer.Core.Nzb;

namespace NZBstreamer.Core.Controle;

/// <summary>Uitslag van een steekproef: hoeveel segmenten getest en hoeveel weg (5.8).</summary>
public sealed record Uitslag(string NzbId, int Getest, int Ontbrekend, DateTimeOffset Wanneer)
{
    public bool Compleet => Ontbrekend == 0;
    public double Percentage => Getest == 0 ? 100 : Math.Round(100.0 * (Getest - Ontbrekend) / Getest, 1);
}

/// <summary>
/// Usenet-beschikbaarheid (5.8, zoals UsenetControle): een steekproef van segmenten met STAT (haalt niets op),
/// gelijkmatig verdeeld over alle bestanden. Uitslagen in <c>data/controle.db</c>.
/// </summary>
public sealed class Beschikbaarheid
{
    private readonly string verbinding;
    private readonly Lock schrijven = new();

    public Beschikbaarheid(string map)
    {
        Directory.CreateDirectory(map);
        verbinding = new SqliteConnectionStringBuilder { DataSource = Path.Combine(map, "controle.db"), Pooling = false }.ToString();
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            PRAGMA journal_mode=WAL;
            CREATE TABLE IF NOT EXISTS controle (nzbid TEXT PRIMARY KEY, getest INTEGER NOT NULL, ontbrekend INTEGER NOT NULL, wanneer INTEGER NOT NULL);
            """;
        cmd.ExecuteNonQuery();
    }

    private SqliteConnection Open()
    {
        var c = new SqliteConnection(verbinding);
        c.Open();
        return c;
    }

    /// <summary>Steekproefgrootte: 2% van de segmenten, minstens 20 en hooguit 200 (of alles als het er minder zijn).</summary>
    internal static List<NzbSegment> Steekproef(NzbDocument nzb)
    {
        var alle = nzb.Bestanden.SelectMany(b => b.Segmenten).ToList();
        var n = Math.Min(alle.Count, Math.Clamp(alle.Count / 50, 20, 200));
        if (n == alle.Count) return alle;
        // Gelijkmatig verdeeld, eerste en laatste altijd mee.
        return Enumerable.Range(0, n).Select(i => alle[(int)((long)i * (alle.Count - 1) / (n - 1))]).ToList();
    }

    public async Task<Uitslag> ControleerAsync(string nzbId, NzbDocument nzb, IArtikelBron bron, CancellationToken ct = default, int maxGelijktijdigeControles = 4)
    {
        var proef = Steekproef(nzb);
        var weg = 0;
        await Parallel.ForEachAsync(proef, new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(maxGelijktijdigeControles, 1, 16), CancellationToken = ct }, async (s, c) =>
        {
            if (!await bron.BestaatAsync(s.MessageId, c).ConfigureAwait(false)) Interlocked.Increment(ref weg);
        }).ConfigureAwait(false);
        var u = new Uitslag(nzbId, proef.Count, weg, DateTimeOffset.UtcNow);
        lock (schrijven)
        {
            using var c = Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "INSERT OR REPLACE INTO controle (nzbid, getest, ontbrekend, wanneer) VALUES ($a, $b, $c, $d)";
            cmd.Parameters.AddWithValue("$a", nzbId);
            cmd.Parameters.AddWithValue("$b", u.Getest);
            cmd.Parameters.AddWithValue("$c", u.Ontbrekend);
            cmd.Parameters.AddWithValue("$d", u.Wanneer.ToUnixTimeSeconds());
            cmd.ExecuteNonQuery();
        }
        return u;
    }

    public Uitslag? Laatste(string nzbId) => Lijst(nzbId).FirstOrDefault();

    /// <summary>Alle uitslagen, slechtste eerst (of één NZB).</summary>
    public List<Uitslag> Lijst(string? nzbId = null)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = nzbId is null
            ? "SELECT nzbid, getest, ontbrekend, wanneer FROM controle ORDER BY CAST(ontbrekend AS REAL) / MAX(getest, 1) DESC, wanneer DESC"
            : "SELECT nzbid, getest, ontbrekend, wanneer FROM controle WHERE nzbid = $a";
        if (nzbId is not null) cmd.Parameters.AddWithValue("$a", nzbId);
        using var r = cmd.ExecuteReader();
        var uit = new List<Uitslag>();
        while (r.Read()) uit.Add(new Uitslag(r.GetString(0), r.GetInt32(1), r.GetInt32(2), DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(3))));
        return uit;
    }

    /// <summary>Wanneer moet deze NZB weer? Nooit gecontroleerd of langer dan <paramref name="dagen"/> geleden.</summary>
    public bool IsAanDeBeurt(string nzbId, int dagen) => Laatste(nzbId) is not { } u || DateTimeOffset.UtcNow - u.Wanneer >= TimeSpan.FromDays(dagen);
}
