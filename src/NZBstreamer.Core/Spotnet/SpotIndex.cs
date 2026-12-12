using Microsoft.Data.Sqlite;
using System.Text.RegularExpressions;

namespace NZBstreamer.Core.Spotnet;

public sealed record SpotRij(string MessageId, string Titel, string Tag, string Poster, int Categorie, IReadOnlyList<string> SubCats,
    long Grootte, DateTimeOffset Datum, string? SpotterId, int Reacties = 0, double? Waardering = null, string? Groep = null, int Versies = 1);

/// <param name="Tekst">null = nog niet opgehaald (gebeurt bij openen van de spot).</param>
public sealed record Reactie(string MessageId, string Poster, DateTimeOffset Datum, int Waardering, string? Tekst, bool Geverifieerd, string? SpotterId);

public sealed record SpotZoekVraag(string? Tekst = null, int? Categorie = null, IReadOnlyList<string>? SubCats = null,
    string? Poster = null, int Pagina = 1, int PerPagina = 50, bool Gegroepeerd = false, string? Groep = null,
    string? Veld = null, string? Jaar = null, string? Sorteer = null, bool? Oplopend = null, bool Bewaard = false,
    IReadOnlyList<string>? BewaardeIds = null, DateTimeOffset? Sinds = null, double? MinimumCijfer = null,
    IReadOnlyList<string>? SpotterIds = null, string? Beginletter = null, IReadOnlyList<string>? ZoekIds = null);

public sealed record SpotterAantal(string Poster, int Aantal);
/// <summary>Nieuwe spots per categorie (zelfde sleutels als de webclient) en de actiefste spotters.</summary>
public sealed record SpotAantallen(int Beeld, int Series, int Boeken, int Erotiek, int Muziek, int Spellen, int Applicaties, IReadOnlyList<SpotterAantal> Spotters);

public sealed record SpotLijst(int Totaal, IReadOnlyList<SpotRij> Spots);
public sealed record SerieAantallen(int Uniek, int Totaal);

/// <summary>Geblokkeerde spotter (op spotter-id: de naam kan iedereen gebruiken, de sleutel niet).</summary>
public sealed record Blokkade(string SpotterId, string? Poster, string? Reden, DateTimeOffset Sinds);

/// <summary>
/// Spots in SQLite (<c>data/spots.db</c>) met FTS5 voor snel zoeken op titel, tag en afzender. Eén schrijver
/// (de sync), veel lezers; WAL-modus. Weinig geheugen: niets in RAM behalve de SQLite-cache.
/// </summary>
public sealed class SpotIndex : IDisposable
{
    private readonly string verbinding;
    private readonly SemaphoreSlim schrijven = new(1, 1);

    public event Action<IReadOnlyList<SpotKop>, IReadOnlyList<string>>? SpotsGewijzigd;

    public SpotIndex(string map)
    {
        Directory.CreateDirectory(map);
        verbinding = new SqliteConnectionStringBuilder { DataSource = Path.Combine(map, "spots.db"), Pooling = false }.ToString();
        using var c = Open();
        Voer(c, """
            PRAGMA journal_mode=WAL;
            PRAGMA synchronous=NORMAL;
            CREATE TABLE IF NOT EXISTS spots (
              id INTEGER PRIMARY KEY, messageid TEXT NOT NULL UNIQUE, titel TEXT NOT NULL, tag TEXT NOT NULL, poster TEXT NOT NULL,
              categorie INTEGER NOT NULL, subcats TEXT NOT NULL, grootte INTEGER NOT NULL, datum INTEGER NOT NULL, spotterid TEXT);
            CREATE INDEX IF NOT EXISTS spots_datum ON spots(datum DESC);
            CREATE INDEX IF NOT EXISTS spots_cat_datum ON spots(categorie, datum DESC);
            CREATE INDEX IF NOT EXISTS spots_spotter ON spots(spotterid);
            CREATE VIRTUAL TABLE IF NOT EXISTS spots_fts USING fts5(titel, tag, poster, content='spots', content_rowid='id', tokenize='unicode61 remove_diacritics 2');
            CREATE TRIGGER IF NOT EXISTS spots_ai AFTER INSERT ON spots BEGIN
              INSERT INTO spots_fts(rowid, titel, tag, poster) VALUES (new.id, new.titel, new.tag, new.poster); END;
            CREATE TRIGGER IF NOT EXISTS spots_ad AFTER DELETE ON spots BEGIN
              INSERT INTO spots_fts(spots_fts, rowid, titel, tag, poster) VALUES ('delete', old.id, old.titel, old.tag, old.poster); END;
            CREATE TABLE IF NOT EXISTS sync (groep TEXT PRIMARY KEY, laatste INTEGER NOT NULL);
            CREATE TABLE IF NOT EXISTS reacties (
              messageid TEXT PRIMARY KEY, spot TEXT NOT NULL, poster TEXT NOT NULL, datum INTEGER NOT NULL, waardering INTEGER NOT NULL,
              tekst TEXT, geverifieerd INTEGER, spotterid TEXT);
            CREATE INDEX IF NOT EXISTS reacties_spot ON reacties(spot, datum);
            CREATE TABLE IF NOT EXISTS details (messageid TEXT PRIMARY KEY, json TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS ruwe_artikelen (messageid TEXT PRIMARY KEY, tekst TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS geblokkeerd (spotterid TEXT PRIMARY KEY, poster TEXT, reden TEXT, sinds INTEGER NOT NULL);
            CREATE TABLE IF NOT EXISTS bewaard (messageid TEXT PRIMARY KEY, sinds INTEGER NOT NULL);
            CREATE TABLE IF NOT EXISTS verborgen (messageid TEXT PRIMARY KEY, reden TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS zwartelijst (spotterid TEXT PRIMARY KEY);
            CREATE TABLE IF NOT EXISTS zwartelijst_info (id INTEGER PRIMARY KEY CHECK (id = 1), bron TEXT NOT NULL, bijgewerkt INTEGER NOT NULL);
            CREATE TABLE IF NOT EXISTS nzbspot (nzbid TEXT PRIMARY KEY, messageid TEXT NOT NULL);
            """);
        if (!HeeftKolom(c, "spots", "groep")) Voer(c, "ALTER TABLE spots ADD COLUMN groep TEXT");
        if (!HeeftKolom(c, "sync", "eerste")) Voer(c, "ALTER TABLE sync ADD COLUMN eerste INTEGER");
        Voer(c, "CREATE INDEX IF NOT EXISTS spots_groep ON spots(groep, datum DESC)");
        VulGroepen(c);
    }

