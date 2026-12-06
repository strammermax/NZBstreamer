using Microsoft.Data.Sqlite;

namespace NZBstreamer.Core.Rar;

/// <summary>Een bekend wachtwoord: per afzender en soort spot (categorie), of eigen (door de gebruiker toegevoegd).</summary>
public sealed record BekendWachtwoord(string Wachtwoord, string? Afzender, int? Categorie, int Keren, DateTimeOffset Laatst, bool Eigen);

/// <summary>
/// Onthoudt welke RAR-wachtwoorden werkten (5.7, zoals PasswordGrabber), in <c>data/wachtwoorden.db</c>.
/// Kandidaten in volgorde: zelfde afzender + soort, zelfde afzender, eigen lijst, vaakst gewerkt.
/// Wachtwoorden zijn gevoelig: nooit loggen.
/// </summary>
public sealed class WachtwoordBoek
{
    private readonly string verbinding;
    private readonly Lock schrijven = new();

    public WachtwoordBoek(string map)
    {
        Directory.CreateDirectory(map);
        verbinding = new SqliteConnectionStringBuilder { DataSource = Path.Combine(map, "wachtwoorden.db"), Pooling = false }.ToString();
        using var c = Open();
        Voer(c, """
            PRAGMA journal_mode=WAL;
            CREATE TABLE IF NOT EXISTS wachtwoorden (
              wachtwoord TEXT NOT NULL, afzender TEXT NOT NULL DEFAULT '', categorie INTEGER NOT NULL DEFAULT -1,
              keren INTEGER NOT NULL DEFAULT 0, laatst INTEGER NOT NULL, eigen INTEGER NOT NULL DEFAULT 0,
              PRIMARY KEY (wachtwoord, afzender, categorie));
            """);
    }

    private SqliteConnection Open()
    {
        var c = new SqliteConnection(verbinding);
        c.Open();
        return c;
    }

    private static int Voer(SqliteConnection c, string sql, params object?[] waarden)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        for (var i = 0; i < waarden.Length; i++) cmd.Parameters.AddWithValue("$" + (char)('a' + i), waarden[i] ?? DBNull.Value);
        return cmd.ExecuteNonQuery();
    }

    private static bool Geldig(string? w) => !string.IsNullOrWhiteSpace(w) && w.Trim().Length <= 128;

    /// <summary>Dit wachtwoord opende een archief van deze afzender/soort: één keer erbij tellen.</summary>
    public void Werkte(string wachtwoord, string? afzender, int? categorie)
    {
        if (!Geldig(wachtwoord)) return;
        lock (schrijven)
        {
            using var c = Open();
            Voer(c, """
                INSERT INTO wachtwoorden (wachtwoord, afzender, categorie, keren, laatst) VALUES ($a, $b, $c, 1, $d)
                ON CONFLICT(wachtwoord, afzender, categorie) DO UPDATE SET keren = keren + 1, laatst = excluded.laatst
                """, wachtwoord.Trim(), afzender?.Trim() ?? "", categorie ?? -1, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        }
    }

    /// <summary>Eigen wachtwoord (geldt voor iedereen). False = ongeldig.</summary>
    public bool VoegToe(string? wachtwoord)
    {
        if (!Geldig(wachtwoord)) return false;
        lock (schrijven)
        {
            using var c = Open();
            Voer(c, """
                INSERT INTO wachtwoorden (wachtwoord, afzender, categorie, keren, laatst, eigen) VALUES ($a, '', -1, 0, $b, 1)
                ON CONFLICT(wachtwoord, afzender, categorie) DO UPDATE SET eigen = 1
                """, wachtwoord!.Trim(), DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        }
        return true;
    }

    /// <summary>Verwijdert de rijen van dit wachtwoord; met afzender alleen die van die afzender. False = niets gevonden.</summary>
    public bool Verwijder(string wachtwoord, string? afzender)
    {
        lock (schrijven)
        {
            using var c = Open();
            return afzender is null
                ? Voer(c, "DELETE FROM wachtwoorden WHERE wachtwoord = $a", wachtwoord) > 0
                : Voer(c, "DELETE FROM wachtwoorden WHERE wachtwoord = $a AND afzender = $b", wachtwoord, afzender) > 0;
        }
    }

    /// <summary>Alles, vaakst gewerkt eerst.</summary>
    public List<BekendWachtwoord> Lijst()
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT wachtwoord, afzender, categorie, keren, laatst, eigen FROM wachtwoorden ORDER BY keren DESC, laatst DESC LIMIT 2000";
        using var r = cmd.ExecuteReader();
        var uit = new List<BekendWachtwoord>();
        while (r.Read())
            uit.Add(new BekendWachtwoord(r.GetString(0), r.GetString(1) is { Length: > 0 } a ? a : null, r.GetInt32(2) is >= 0 and var k ? k : null,
                r.GetInt32(3), DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(4)), r.GetInt32(5) == 1));
        return uit;
    }

    /// <summary>Kandidaten voor een archief van deze afzender/soort, in volgorde van kans.</summary>
    public List<string> Kandidaten(string? afzender, int? categorie, int max)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            SELECT wachtwoord FROM wachtwoorden GROUP BY wachtwoord
            ORDER BY
              MAX(afzender = $a AND $a <> '' AND categorie = $c) DESC,
              MAX(afzender = $a AND $a <> '') DESC,
              MAX(eigen) DESC,
              SUM(keren) DESC, MAX(laatst) DESC
            LIMIT $m
            """;
        cmd.Parameters.AddWithValue("$a", afzender?.Trim() ?? "");
        cmd.Parameters.AddWithValue("$c", categorie ?? -1);
        cmd.Parameters.AddWithValue("$m", Math.Clamp(max, 0, 50));
        using var r = cmd.ExecuteReader();
        var uit = new List<string>();
        while (r.Read()) uit.Add(r.GetString(0));
        return uit;
    }
}
