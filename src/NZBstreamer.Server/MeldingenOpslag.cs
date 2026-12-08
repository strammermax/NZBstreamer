using Microsoft.Data.Sqlite;

namespace NZBstreamer.Server;

public sealed record ServerMelding(long Id, string Soort, string Titel, string Tekst, string? Link,
    DateTimeOffset Tijd, bool Gelezen, string Ernst = "info", string? Poster = null);
public sealed record MeldingenPagina(IReadOnlyList<ServerMelding> Meldingen, int Ongelezen,
    IReadOnlyDictionary<string, int> PerSoort, int Totaal, int Pagina, int PerPagina);
public sealed record MeldingenWijziging(IReadOnlyList<long>? Ids, bool? Gelezen = null);
public sealed record MeldingenStatusWijziging(IReadOnlyList<long>? Ids, bool Gelezen);
public sealed record MeldingAanmaken(long GebruikerId, string Soort, string Titel, string Tekst,
    string? Link = null, string Ernst = "info", string? Poster = null, string? Oorzaak = null);

/// <summary>Persistente meldingen per gebruiker; gebruiker 0 is de gedeelde lijst zonder accounts.</summary>
public sealed class MeldingenOpslag
{
    private readonly string verbinding;
    private static readonly long Retentie = TimeSpan.FromDays(90).Ticks;

    public MeldingenOpslag(string dataMap)
    {
        Directory.CreateDirectory(dataMap);
        verbinding = new SqliteConnectionStringBuilder { DataSource = Path.Combine(dataMap, "meldingen.db"), Pooling = false }.ToString();
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = """
            PRAGMA journal_mode=WAL;
            CREATE TABLE IF NOT EXISTS meldingen (
              id INTEGER PRIMARY KEY AUTOINCREMENT, gebruiker_id INTEGER NOT NULL, soort TEXT NOT NULL,
              titel TEXT NOT NULL, tekst TEXT NOT NULL, link TEXT, tijd INTEGER NOT NULL, gelezen INTEGER NOT NULL DEFAULT 0,
              ernst TEXT NOT NULL, poster TEXT, oorzaak TEXT);
            CREATE INDEX IF NOT EXISTS meldingen_gebruiker_tijd ON meldingen(gebruiker_id,tijd DESC);
            CREATE UNIQUE INDEX IF NOT EXISTS meldingen_oorzaak ON meldingen(gebruiker_id,soort,oorzaak) WHERE oorzaak IS NOT NULL;
            """;
        cmd.ExecuteNonQuery();
        Opruim(c);
    }

    private SqliteConnection Open() { var c = new SqliteConnection(verbinding); c.Open(); return c; }
    private static long Nu() => DateTimeOffset.UtcNow.UtcTicks;
    private static void Opruim(SqliteConnection c)
    { using var cmd = c.CreateCommand(); cmd.CommandText = "DELETE FROM meldingen WHERE tijd < $grens"; cmd.Parameters.AddWithValue("$grens", Nu() - Retentie); cmd.ExecuteNonQuery(); }

    public long VoegToe(MeldingAanmaken m)
    {
        if (m.GebruikerId < 0 || m.Soort.Length is 0 or > 40 || m.Titel.Length > 300 || m.Tekst.Length > 4000 ||
            m.Link?.Length > 1000 || m.Poster?.Length > 1000 || m.Oorzaak?.Length > 300 ||
            m.Ernst is not ("info" or "gelukt" or "waarschuwing" or "fout")) throw new ArgumentException("Ongeldige melding.");
        using var c = Open(); Opruim(c); using var cmd = c.CreateCommand();
        cmd.CommandText = "INSERT INTO meldingen(gebruiker_id,soort,titel,tekst,link,tijd,ernst,poster,oorzaak) VALUES($u,$s,$ti,$te,$l,$n,$e,$p,$o) ON CONFLICT(gebruiker_id,soort,oorzaak) WHERE oorzaak IS NOT NULL DO NOTHING RETURNING id;";
        cmd.Parameters.AddWithValue("$u", m.GebruikerId); cmd.Parameters.AddWithValue("$s", m.Soort); cmd.Parameters.AddWithValue("$ti", m.Titel);
        cmd.Parameters.AddWithValue("$te", m.Tekst); cmd.Parameters.AddWithValue("$l", (object?)m.Link ?? DBNull.Value); cmd.Parameters.AddWithValue("$n", Nu());
        cmd.Parameters.AddWithValue("$e", m.Ernst); cmd.Parameters.AddWithValue("$p", (object?)m.Poster ?? DBNull.Value); cmd.Parameters.AddWithValue("$o", (object?)m.Oorzaak ?? DBNull.Value);
        var result = cmd.ExecuteScalar();
        var id = result is null or DBNull ? 0 : Convert.ToInt64(result);
        if (id == 0 && m.Oorzaak is not null)
        { using var find = c.CreateCommand(); find.CommandText = "SELECT id FROM meldingen WHERE gebruiker_id=$u AND soort=$s AND oorzaak=$o"; find.Parameters.AddWithValue("$u",m.GebruikerId); find.Parameters.AddWithValue("$s",m.Soort); find.Parameters.AddWithValue("$o",m.Oorzaak); id=Convert.ToInt64(find.ExecuteScalar()); }
        return id;
    }

