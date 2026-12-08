using Microsoft.Data.Sqlite;
using System.Text.Json.Serialization;

namespace NZBstreamer.Plugins.Wensenlijst;

public sealed record Wens(long Id, [property: JsonIgnore] long? TmdbId, string Titel, int? Jaar, string Soort, string? Poster,
    [property: JsonIgnore] string? Omschrijving, [property: JsonIgnore] string? Resolutie, [property: JsonIgnore] string? Taal,
    [property: JsonIgnore] bool Gevonden, [property: JsonIgnore] string? SpotId, [property: JsonIgnore] DateTimeOffset Aangemaakt,
    [property: JsonIgnore] long GebruikerId = 0)
{
    public int? MinResolutie => int.TryParse(new string((Resolutie ?? "").TakeWhile(char.IsDigit).ToArray()), out var n) ? n : null;
    public string Status => Gevonden ? "gevonden" : "gezocht";
    public string? Spot => SpotId;
    public DateTimeOffset Toegevoegd => Aangemaakt;
}
public sealed record WensAanmaken(long? TmdbId, string Titel, int? Jaar, string Soort, string? Poster = null,
    string? Omschrijving = null, string? Resolutie = null, string? Taal = null);
public sealed record ZoekTreffer(long TmdbId, string Soort, string Titel, int? Jaar, string? Poster, string Omschrijving,
    string? ReleaseDatum, long? WensId, string? Spot);
public sealed record ZoekAntwoord(IReadOnlyList<ZoekTreffer> Treffers);
public sealed record PluginMeldingAanmaken(long GebruikerId, string Soort, string Titel, string Tekst,
    string? Link, string Ernst, string? Poster, string? Oorzaak);
public sealed record PluginMelding(string Melding);

public static class WensMatch
{
    public static bool Past(Wens wens, string releasetitel)
    {
        var info = NZBstreamer.Core.Spotnet.ReleaseNaam.Lees(releasetitel);
        if (wens.Soort == "serie" && info.Seizoen is null || wens.Soort == "film" && info.Seizoen is not null) return false;
        if (Normaal(info.Titel) != Normaal(wens.Titel) || wens.Soort == "film" && wens.Jaar is { } jaar && info.Jaar != jaar) return false;
        if (wens.Resolutie is { Length: > 0 } minimum &&
            (!int.TryParse(new string(minimum.TakeWhile(char.IsDigit).ToArray()), out var min) ||
             !int.TryParse(new string((info.Resolutie ?? "").TakeWhile(char.IsDigit).ToArray()), out var actueel) || actueel < min)) return false;
        return wens.Taal is null || Normaal(releasetitel).Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(Normaal(wens.Taal), StringComparer.Ordinal);
    }

    public static bool Past(string releasetitel, string soort, string titel, int? jaar)
    {
        var info=NZBstreamer.Core.Spotnet.ReleaseNaam.Lees(releasetitel);
        if (soort=="serie" && info.Seizoen is null || soort=="film" && info.Seizoen is not null)return false;
        return Normaal(info.Titel)==Normaal(titel) && (soort=="serie" || jaar is null || info.Jaar==jaar);
    }

    private static string Normaal(string s)
    {
        var b=new System.Text.StringBuilder();
        foreach(var c in s.ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD))
            if(System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.NonSpacingMark) continue;
            else if(char.IsLetterOrDigit(c)) b.Append(c); else if(b.Length>0&&b[^1]!=' ') b.Append(' ');
        return b.ToString().Trim();
    }
}