    private static bool HeeftKolom(SqliteConnection c, string tabel, string kolom)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = $"SELECT COUNT(*) FROM pragma_table_info('{tabel}') WHERE name = $k";
        cmd.Parameters.AddWithValue("$k", kolom);
        return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
    }

    private static readonly Regex MuziekFormaatTussenHaakjes = new(@"(?:\[[^\]]*(?:mp3|flac|aac|alac|wav|wma|aiff|ape|dts|opus|ogg|m4a|\d{2,3}\s?kbps|\d{2,3}bit|\d{2,3}(?:\.\d)?khz)[^\]]*\]|\([^\)]*(?:mp3|flac|aac|alac|wav|wma|aiff|ape|dts|opus|ogg|m4a|\d{2,3}\s?kbps|\d{2,3}bit|\d{2,3}(?:\.\d)?khz)[^\)]*\))", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex MuziekFormaat = new(@"\b(?:mp3|flac|aac|alac|wav|wma|aiff|ape|dts|opus|ogg|m4a|lossless|hi[ -]?res|\d{2,3}\s?kbps|\d{2,3}bit|\d{2,3}(?:\.\d)?khz)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>Groepsleutel voor films/afleveringen en muziekalbums met verschillende audioformaten.</summary>
    public static string? Groepsleutel(int categorie, string titel)
    {
        if (categorie == 0) return ReleaseNaam.Lees(titel).Sleutel;
        if (categorie != 1) return null;
        var album = ReleaseNaam.Normaal(MuziekFormaat.Replace(MuziekFormaatTussenHaakjes.Replace(titel, " "), " "));
        return album.Length >= 4 ? "muziek|" + album : null;
    }

    /// <summary>Spots van vóór de groepering (of na een betere lezer) alsnog een groep geven, in blokken.</summary>
    private static void VulGroepen(SqliteConnection c)
    {
        while (true)
        {
            var rijen = new List<(long Id, string? Groep)>();
            using (var sel = c.CreateCommand())
            {
                sel.CommandText = "SELECT id, messageid, titel, categorie FROM spots WHERE groep IS NULL AND categorie IN (0,1) LIMIT 5000";
                using var r = sel.ExecuteReader();
                while (r.Read()) rijen.Add((r.GetInt64(0), Groepsleutel(r.GetInt32(3), r.GetString(2)) ?? "spot|" + r.GetString(1)));
            }
            if (rijen.Count == 0) return;
            using var t = c.BeginTransaction();
            using var upd = c.CreateCommand();
            upd.Transaction = t;
            upd.CommandText = "UPDATE spots SET groep = $g WHERE id = $i";
            var g = upd.Parameters.Add("$g", SqliteType.Text);
            var i = upd.Parameters.Add("$i", SqliteType.Integer);
            foreach (var (id, groep) in rijen) { g.Value = groep; i.Value = id; upd.ExecuteNonQuery(); }
            t.Commit();
        }
    }

    private SqliteConnection Open()
    {
        var c = new SqliteConnection(verbinding);
        c.Open();
        return c;
    }

    public int AantalSpots(){using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="SELECT COUNT(*) FROM spots";return Convert.ToInt32(cmd.ExecuteScalar());}
    /// <summary>Koppelt een nieuw beeldspot aan een bestaande, door Meilisearch gevonden releasegroep.</summary>
    public async Task<bool> StelGroepAsync(string messageId, string groep, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(messageId) || string.IsNullOrWhiteSpace(groep) || groep.Length > 300) return false;
        await schrijven.WaitAsync(ct).ConfigureAwait(false);
        try { using var c=Open(); using var cmd=c.CreateCommand(); cmd.CommandText="UPDATE spots SET groep=$g WHERE messageid=$m AND categorie IN (0,1)"; cmd.Parameters.AddWithValue("$g",groep); cmd.Parameters.AddWithValue("$m",messageId); return cmd.ExecuteNonQuery()>0; }
        finally { schrijven.Release(); }
    }
    /// <summary>Verwijdert verlopen spots in kleine transacties en meldt verwijderde IDs aan gekoppelde zoekindexen.</summary>
    public async Task<int> VerwijderOuderDanAsync(DateTimeOffset grens, CancellationToken ct = default)
    {
        var verwijderd = 0;
        while (true)
        {
            await schrijven.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                using var c=Open(); using var tx=c.BeginTransaction(); using var sel=c.CreateCommand(); sel.Transaction=tx;
                sel.CommandText="SELECT messageid FROM spots WHERE datum<$d LIMIT 1000"; sel.Parameters.AddWithValue("$d",grens.ToUnixTimeSeconds());
                var ids=new List<string>(); using(var r=sel.ExecuteReader()) while(r.Read()) ids.Add(r.GetString(0));
                if(ids.Count==0) { tx.Commit(); return verwijderd; }
                using var del=c.CreateCommand(); del.Transaction=tx; var names=ids.Select((_,n)=>"$i"+n).ToArray(); del.CommandText=$"DELETE FROM spots WHERE messageid IN ({string.Join(',',names)})";
                for(var n=0;n<ids.Count;n++) del.Parameters.AddWithValue(names[n],ids[n]);
                var aantal=del.ExecuteNonQuery(); tx.Commit(); verwijderd+=aantal;
                SpotsGewijzigd?.Invoke([],ids);
            }
            finally { schrijven.Release(); }
        }
    }
    /// <summary>Leest een indexeerbatch vanaf de interne SQLite-id; dit houdt een volledige herindexering stabiel en begrensd in geheugen.</summary>
    public IReadOnlyList<(long Id, SpotRij Spot)> IndexeerBatch(long naId, int aantal = 2000)
    {
        using var c=Open(); using var cmd=c.CreateCommand(); cmd.CommandText="SELECT id,messageid,titel,tag,poster,categorie,subcats,grootte,datum,spotterid,groep FROM spots WHERE id>$i ORDER BY id LIMIT $n";
        cmd.Parameters.AddWithValue("$i",naId); cmd.Parameters.AddWithValue("$n",Math.Clamp(aantal,1,5000)); using var r=cmd.ExecuteReader(); var uit=new List<(long,SpotRij)>();
        while(r.Read()) uit.Add((r.GetInt64(0),new SpotRij(r.GetString(1),r.GetString(2),r.GetString(3),r.GetString(4),r.GetInt32(5),r.GetString(6).Split('|',StringSplitOptions.RemoveEmptyEntries),r.GetInt64(7),DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(8)),r.IsDBNull(9)?null:r.GetString(9),Groep:r.IsDBNull(10)?null:r.GetString(10))));
        return uit;
    }
    public void WisSpots()
    {
        schrijven.Wait();
        try{using var c=Open();using var tx=c.BeginTransaction();foreach(var tabel in new[]{"spots","sync","reacties","details","ruwe_artikelen","verborgen","nzbspot"})Voer(c,$"DELETE FROM {tabel}",tx);tx.Commit();}
        finally{schrijven.Release();}
    }

    private static void Voer(SqliteConnection c, string sql, SqliteTransaction? t = null)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        cmd.Transaction = t;
        cmd.ExecuteNonQuery();
    }

    /// <summary>Oudste opgehaalde artikelnummer van een groep (2.8: terug-ophalen); null = onbekend (oude database).</summary>
    public long? Eerste(string groep)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT eerste FROM sync WHERE groep = $g";
        cmd.Parameters.AddWithValue("$g", groep);
        return cmd.ExecuteScalar() is long l ? l : null;
    }

    public Task ZetEersteAsync(string groep, long eerste, CancellationToken ct = default) =>
        SchrijfAsync("INSERT INTO sync (groep, laatste, eerste) VALUES ($a, 0, $b) ON CONFLICT(groep) DO UPDATE SET eerste = excluded.eerste", ct, groep, eerste);

    /// <summary>Datum van de oudste spot (om bij een oude database het begin te schatten).</summary>
    public DateTimeOffset? OudsteDatum()
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT MIN(datum) FROM spots";
        return cmd.ExecuteScalar() is long l ? DateTimeOffset.FromUnixTimeSeconds(l) : null;
    }

    /// <summary>Laatst verwerkte artikelnummer van een groep (0 = nog nooit).</summary>
    public long Laatste(string groep)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT laatste FROM sync WHERE groep = $g";
        cmd.Parameters.AddWithValue("$g", groep);
        return cmd.ExecuteScalar() is long l ? l : 0;
    }

    /// <summary>Voegt spots toe (dubbele message-id's genegeerd), verwerkt verwijderverzoeken en zet het laatste nummer.</summary>
    /// <returns>Aantal nieuwe spots.</returns>
    public async Task<int> BewaarAsync(string groep, long laatste, IReadOnlyList<SpotKop> spots, IReadOnlyList<(string MessageId, string SpotterId)> verwijder, CancellationToken ct = default)
    {
        await schrijven.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            using var c = Open();
            using var t = c.BeginTransaction();
            var nieuw = 0;
            var verwijderd = new List<string>();
            using (var ins = c.CreateCommand())
            {
                ins.Transaction = t;
                ins.CommandText = """
                    INSERT OR IGNORE INTO spots (messageid, titel, tag, poster, categorie, subcats, grootte, datum, spotterid, groep)
                    VALUES ($m, $t, $g, $p, $c, $s, $z, $d, $i, $k)
                    """;
                var p = new[] { "$m", "$t", "$g", "$p", "$c", "$s", "$z", "$d", "$i", "$k" }.Select(n => ins.Parameters.Add(n, SqliteType.Text)).ToArray();
                foreach (var s in spots)
                {
                    p[0].Value = s.MessageId; p[1].Value = s.Titel; p[2].Value = s.Tag; p[3].Value = s.Poster; p[4].Value = s.Categorie;
                    p[5].Value = "|" + string.Join('|', s.SubCats) + "|"; p[6].Value = s.Grootte; p[7].Value = s.Datum.ToUnixTimeSeconds();
                    p[8].Value = (object?)s.SpotterId ?? DBNull.Value;
                    p[9].Value = (object?)Groepsleutel(s.Categorie, s.Titel) ?? DBNull.Value;
                    nieuw += ins.ExecuteNonQuery();
                }
            }
            using (var del = c.CreateCommand())
            {
                del.Transaction = t;
                del.CommandText = "DELETE FROM spots WHERE messageid = $m AND spotterid = $i";      // alleen eigen spots
                var m = del.Parameters.Add("$m", SqliteType.Text);
                var i = del.Parameters.Add("$i", SqliteType.Text);
                foreach (var (mid, sid) in verwijder) { m.Value = mid; i.Value = sid; if(del.ExecuteNonQuery()>0) verwijderd.Add(mid); }
            }
            using (var s = c.CreateCommand())
            {
                s.Transaction = t;
                s.CommandText = "INSERT INTO sync (groep, laatste) VALUES ($g, $l) ON CONFLICT(groep) DO UPDATE SET laatste = MAX(laatste, excluded.laatste)";
                s.Parameters.AddWithValue("$g", groep);
                s.Parameters.AddWithValue("$l", laatste);
                s.ExecuteNonQuery();
            }
            t.Commit();
            if (spots.Count > 0 || verwijderd.Count > 0) SpotsGewijzigd?.Invoke(spots, verwijderd);
            return nieuw;
        }
        finally { schrijven.Release(); }
    }

    /// <summary>Reactiekoppen bewaren (tekst komt later) en het laatste nummer van de reactiegroep zetten.</summary>
    public async Task<int> BewaarReactiesAsync(string groep, long laatste, IReadOnlyList<(Reactie Reactie, string Spot)> reacties, CancellationToken ct = default)
    {
        await schrijven.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            using var c = Open();
            using var t = c.BeginTransaction();
            var nieuw = 0;
            using (var ins = c.CreateCommand())
            {
                ins.Transaction = t;
                ins.CommandText = "INSERT OR IGNORE INTO reacties (messageid, spot, poster, datum, waardering) VALUES ($m, $s, $p, $d, $w)";
                var p = new[] { "$m", "$s", "$p", "$d", "$w" }.Select(n => ins.Parameters.Add(n, SqliteType.Text)).ToArray();
                foreach (var (r, spot) in reacties)
                {
                    p[0].Value = r.MessageId; p[1].Value = spot; p[2].Value = r.Poster; p[3].Value = r.Datum.ToUnixTimeSeconds(); p[4].Value = r.Waardering;
                    nieuw += ins.ExecuteNonQuery();
                }
            }
            using (var s = c.CreateCommand())
            {
                s.Transaction = t;
                s.CommandText = "INSERT INTO sync (groep, laatste) VALUES ($g, $l) ON CONFLICT(groep) DO UPDATE SET laatste = MAX(laatste, excluded.laatste)";
                s.Parameters.AddWithValue("$g", groep);
                s.Parameters.AddWithValue("$l", laatste);
                s.ExecuteNonQuery();
            }
            t.Commit();
            return nieuw;
        }
        finally { schrijven.Release(); }
    }

    /// <summary>Reacties op een spot, oudste eerst.</summary>
    public List<Reactie> Reacties(string spot)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT messageid, poster, datum, waardering, tekst, geverifieerd, spotterid FROM reacties WHERE spot = $s AND (spotterid IS NULL OR spotterid NOT IN (SELECT spotterid FROM geblokkeerd UNION ALL SELECT spotterid FROM zwartelijst)) ORDER BY datum LIMIT 500";
        cmd.Parameters.AddWithValue("$s", spot.Trim().Trim('<', '>'));
        using var r = cmd.ExecuteReader();
        var uit = new List<Reactie>();
        while (r.Read())
            uit.Add(new Reactie(r.GetString(0), r.GetString(1), DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(2)), r.GetInt32(3),
                r.IsDBNull(4) ? null : r.GetString(4), !r.IsDBNull(5) && r.GetInt32(5) == 1, r.IsDBNull(6) ? null : r.GetString(6)));
        return uit;
    }

    /// <summary>Opgehaalde reactietekst bewaren (lege tekst = niet meer op de server).</summary>
    public async Task ZetReactieAsync(Reactie r, CancellationToken ct = default)
    {
        await schrijven.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            using var c = Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "UPDATE reacties SET tekst = $t, geverifieerd = $v, spotterid = $i WHERE messageid = $m";
            cmd.Parameters.AddWithValue("$t", r.Tekst ?? "");
            cmd.Parameters.AddWithValue("$v", r.Geverifieerd ? 1 : 0);
            cmd.Parameters.AddWithValue("$i", (object?)r.SpotterId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$m", r.MessageId);
            cmd.ExecuteNonQuery();
        }
        finally { schrijven.Release(); }
    }

    /// <summary>Hoogste interne id (om na een ronde de nieuwe spots te vinden).</summary>
    public long MaxId() => Getal("SELECT IFNULL(MAX(id), 0) FROM spots");

    /// <summary>Message-id's van spots met id boven <paramref name="sinds"/>, nieuwste eerst.</summary>
    public List<string> SpotsSinds(long sinds, int max) => Lijst("SELECT messageid FROM spots WHERE id > $a ORDER BY id DESC LIMIT $b", sinds, max);

    /// <summary>Reacties zonder tekst, nieuwste eerst.</summary>
    public List<Reactie> ReactiesZonderTekst(int max)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT messageid, poster, datum, waardering FROM reacties WHERE tekst IS NULL ORDER BY datum DESC LIMIT $m";
        cmd.Parameters.AddWithValue("$m", max);
        using var r = cmd.ExecuteReader();
        var uit = new List<Reactie>();
        while (r.Read()) uit.Add(new Reactie(r.GetString(0), r.GetString(1), DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(2)), r.GetInt32(3), null, false, null));
        return uit;
    }

    /// <summary>Bewaarde volledige spot (JSON), of null.</summary>
    public string? Detail(string messageId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT json FROM details WHERE messageid = $m";
        cmd.Parameters.AddWithValue("$m", messageId.Trim().Trim('<', '>'));
        return cmd.ExecuteScalar() as string;
    }

    public async Task ZetDetailAsync(string messageId, string json, CancellationToken ct = default)
    {
        await schrijven.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            using var c = Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "INSERT OR REPLACE INTO details (messageid, json) VALUES ($m, $j)";
            cmd.Parameters.AddWithValue("$m", messageId.Trim().Trim('<', '>'));
            cmd.Parameters.AddWithValue("$j", json);
            cmd.ExecuteNonQuery();
        }
        finally { schrijven.Release(); }
    }

    public string? RuwArtikel(string messageId)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT tekst FROM ruwe_artikelen WHERE messageid=$m";
        cmd.Parameters.AddWithValue("$m", messageId.Trim().Trim('<', '>'));
        return cmd.ExecuteScalar() as string;
    }

    public async Task ZetRuwArtikelAsync(string messageId, string tekst, CancellationToken ct = default)
    {
        await schrijven.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            using var c = Open(); using var cmd = c.CreateCommand();
            cmd.CommandText = "INSERT OR REPLACE INTO ruwe_artikelen (messageid,tekst) VALUES ($m,$t)";
            cmd.Parameters.AddWithValue("$m", messageId.Trim().Trim('<', '>')); cmd.Parameters.AddWithValue("$t", tekst); cmd.ExecuteNonQuery();
        }
        finally { schrijven.Release(); }
    }

    private long Getal(string sql)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        return Convert.ToInt64(cmd.ExecuteScalar());
    }

    private List<string> Lijst(string sql, long a, long b)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("$a", a);
        cmd.Parameters.AddWithValue("$b", b);
        using var r = cmd.ExecuteReader();
        var uit = new List<string>();
        while (r.Read()) uit.Add(r.GetString(0));
        return uit;
    }

    /// <summary>Spotter blokkeren: zijn spots en reacties verdwijnen uit zoeken en lijsten (niet uit de database).</summary>
    public Task BlokkeerAsync(string spotterId, string? poster, string? reden, CancellationToken ct = default) =>
        SchrijfAsync("INSERT OR REPLACE INTO geblokkeerd (spotterid, poster, reden, sinds) VALUES ($a, $b, $c, $d)",
            ct, spotterId, poster, reden, DateTimeOffset.UtcNow.ToUnixTimeSeconds());

    /// <summary>Blokkade opheffen; false = stond niet geblokkeerd.</summary>
    public async Task<bool> DeblokkeerAsync(string spotterId, CancellationToken ct = default) =>
        await SchrijfAsync("DELETE FROM geblokkeerd WHERE spotterid = $a", ct, spotterId).ConfigureAwait(false) > 0;

    public List<Blokkade> Blokkades()
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT spotterid, poster, reden, sinds FROM geblokkeerd ORDER BY sinds DESC";
        using var r = cmd.ExecuteReader();
        var uit = new List<Blokkade>();
        while (r.Read())
            uit.Add(new Blokkade(r.GetString(0), r.IsDBNull(1) ? null : r.GetString(1), r.IsDBNull(2) ? null : r.GetString(2),
                DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(3))));
        return uit;
    }

    /// <summary>Spot verbergen (bijv. NZB met een .exe); blijft in de database zodat een nieuwe sync hem niet terugzet.</summary>
    public Task VerbergAsync(string messageId, string reden, CancellationToken ct = default) =>
        SchrijfAsync("INSERT OR REPLACE INTO verborgen (messageid, reden) VALUES ($a, $b)", ct, messageId.Trim().Trim('<', '>'), reden);

    private const string GoedeReactie = "(r.spotterid IS NULL OR r.spotterid NOT IN (SELECT spotterid FROM geblokkeerd UNION ALL SELECT spotterid FROM zwartelijst))";

    /// <summary>Onthoud uit welke spot een opgeslagen NZB komt (voor wachtwoorden uit beschrijving en reacties).</summary>
    public Task ZetNzbSpotAsync(string nzbId, string messageId, CancellationToken ct = default) =>
        SchrijfAsync("INSERT OR REPLACE INTO nzbspot (nzbid, messageid) VALUES ($a, $b)", ct, nzbId, messageId.Trim().Trim('<', '>'));

    /// <summary>Groep (film/aflevering) van een spot; null = onbekend of niet gegroepeerd.</summary>
    public string? GroepVan(string messageId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT groep FROM spots WHERE messageid = $a";
        cmd.Parameters.AddWithValue("$a", messageId.Trim().Trim('<', '>'));
        return cmd.ExecuteScalar() as string;
    }

    /// <summary>Titel en categorie van een spot (voor TMDB, 2.5); null = onbekend.</summary>
    public (string Titel, int Categorie)? TitelVan(string messageId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT titel, categorie FROM spots WHERE messageid = $a";
        cmd.Parameters.AddWithValue("$a", messageId.Trim().Trim('<', '>'));
        using var r = cmd.ExecuteReader();
        return r.Read() ? (r.GetString(0), r.GetInt32(1)) : null;
    }

    /// <summary>Afzender en categorie van de spot waar deze NZB uit komt (voor het wachtwoordboek); null = geen spot.</summary>
    public (string Afzender, int Categorie)? Herkomst(string nzbId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT s.poster, s.categorie FROM nzbspot n JOIN spots s ON s.messageid = n.messageid WHERE n.nzbid = $a";
        cmd.Parameters.AddWithValue("$a", nzbId);
        using var r = cmd.ExecuteReader();
        return r.Read() ? (r.GetString(0), r.GetInt32(1)) : null;
    }

    public string? SpotVanNzb(string nzbId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT messageid FROM nzbspot WHERE nzbid = $a";
        cmd.Parameters.AddWithValue("$a", nzbId);
        return cmd.ExecuteScalar() as string;
    }

    private static readonly string[] Uitvoerbaar = [".exe", ".scr", ".msi", ".bat", ".cmd", ".com", ".pif", ".vbs", ".js", ".lnk", ".ps1"];

    /// <summary>Zit er een programma tussen de bestanden? Zulke "films" zijn vrijwel altijd malware.</summary>
    public static bool HeeftUitvoerbaar(IEnumerable<string> bestandsnamen) =>
        bestandsnamen.Any(n => Uitvoerbaar.Any(e => n.EndsWith(e, StringComparison.OrdinalIgnoreCase)));

    /// <summary>Vervangt de centrale blacklist in één keer (leeg = wissen).</summary>
    public async Task ZetZwartelijstAsync(IReadOnlyCollection<string> ids, string bron, CancellationToken ct = default)
    {
        await schrijven.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            using var c = Open();
            using var tx = c.BeginTransaction();
            using var cmd = c.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "DELETE FROM zwartelijst; DELETE FROM zwartelijst_info;";
            cmd.ExecuteNonQuery();
            cmd.CommandText = "INSERT OR IGNORE INTO zwartelijst (spotterid) VALUES ($a)";
            var p = cmd.Parameters.Add("$a", Microsoft.Data.Sqlite.SqliteType.Text);
            foreach (var id in ids) { p.Value = id; cmd.ExecuteNonQuery(); }
            if (bron.Length > 0)
            {
                cmd.CommandText = "INSERT INTO zwartelijst_info (id, bron, bijgewerkt) VALUES (1, $a, $b)";
                p.Value = bron;
                cmd.Parameters.AddWithValue("$b", DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                cmd.ExecuteNonQuery();
            }
            tx.Commit();
        }
        finally { schrijven.Release(); }
    }

    /// <summary>Aantal ids op de centrale blacklist, en van welke bron en wanneer.</summary>
    public (int Aantal, string? Bron, DateTimeOffset? Bijgewerkt) Zwartelijst()
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT (SELECT COUNT(*) FROM zwartelijst), (SELECT bron FROM zwartelijst_info), (SELECT bijgewerkt FROM zwartelijst_info)";
        using var r = cmd.ExecuteReader();
        r.Read();
        return (r.GetInt32(0), r.IsDBNull(1) ? null : r.GetString(1), r.IsDBNull(2) ? null : DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(2)));
    }

    /// <summary>Spot op de eigen lijst zetten of eraf halen (watchlist). Nogmaals bewaren houdt de eerste datum.</summary>
    public async Task ZetBewaardAsync(string messageId, bool bewaard, CancellationToken ct = default) =>
        await SchrijfAsync(bewaard ? "INSERT OR IGNORE INTO bewaard (messageid, sinds) VALUES ($a, $b)" : "DELETE FROM bewaard WHERE messageid = $a",
            ct, bewaard ? [messageId, DateTimeOffset.UtcNow.ToUnixTimeSeconds()] : [messageId]).ConfigureAwait(false);

    /// <summary>Message-ids op de eigen lijst, laatst bewaarde eerst.</summary>
    public List<string> Bewaard()
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT messageid FROM bewaard ORDER BY sinds DESC, rowid DESC";
        using var r = cmd.ExecuteReader();
        var ids = new List<string>();
        while (r.Read()) ids.Add(r.GetString(0));
        return ids;
    }

    private async Task<int> SchrijfAsync(string sql, CancellationToken ct, params object?[] waarden)
    {
        await schrijven.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            using var c = Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = sql;
            for (var i = 0; i < waarden.Length; i++) cmd.Parameters.AddWithValue("$" + (char)('a' + i), waarden[i] ?? DBNull.Value);
            return cmd.ExecuteNonQuery();
        }
        finally { schrijven.Release(); }
    }

    public int Aantal()
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM spots";
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    /// <summary>Totaal aantal zichtbare spots en unieke groepen in de subcategorie series.</summary>
    public SerieAantallen SerieAantallen()
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            SELECT COUNT(DISTINCT COALESCE(groep, messageid)), COUNT(*) FROM spots
            WHERE categorie = 0 AND subcats LIKE '%|z1|%'
              AND (spotterid IS NULL OR spotterid NOT IN (SELECT spotterid FROM geblokkeerd UNION ALL SELECT spotterid FROM zwartelijst))
              AND messageid NOT IN (SELECT messageid FROM verborgen);
            """;
        using var r = cmd.ExecuteReader();
        r.Read();
        return new SerieAantallen(r.GetInt32(0), r.GetInt32(1));
    }

    /// <summary>Tellingen voor het menu en de bovenbalk; geblokkeerde en verborgen spots tellen niet mee.</summary>
    public SpotAantallen Aantallen(DateTimeOffset sinds, DateTimeOffset spottersSinds, int topSpotters = 3)
    {
        const string zichtbaar = "(spotterid IS NULL OR spotterid NOT IN (SELECT spotterid FROM geblokkeerd UNION ALL SELECT spotterid FROM zwartelijst)) AND messageid NOT IN (SELECT messageid FROM verborgen)";
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = $"""
            SELECT COALESCE(SUM(categorie = 0 AND subcats LIKE '%|z0|%'), 0), COALESCE(SUM(categorie = 0 AND subcats LIKE '%|z1|%'), 0),
                   COALESCE(SUM(categorie = 0 AND subcats LIKE '%|z2|%'), 0), COALESCE(SUM(categorie = 0 AND subcats LIKE '%|z3|%'), 0),
                   COALESCE(SUM(categorie = 1), 0), COALESCE(SUM(categorie = 2), 0), COALESCE(SUM(categorie = 3), 0)
            FROM spots WHERE datum >= $a AND {zichtbaar};
            SELECT poster, COUNT(*) FROM spots WHERE datum >= $b AND {zichtbaar} GROUP BY poster ORDER BY COUNT(*) DESC, poster LIMIT $n;
            """;
        cmd.Parameters.AddWithValue("$a", sinds.ToUnixTimeSeconds());
        cmd.Parameters.AddWithValue("$b", spottersSinds.ToUnixTimeSeconds());
        cmd.Parameters.AddWithValue("$n", Math.Clamp(topSpotters, 0, 20));
        using var r = cmd.ExecuteReader();
        r.Read();
        var n = Enumerable.Range(0, 7).Select(r.GetInt32).ToArray();
        r.NextResult();
        var spotters = new List<SpotterAantal>();
        while (r.Read()) spotters.Add(new SpotterAantal(r.GetString(0), r.GetInt32(1)));
        return new SpotAantallen(n[0], n[1], n[2], n[3], n[4], n[5], n[6], spotters);
    }

    /// <summary>Zoeken: tekst via FTS5 (woorden, prefix met *), filters op categorie/subcategorie/afzender; nieuwste eerst.</summary>
    public SpotLijst Zoek(SpotZoekVraag v)
    {
        var waar = new List<string>();
        using var c = Open();
        using var cmd = c.CreateCommand();
        var fts = ZoekUitdrukking(v.Tekst, v.Veld, v.Jaar);
        if (fts is not null) { waar.Add("s.id IN (SELECT rowid FROM spots_fts WHERE spots_fts MATCH $q)"); cmd.Parameters.AddWithValue("$q", fts); }
        if (v.Categorie is { } cat) { waar.Add("s.categorie = $c"); cmd.Parameters.AddWithValue("$c", cat); }
        if (v.Sinds is { } sinds) { waar.Add("s.datum >= $sinds"); cmd.Parameters.AddWithValue("$sinds", sinds.ToUnixTimeSeconds()); }
        if (v.MinimumCijfer is { } minimum && double.IsFinite(minimum) && minimum is >= 0 and <= 10)
        { waar.Add($"COALESCE((SELECT AVG(r.waardering) FROM reacties r WHERE r.spot=s.messageid AND r.waardering BETWEEN 1 AND 10 AND {GoedeReactie}),0) >= $minScore");cmd.Parameters.AddWithValue("$minScore",minimum); }
        if (!string.IsNullOrWhiteSpace(v.Poster)) { waar.Add("s.poster = $p"); cmd.Parameters.AddWithValue("$p", v.Poster); }
        if (!string.IsNullOrWhiteSpace(v.Beginletter))
        {
            var letter = v.Beginletter.Trim().ToUpperInvariant();
            if (letter.Length != 1 || !(letter[0] is >= 'A' and <= 'Z' or >= '0' and <= '9' or '#')) waar.Add("0");
            else if (letter == "#") waar.Add("UPPER(substr(s.titel, 1, 1)) NOT BETWEEN 'A' AND 'Z'");
            else { waar.Add("UPPER(substr(s.titel, 1, 1)) = $letter"); cmd.Parameters.AddWithValue("$letter", letter); }
        }
        if (v.SpotterIds is { } spotterIds)
        {
            var geldig = spotterIds.Where(id => id.Length is > 0 and <= 64 && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')).Distinct(StringComparer.Ordinal).Take(100).ToArray();
            if (geldig.Length == 0) waar.Add("0");
            else
            {
                var parameters = new List<string>(geldig.Length);
                for (var n = 0; n < geldig.Length; n++) { var naam = "$spotter" + n; parameters.Add(naam); cmd.Parameters.AddWithValue(naam, geldig[n]); }
                waar.Add($"s.spotterid IN ({string.Join(',', parameters)})");
            }
        }
        var i = 0;
        foreach (var groep in v.SubCats ?? [])
        {
            var opties = groep.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(sub => sub.Length is >= 2 and <= 4 && "abcdz".Contains(sub[0]) && sub.Skip(1).All(char.IsAsciiDigit))
                .Distinct(StringComparer.Ordinal).ToArray();
            if (opties.Length == 0) continue;
            var voorwaarden = new List<string>(opties.Length);
            foreach (var sub in opties)
            {
                voorwaarden.Add($"s.subcats LIKE $s{i}");
                cmd.Parameters.AddWithValue($"$s{i++}", $"%|{sub}|%");
            }
            waar.Add("(" + string.Join(" OR ", voorwaarden) + ")");
        }
        if (!string.IsNullOrWhiteSpace(v.Groep)) { waar.Add("s.groep = $k"); cmd.Parameters.AddWithValue("$k", v.Groep); }
        if (v.BewaardeIds is { } ids)
        {
            if (ids.Count == 0) waar.Add("0");
            else
            {
                var parameters = new List<string>(ids.Count);
                for (var n = 0; n < ids.Count; n++) { var naam = "$b" + n; parameters.Add(naam); cmd.Parameters.AddWithValue(naam, ids[n]); }
                waar.Add($"s.messageid IN ({string.Join(',', parameters)})");
            }
        }
        else if (v.Bewaard) waar.Add("s.messageid IN (SELECT messageid FROM bewaard)");
        if (v.ZoekIds is { } zoekIds)
        {
            if (zoekIds.Count == 0) waar.Add("0");
            else
            {
                var parameters = new List<string>(zoekIds.Count);
                for (var n = 0; n < zoekIds.Count; n++) { var naam = "$z" + n; parameters.Add(naam); cmd.Parameters.AddWithValue(naam, zoekIds[n]); }
                waar.Add($"s.messageid IN ({string.Join(',', parameters)})");
            }
        }
        waar.Add("(s.spotterid IS NULL OR s.spotterid NOT IN (SELECT spotterid FROM geblokkeerd UNION ALL SELECT spotterid FROM zwartelijst))");
        waar.Add("s.messageid NOT IN (SELECT messageid FROM verborgen)");
        var filter = "WHERE " + string.Join(" AND ", waar);
        var per = Math.Clamp(v.PerPagina, 1, 200);
        var pagina = Math.Max(1, v.Pagina);
        // Gegroepeerd: per film/aflevering alleen de nieuwste versie, met het aantal versies (5.5).
        // Snel bij 100k+ spots: geen venster over alles, maar langs de datum-index lopen en alleen rijen houden waarvan
        // geen nieuwere versie (die ook door het filter komt) bestaat. Versies alleen tellen voor de rijen op de pagina.
        var filterX = filter.Replace("s.", "x.");
        var lijstje = !v.Gegroepeerd ? $"WITH k AS (SELECT s.*, 1 AS versies FROM spots s {filter})" : $"""
            WITH k AS (SELECT s.*, CASE WHEN s.groep IS NULL THEN 1 ELSE (SELECT COUNT(*) FROM spots x INDEXED BY spots_groep {filterX} AND x.groep = s.groep) END AS versies
                       FROM spots s {filter} AND (s.groep IS NULL OR NOT EXISTS (SELECT 1 FROM spots x INDEXED BY spots_groep {filterX} AND x.groep = s.groep
                         AND (x.datum > s.datum OR (x.datum = s.datum AND x.id > s.id)))))
            """;
        var telling = v.Gegroepeerd
            ? $"SELECT COUNT(*) FROM (SELECT DISTINCT COALESCE(s.groep, s.id) FROM spots s {filter});"
            : $"SELECT COUNT(*) FROM spots s {filter};";
        var alleenEerste = "";
        cmd.CommandText = $"""
            {telling}
            {lijstje}
            SELECT s.messageid, s.titel, s.tag, s.poster, s.categorie, s.subcats, s.grootte, s.datum, s.spotterid,
              (SELECT COUNT(*) FROM reacties r WHERE r.spot = s.messageid AND {GoedeReactie}),
              (SELECT AVG(r.waardering) FROM reacties r WHERE r.spot = s.messageid AND r.waardering BETWEEN 1 AND 10 AND {GoedeReactie}),
              s.groep, s.versies
            FROM k s {alleenEerste}
            ORDER BY {Volgorde(v.Sorteer, v.Oplopend)} LIMIT {per} OFFSET {(pagina - 1) * per};
            """;
        using var r = cmd.ExecuteReader();
        r.Read();
        var totaal = r.GetInt32(0);
        r.NextResult();
        var lijst = new List<SpotRij>();
        while (r.Read())
            lijst.Add(new SpotRij(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetInt32(4),
                r.GetString(5).Split('|', StringSplitOptions.RemoveEmptyEntries), r.GetInt64(6),
                DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(7)), r.IsDBNull(8) ? null : r.GetString(8),
                r.GetInt32(9), r.IsDBNull(10) ? null : Math.Round(r.GetDouble(10), 1), r.IsDBNull(11) ? null : r.GetString(11), r.GetInt32(12)));
        return new SpotLijst(totaal, lijst);
    }

    /// <summary>Tekst (in alles, alleen titel of alleen spotter) en/of jaar ("2010" of "2005-2010", in de titel).</summary>
    internal static string? ZoekUitdrukking(string? tekst, string? veld, string? jaar)
    {
        var delen = new List<string>();
        if (FtsVraag(tekst) is { } t)
            delen.Add(veld switch { "titel" => $"titel : ({t})", "spotter" => $"poster : ({t})", _ => $"({t})" });
        var j = (jaar ?? "").Split('-', StringSplitOptions.TrimEntries);
        if (j.Length is 1 or 2 && int.TryParse(j[0], out var van) && int.TryParse(j[^1], out var tot) && van is >= 1900 and <= 2100 && tot >= van && tot - van <= 50)
            delen.Add("titel : (" + string.Join(" OR ", Enumerable.Range(van, tot - van + 1).Select(x => $"\"{x}\"")) + ")");
        return delen.Count == 0 ? null : string.Join(" AND ", delen);
    }

    /// <summary>Alleen vaste uitdrukkingen (nooit invoer van de gebruiker in de SQL). Standaard: nieuwste eerst.</summary>
    private static string Volgorde(string? sorteer, bool? oplopend)
    {
        var (kolom, standaardOplopend) = sorteer switch
        {
            "titel" => ("s.titel COLLATE NOCASE", true),
            "afzender" => ("s.poster COLLATE NOCASE", true),
            "grootte" => ("s.grootte", false),
            "score" => ($"(SELECT AVG(r.waardering) FROM reacties r WHERE r.spot = s.messageid AND r.waardering BETWEEN 1 AND 10 AND {GoedeReactie})", false),
            _ => ("s.datum", false),
        };
        var richting = (oplopend ?? standaardOplopend) ? "ASC" : "DESC";
        return $"{kolom} {richting} NULLS LAST, s.datum DESC, s.id DESC";
    }

    /// <summary>Gebruikerstekst → veilige FTS5-vraag: elk woord als "woord"* (prefix), alle woorden moeten voorkomen.</summary>
    internal static string? FtsVraag(string? tekst)
    {
        if (string.IsNullOrWhiteSpace(tekst)) return null;
        // Zelfde splitsing als de unicode61-tokenizer: alles behalve letters/cijfers scheidt woorden ("Spider-Man" = spider man).
        var woorden = new string(tekst.Select(ch => char.IsLetterOrDigit(ch) ? ch : ' ').ToArray())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(10).Select(w => $"\"{w}\"*");
        var q = string.Join(' ', woorden);
        return q.Length == 0 ? null : q;
    }

    /// <summary>Sluit de gepoolde verbindingen (anders blijft spots.db op Windows vergrendeld).</summary>
    public void Dispose()
    {
        using (var c = new SqliteConnection(verbinding)) SqliteConnection.ClearPool(c);
        schrijven.Dispose();
    }
}