    public MeldingenPagina Lees(long uid, int pagina, int perPagina, string? soort, bool? gelezen, string? zoek, DateTimeOffset? vanaf = null, DateTimeOffset? tot = null)
    {
        using var c = Open(); Opruim(c);
        using var count = c.CreateCommand(); count.CommandText = "SELECT COUNT(*) FROM meldingen WHERE gebruiker_id=$u" + Filter(); Parameters(count);
        var totaal = Convert.ToInt32(count.ExecuteScalar());
        using var cmd = c.CreateCommand(); cmd.CommandText = "SELECT id,soort,titel,tekst,link,tijd,gelezen,ernst,poster FROM meldingen WHERE gebruiker_id=$u" + Filter() + " ORDER BY tijd DESC,id DESC LIMIT $lim OFFSET $off";
        Parameters(cmd); cmd.Parameters.AddWithValue("$lim", perPagina); cmd.Parameters.AddWithValue("$off", (pagina - 1) * perPagina);
        var rows = new List<ServerMelding>(); using (var r = cmd.ExecuteReader()) while (r.Read()) rows.Add(new(r.GetInt64(0),r.GetString(1),r.GetString(2),r.GetString(3),r.IsDBNull(4)?null:r.GetString(4),new DateTimeOffset(r.GetInt64(5),TimeSpan.Zero),r.GetInt32(6)!=0,r.GetString(7),r.IsDBNull(8)?null:r.GetString(8)));
        using var stats = c.CreateCommand(); stats.CommandText = "SELECT soort,COUNT(*) FROM meldingen WHERE gebruiker_id=$u AND gelezen=0 GROUP BY soort"; stats.Parameters.AddWithValue("$u",uid);
        var perSoort = new Dictionary<string,int>(StringComparer.Ordinal); using (var r = stats.ExecuteReader()) while(r.Read()) perSoort[r.GetString(0)] = r.GetInt32(1);
        return new(rows, perSoort.Values.Sum(), perSoort, totaal, pagina, perPagina);
        string Filter() => (string.IsNullOrWhiteSpace(soort) ? "" : " AND soort=$s") + (gelezen is null ? "" : " AND gelezen=$g") + (string.IsNullOrWhiteSpace(zoek) ? "" : " AND (titel LIKE $q OR tekst LIKE $q)") + (vanaf is null ? "" : " AND tijd >= $vanaf") + (tot is null ? "" : " AND tijd <= $tot");
        void Parameters(SqliteCommand q) { q.Parameters.AddWithValue("$u",uid); if(!string.IsNullOrWhiteSpace(soort)) q.Parameters.AddWithValue("$s",soort); if(gelezen is not null) q.Parameters.AddWithValue("$g",gelezen.Value?1:0); if(!string.IsNullOrWhiteSpace(zoek)) q.Parameters.AddWithValue("$q", "%"+zoek.Trim().Replace("%","\\%").Replace("_","\\_")+"%"); if(vanaf is not null) q.Parameters.AddWithValue("$vanaf",vanaf.Value.UtcTicks); if(tot is not null) q.Parameters.AddWithValue("$tot",tot.Value.UtcTicks); }
    }

    public void Markeer(long uid, IReadOnlyList<long>? ids, bool? gelezen)
    { using var c=Open(); Opruim(c); using var cmd=c.CreateCommand(); if(ids is null || ids.Count==0) { cmd.CommandText="UPDATE meldingen SET gelezen=$g WHERE gebruiker_id=$u"; cmd.Parameters.AddWithValue("$u",uid); cmd.Parameters.AddWithValue("$g",gelezen is null ? 1 : gelezen.Value?1:0); } else { cmd.CommandText="UPDATE meldingen SET gelezen=$g WHERE gebruiker_id=$u AND id IN ("+string.Join(',',ids.Distinct().Select((_,i)=>"$i"+i))+")"; cmd.Parameters.AddWithValue("$u",uid); cmd.Parameters.AddWithValue("$g",gelezen is null?1:gelezen.Value?1:0); var i=0; foreach(var id in ids.Distinct()) cmd.Parameters.AddWithValue("$i"+i++,id); } cmd.ExecuteNonQuery(); }
    public bool Verwijder(long uid,long id) { using var c=Open(); using var cmd=c.CreateCommand(); cmd.CommandText="DELETE FROM meldingen WHERE gebruiker_id=$u AND id=$i"; cmd.Parameters.AddWithValue("$u",uid); cmd.Parameters.AddWithValue("$i",id); return cmd.ExecuteNonQuery()>0; }
    public void WisGelezen(long uid) { using var c=Open(); using var cmd=c.CreateCommand(); cmd.CommandText="DELETE FROM meldingen WHERE gebruiker_id=$u AND gelezen=1"; cmd.Parameters.AddWithValue("$u",uid); cmd.ExecuteNonQuery(); }
    public void WisGebruiker(long uid) { using var c=Open(); using var cmd=c.CreateCommand(); cmd.CommandText="DELETE FROM meldingen WHERE gebruiker_id=$u"; cmd.Parameters.AddWithValue("$u",uid); cmd.ExecuteNonQuery(); }
}