public sealed class WensenOpslag
{
    private readonly string connectie;
    public WensenOpslag(string map)
    {
        Directory.CreateDirectory(map);
        connectie = new SqliteConnectionStringBuilder { DataSource = Path.Combine(map, "wensen.db"), Pooling = false }.ToString();
        using var c=Open(); using var cmd=c.CreateCommand(); cmd.CommandText="""
            PRAGMA journal_mode=WAL;
            CREATE TABLE IF NOT EXISTS wensen(id INTEGER PRIMARY KEY AUTOINCREMENT, gebruiker_id INTEGER NOT NULL,
              tmdb_id INTEGER, titel TEXT NOT NULL, jaar INTEGER, soort TEXT NOT NULL, poster TEXT, omschrijving TEXT,
              resolutie TEXT, taal TEXT, gevonden INTEGER NOT NULL DEFAULT 0, spot_id TEXT, aangemaakt INTEGER NOT NULL);
            CREATE UNIQUE INDEX IF NOT EXISTS wensen_tmdb ON wensen(gebruiker_id,tmdb_id,soort) WHERE tmdb_id IS NOT NULL;
            CREATE TABLE IF NOT EXISTS treffers(wens_id INTEGER NOT NULL, spot_id TEXT NOT NULL, PRIMARY KEY(wens_id,spot_id));
            CREATE TABLE IF NOT EXISTS status(sleutel TEXT PRIMARY KEY, waarde TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS serievolgen(wens_id INTEGER PRIMARY KEY, gebruiker_id INTEGER NOT NULL, aan INTEGER NOT NULL DEFAULT 0);
            CREATE TABLE IF NOT EXISTS afleveringen(wens_id INTEGER NOT NULL, seizoen INTEGER NOT NULL, aflevering INTEGER NOT NULL, spot_id TEXT NOT NULL, titel TEXT NOT NULL, melding_id INTEGER, PRIMARY KEY(wens_id,seizoen,aflevering));
            CREATE TABLE IF NOT EXISTS automatisch(gebruiker_id INTEGER PRIMARY KEY, aan INTEGER NOT NULL DEFAULT 0, minimum_resolutie INTEGER);
            CREATE TABLE IF NOT EXISTS upgrades(taak_id TEXT PRIMARY KEY, gebruiker_id INTEGER NOT NULL, wens_id INTEGER NOT NULL, vorige_spot TEXT NOT NULL, nieuwe_spot TEXT NOT NULL, nzb_id TEXT NOT NULL, fase TEXT NOT NULL, procent INTEGER NOT NULL DEFAULT 0, melding TEXT);
            CREATE UNIQUE INDEX IF NOT EXISTS upgrades_actief ON upgrades(wens_id) WHERE fase IN ('wachten','downloaden');
            """; cmd.ExecuteNonQuery();
    }
    private SqliteConnection Open(){var c=new SqliteConnection(connectie);c.Open();return c;}
    public List<Wens> Lijst(long uid)
    { using var c=Open(); using var cmd=c.CreateCommand(); cmd.CommandText="SELECT id,tmdb_id,titel,jaar,soort,poster,omschrijving,resolutie,taal,gevonden,spot_id,aangemaakt,gebruiker_id FROM wensen WHERE gebruiker_id=$u ORDER BY aangemaakt DESC,id DESC";cmd.Parameters.AddWithValue("$u",uid);using var r=cmd.ExecuteReader();var l=new List<Wens>();while(r.Read())l.Add(Lees(r));return l; }
    private static Wens Lees(SqliteDataReader r)=>new(r.GetInt64(0),r.IsDBNull(1)?null:r.GetInt64(1),r.GetString(2),r.IsDBNull(3)?null:r.GetInt32(3),r.GetString(4),r.IsDBNull(5)?null:r.GetString(5),r.IsDBNull(6)?null:r.GetString(6),r.IsDBNull(7)?null:r.GetString(7),r.IsDBNull(8)?null:r.GetString(8),r.GetInt32(9)!=0,r.IsDBNull(10)?null:r.GetString(10),new DateTimeOffset(r.GetInt64(11),TimeSpan.Zero),r.GetInt64(12));
    public Wens? Haal(long uid,long id){using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="SELECT id,tmdb_id,titel,jaar,soort,poster,omschrijving,resolutie,taal,gevonden,spot_id,aangemaakt,gebruiker_id FROM wensen WHERE gebruiker_id=$u AND id=$i";cmd.Parameters.AddWithValue("$u",uid);cmd.Parameters.AddWithValue("$i",id);using var r=cmd.ExecuteReader();return r.Read()?Lees(r):null;}
    public Wens? PerTmdb(long uid,long tmdbId,string soort){using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="SELECT id,tmdb_id,titel,jaar,soort,poster,omschrijving,resolutie,taal,gevonden,spot_id,aangemaakt,gebruiker_id FROM wensen WHERE gebruiker_id=$u AND tmdb_id=$t AND soort=$s";cmd.Parameters.AddWithValue("$u",uid);cmd.Parameters.AddWithValue("$t",tmdbId);cmd.Parameters.AddWithValue("$s",soort);using var r=cmd.ExecuteReader();return r.Read()?Lees(r):null;}
    public bool Bestaat(long uid,WensAanmaken w){using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText=w.TmdbId is { } tmdb?"SELECT 1 FROM wensen WHERE gebruiker_id=$u AND tmdb_id=$t AND soort=$s":"SELECT 1 FROM wensen WHERE gebruiker_id=$u AND tmdb_id IS NULL AND titel=$ti COLLATE NOCASE AND jaar IS $j AND soort=$s";cmd.Parameters.AddWithValue("$u",uid);cmd.Parameters.AddWithValue("$s",w.Soort);if(w.TmdbId is { } id)cmd.Parameters.AddWithValue("$t",id);else{cmd.Parameters.AddWithValue("$ti",w.Titel.Trim());cmd.Parameters.AddWithValue("$j",(object?)w.Jaar??DBNull.Value);}return cmd.ExecuteScalar() is not null;}
    public long VoegToe(long uid,WensAanmaken w)
    {
        if(uid<0||string.IsNullOrWhiteSpace(w.Titel)||w.Titel.Length>250||w.Soort is not("film" or "serie")||w.Jaar is <1880 or >2200||w.TmdbId is <=0||w.Resolutie is {Length:>20}||w.Taal is {Length:>80}) throw new ArgumentException("Wens is ongeldig.");
        using var c=Open();
        if(w.TmdbId is null)
        {
            using var bestaand=c.CreateCommand();bestaand.CommandText="SELECT id FROM wensen WHERE gebruiker_id=$u AND tmdb_id IS NULL AND titel=$ti COLLATE NOCASE AND jaar IS $j AND soort=$s";bestaand.Parameters.AddWithValue("$u",uid);bestaand.Parameters.AddWithValue("$ti",w.Titel.Trim());bestaand.Parameters.AddWithValue("$j",(object?)w.Jaar??DBNull.Value);bestaand.Parameters.AddWithValue("$s",w.Soort);if(bestaand.ExecuteScalar() is { } oud)return Convert.ToInt64(oud);
        }
        using var cmd=c.CreateCommand();cmd.CommandText="INSERT INTO wensen(gebruiker_id,tmdb_id,titel,jaar,soort,poster,omschrijving,resolutie,taal,aangemaakt) VALUES($u,$tm,$ti,$j,$s,$p,$o,$r,$l,$n) ON CONFLICT(gebruiker_id,tmdb_id,soort) WHERE tmdb_id IS NOT NULL DO NOTHING RETURNING id";
        cmd.Parameters.AddWithValue("$u",uid);cmd.Parameters.AddWithValue("$tm",(object?)w.TmdbId??DBNull.Value);cmd.Parameters.AddWithValue("$ti",w.Titel.Trim());cmd.Parameters.AddWithValue("$j",(object?)w.Jaar??DBNull.Value);cmd.Parameters.AddWithValue("$s",w.Soort);cmd.Parameters.AddWithValue("$p",(object?)w.Poster??DBNull.Value);cmd.Parameters.AddWithValue("$o",(object?)w.Omschrijving??DBNull.Value);cmd.Parameters.AddWithValue("$r",(object?)w.Resolutie??DBNull.Value);cmd.Parameters.AddWithValue("$l",(object?)w.Taal??DBNull.Value);cmd.Parameters.AddWithValue("$n",DateTimeOffset.UtcNow.UtcTicks);
        var id=cmd.ExecuteScalar();if(id is not null)return Convert.ToInt64(id);
        using var find=c.CreateCommand();find.CommandText="SELECT id FROM wensen WHERE gebruiker_id=$u AND tmdb_id=$tm AND soort=$s";find.Parameters.AddWithValue("$u",uid);find.Parameters.AddWithValue("$tm",(object?)w.TmdbId??DBNull.Value);find.Parameters.AddWithValue("$s",w.Soort);return Convert.ToInt64(find.ExecuteScalar());
    }
    public bool Verwijder(long uid,long id){using var c=Open();using var tx=c.BeginTransaction();using var cmd=c.CreateCommand();cmd.Transaction=tx;cmd.CommandText="DELETE FROM upgrades WHERE wens_id=$i AND gebruiker_id=$u; DELETE FROM afleveringen WHERE wens_id=$i; DELETE FROM serievolgen WHERE wens_id=$i; DELETE FROM treffers WHERE wens_id=$i; DELETE FROM wensen WHERE id=$i AND gebruiker_id=$u";cmd.Parameters.AddWithValue("$i",id);cmd.Parameters.AddWithValue("$u",uid);var n=cmd.ExecuteNonQuery();tx.Commit();return n>0;}
    public List<Wens> Alle(){using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="SELECT id,tmdb_id,titel,jaar,soort,poster,omschrijving,resolutie,taal,gevonden,spot_id,aangemaakt,gebruiker_id FROM wensen WHERE gevonden=0";using var r=cmd.ExecuteReader();var l=new List<Wens>();while(r.Read())l.Add(Lees(r));return l;}
    public bool MarkeerTreffer(long wensId,string spotId){using var c=Open();using var tx=c.BeginTransaction();using var ins=c.CreateCommand();ins.Transaction=tx;ins.CommandText="INSERT OR IGNORE INTO treffers(wens_id,spot_id) VALUES($w,$s)";ins.Parameters.AddWithValue("$w",wensId);ins.Parameters.AddWithValue("$s",spotId);if(ins.ExecuteNonQuery()==0)return false;using var upd=c.CreateCommand();upd.Transaction=tx;upd.CommandText="UPDATE wensen SET gevonden=1,spot_id=$s WHERE id=$w";upd.Parameters.AddWithValue("$s",spotId);upd.Parameters.AddWithValue("$w",wensId);upd.ExecuteNonQuery();tx.Commit();return true;}
    public long? LaatsteSync(){using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="SELECT waarde FROM status WHERE sleutel='sync'";var v=cmd.ExecuteScalar() as string;return long.TryParse(v,out var n)?n:null;}
    public void BewaarSync(long ticks){using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="INSERT INTO status(sleutel,waarde) VALUES('sync',$v) ON CONFLICT(sleutel) DO UPDATE SET waarde=excluded.waarde";cmd.Parameters.AddWithValue("$v",ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));cmd.ExecuteNonQuery();}
    public void VerwijderGebruiker(long uid){using var c=Open();using var tx=c.BeginTransaction();using var cmd=c.CreateCommand();cmd.Transaction=tx;cmd.CommandText="DELETE FROM upgrades WHERE gebruiker_id=$u; DELETE FROM automatisch WHERE gebruiker_id=$u; DELETE FROM afleveringen WHERE wens_id IN (SELECT id FROM wensen WHERE gebruiker_id=$u); DELETE FROM serievolgen WHERE wens_id IN (SELECT id FROM wensen WHERE gebruiker_id=$u); DELETE FROM treffers WHERE wens_id IN (SELECT id FROM wensen WHERE gebruiker_id=$u); DELETE FROM wensen WHERE gebruiker_id=$u";cmd.Parameters.AddWithValue("$u",uid);cmd.ExecuteNonQuery();tx.Commit();}

    public bool ZetVolgen(long uid,long wensId,bool aan){using var c=Open();using var check=c.CreateCommand();check.CommandText="SELECT 1 FROM wensen WHERE gebruiker_id=$u AND id=$i AND soort='serie'";check.Parameters.AddWithValue("$u",uid);check.Parameters.AddWithValue("$i",wensId);if(check.ExecuteScalar() is null)return false;using var cmd=c.CreateCommand();cmd.CommandText="INSERT INTO serievolgen(wens_id,gebruiker_id,aan) VALUES($i,$u,$a) ON CONFLICT(wens_id) DO UPDATE SET aan=excluded.aan";cmd.Parameters.AddWithValue("$i",wensId);cmd.Parameters.AddWithValue("$u",uid);cmd.Parameters.AddWithValue("$a",aan?1:0);cmd.ExecuteNonQuery();return true;}
    public bool Volgt(long wensId){using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="SELECT aan FROM serievolgen WHERE wens_id=$i";cmd.Parameters.AddWithValue("$i",wensId);return Convert.ToInt32(cmd.ExecuteScalar()??0)!=0;}
    public IReadOnlyList<WensAflevering> Afleveringen(long uid,long wensId){using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="SELECT seizoen,aflevering,titel,spot_id,melding_id FROM afleveringen WHERE wens_id=$i AND EXISTS(SELECT 1 FROM wensen WHERE id=$i AND gebruiker_id=$u) ORDER BY seizoen,aflevering";cmd.Parameters.AddWithValue("$i",wensId);cmd.Parameters.AddWithValue("$u",uid);using var r=cmd.ExecuteReader();var l=new List<WensAflevering>();while(r.Read())l.Add(new(r.GetInt32(0),r.GetInt32(1),r.GetString(2),"gevonden",r.GetString(3),r.IsDBNull(4)?null:r.GetInt64(4)));return l;}
    public bool MarkeerAflevering(long wensId,int seizoen,int aflevering,string spotId,string titel){using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="INSERT OR IGNORE INTO afleveringen(wens_id,seizoen,aflevering,spot_id,titel) SELECT $w,$s,$a,$p,$t WHERE EXISTS(SELECT 1 FROM serievolgen WHERE wens_id=$w AND aan=1)";cmd.Parameters.AddWithValue("$w",wensId);cmd.Parameters.AddWithValue("$s",seizoen);cmd.Parameters.AddWithValue("$a",aflevering);cmd.Parameters.AddWithValue("$p",spotId);cmd.Parameters.AddWithValue("$t",titel);return cmd.ExecuteNonQuery()==1;}
    public void StelMeldingIn(long wensId,int seizoen,int aflevering,long meldingId){using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="UPDATE afleveringen SET melding_id=$m WHERE wens_id=$w AND seizoen=$s AND aflevering=$a";cmd.Parameters.AddWithValue("$m",meldingId);cmd.Parameters.AddWithValue("$w",wensId);cmd.Parameters.AddWithValue("$s",seizoen);cmd.Parameters.AddWithValue("$a",aflevering);cmd.ExecuteNonQuery();}
    public WensAutomatisch Automatisch(long uid){using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="SELECT aan,minimum_resolutie FROM automatisch WHERE gebruiker_id=$u";cmd.Parameters.AddWithValue("$u",uid);using var r=cmd.ExecuteReader();return r.Read()?new(r.GetInt32(0)!=0,r.IsDBNull(1)?null:r.GetInt32(1)):new(false,null);}
    public bool ZetAutomatisch(long uid,WensAutomatisch w){if(uid<0||w.MinimumResolutie is <240 or >8640)return false;using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="INSERT INTO automatisch(gebruiker_id,aan,minimum_resolutie) VALUES($u,$a,$r) ON CONFLICT(gebruiker_id) DO UPDATE SET aan=excluded.aan,minimum_resolutie=excluded.minimum_resolutie";cmd.Parameters.AddWithValue("$u",uid);cmd.Parameters.AddWithValue("$a",w.Aan?1:0);cmd.Parameters.AddWithValue("$r",(object?)w.MinimumResolutie??DBNull.Value);cmd.ExecuteNonQuery();return true;}
    public bool StartUpgrade(WensUpgrade taak){using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="INSERT OR IGNORE INTO upgrades(taak_id,gebruiker_id,wens_id,vorige_spot,nieuwe_spot,nzb_id,fase) SELECT $t,$u,$w,$v,$n,$i,'downloaden' WHERE EXISTS(SELECT 1 FROM wensen WHERE id=$w AND gebruiker_id=$u AND spot_id=$v)";cmd.Parameters.AddWithValue("$t",taak.TaakId);cmd.Parameters.AddWithValue("$u",taak.GebruikerId);cmd.Parameters.AddWithValue("$w",taak.WensId);cmd.Parameters.AddWithValue("$v",taak.VorigeSpot);cmd.Parameters.AddWithValue("$n",taak.NieuweSpot);cmd.Parameters.AddWithValue("$i",taak.NzbId);return cmd.ExecuteNonQuery()==1;}
    public WensUpgrade? Upgrade(long uid,string id){using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="SELECT taak_id,gebruiker_id,wens_id,vorige_spot,nieuwe_spot,nzb_id,fase,procent,melding FROM upgrades WHERE taak_id=$t AND gebruiker_id=$u";cmd.Parameters.AddWithValue("$t",id);cmd.Parameters.AddWithValue("$u",uid);using var r=cmd.ExecuteReader();return r.Read()?new(r.GetString(0),r.GetInt64(1),r.GetInt64(2),r.GetString(3),r.GetString(4),r.GetString(5),r.GetString(6),r.GetInt32(7),r.IsDBNull(8)?null:r.GetString(8)):null;}
    public IReadOnlyList<WensUpgrade> ActieveUpgrades(){using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="SELECT taak_id,gebruiker_id,wens_id,vorige_spot,nieuwe_spot,nzb_id,fase,procent,melding FROM upgrades WHERE fase IN ('wachten','downloaden','herstellen','uitpakken')";using var r=cmd.ExecuteReader();var l=new List<WensUpgrade>();while(r.Read())l.Add(new(r.GetString(0),r.GetInt64(1),r.GetInt64(2),r.GetString(3),r.GetString(4),r.GetString(5),r.GetString(6),r.GetInt32(7),r.IsDBNull(8)?null:r.GetString(8)));return l;}
    public void WerkUpgrade(WensUpgrade t,string fase,int procent,string? melding=null,bool vervang=false){using var c=Open();using var tx=c.BeginTransaction();using var cmd=c.CreateCommand();cmd.Transaction=tx;cmd.CommandText="UPDATE upgrades SET fase=$f,procent=$p,melding=$m WHERE taak_id=$t AND gebruiker_id=$u";cmd.Parameters.AddWithValue("$f",fase);cmd.Parameters.AddWithValue("$p",procent);cmd.Parameters.AddWithValue("$m",(object?)melding??DBNull.Value);cmd.Parameters.AddWithValue("$t",t.TaakId);cmd.Parameters.AddWithValue("$u",t.GebruikerId);var actief=cmd.ExecuteNonQuery();if(vervang&&actief>0){using var upd=c.CreateCommand();upd.Transaction=tx;upd.CommandText="UPDATE wensen SET spot_id=$s,gevonden=1 WHERE id=$w AND gebruiker_id=$u AND spot_id=$v";upd.Parameters.AddWithValue("$w",t.WensId);upd.Parameters.AddWithValue("$s",t.NieuweSpot);upd.Parameters.AddWithValue("$u",t.GebruikerId);upd.Parameters.AddWithValue("$v",t.VorigeSpot);if(upd.ExecuteNonQuery()>0){using var ins=c.CreateCommand();ins.Transaction=tx;ins.CommandText="INSERT OR IGNORE INTO treffers(wens_id,spot_id) VALUES($w,$s)";ins.Parameters.AddWithValue("$w",t.WensId);ins.Parameters.AddWithValue("$s",t.NieuweSpot);ins.ExecuteNonQuery();}}tx.Commit();}
}

public sealed record WensAflevering(int Seizoen,int Aflevering,string Titel,string Status,string? Spot,long? MeldingId);
public sealed record WensAutomatisch(bool Aan,int? MinimumResolutie);
public sealed record WensUpgrade(string TaakId,long GebruikerId,long WensId,string VorigeSpot,string NieuweSpot,string NzbId,string Fase,int Procent=0,string? Melding=null);
