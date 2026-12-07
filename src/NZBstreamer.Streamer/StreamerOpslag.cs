using System.Globalization;
using System.Xml.Linq;
using Microsoft.Data.Sqlite;
using NZBstreamer.Core.Bibliotheek;
using NZBstreamer.Core.Metadata;
using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Streamer;

public sealed record StreamerItem(string NzbId, string Titel, string Pad, DateTimeOffset Toegevoegd, string? Groep, bool Automatisch);
internal sealed record StreamerRij(StreamerItem Item, string Map);

/// <summary>Per plugin eigen itemdatabase en uitsluitend mapgebonden .strm/.nfo-bestanden.</summary>
public sealed class StreamerOpslag
{
    private readonly string connectionString;
    private readonly Lock slot = new();

    public StreamerOpslag(string dataMap)
    {
        Directory.CreateDirectory(dataMap);
        connectionString = new SqliteConnectionStringBuilder { DataSource = Path.Combine(dataMap, "streamer.db"), Pooling = false }.ToString();
        using var c = Open(); using var q = c.CreateCommand();
        q.CommandText = "CREATE TABLE IF NOT EXISTS items(id TEXT PRIMARY KEY,titel TEXT NOT NULL,map TEXT NOT NULL,pad TEXT NOT NULL,toegevoegd INTEGER NOT NULL,groep TEXT,automatisch INTEGER NOT NULL); CREATE TABLE IF NOT EXISTS meta(sleutel TEXT PRIMARY KEY,waarde TEXT NOT NULL);";
        q.ExecuteNonQuery();
    }

    private SqliteConnection Open() { var c = new SqliteConnection(connectionString); c.Open(); return c; }
    public IReadOnlyList<StreamerItem> Lijst() => LeesRijen().Select(x => x.Item).ToArray();
    public StreamerItem? Item(string id) => LeesRijen(id).Select(x => x.Item).FirstOrDefault();
    public bool HeeftGroep(string groep) { using var c=Open(); using var q=c.CreateCommand(); q.CommandText="SELECT 1 FROM items WHERE groep=$g LIMIT 1"; q.Parameters.AddWithValue("$g",groep); return q.ExecuteScalar() is not null; }
    public bool BezigMetOvernemen { get { using var c=Open(); using var q=c.CreateCommand(); q.CommandText="SELECT waarde FROM meta WHERE sleutel='overgenomen'"; return q.ExecuteScalar() as string == "ja"; } }
    public void MarkeerOvergenomen() { using var c=Open(); using var q=c.CreateCommand(); q.CommandText="INSERT OR REPLACE INTO meta VALUES('overgenomen','ja')"; q.ExecuteNonQuery(); }
    public DateTimeOffset? LaatsteScan { get { using var c=Open(); using var q=c.CreateCommand(); q.CommandText="SELECT waarde FROM meta WHERE sleutel='laatste-scan'"; return DateTimeOffset.TryParse(q.ExecuteScalar() as string,out var d)?d:null; } }
    public void BewaarScan(DateTimeOffset datum) { using var c=Open(); using var q=c.CreateCommand(); q.CommandText="INSERT OR REPLACE INTO meta VALUES('laatste-scan',$d)"; q.Parameters.AddWithValue("$d",datum.ToString("O")); q.ExecuteNonQuery(); }

    public StreamerItem VoegToe(string map, string streamAdres, string id, string releaseNaam, string titel, FilmInfo? metadata, string? groep, bool automatisch)
        => Bewaar(map,streamAdres,id,StrmBibliotheek.RelatiefPad(releaseNaam,titel,metadata?.Jaar),titel,metadata,groep,automatisch);

    public StreamerItem VoegToeOpPad(string map,string streamAdres,string id,string relativo,string titel,string? groep,bool automatisch)
        => Bewaar(map,streamAdres,id,relativo,titel,null,groep,automatisch);

    private StreamerItem Bewaar(string map,string streamAdres,string id,string relativo,string titel,FilmInfo? metadata,string? groep,bool automatisch)
    {
        if (!NZBstreamer.Core.Streamen.NzbOpslag.GeldigId(id)) throw new ArgumentException("Ongeldig NZB-id.",nameof(id));
        var root=Path.GetFullPath(map); var strm=VeiligPad(root,relativo); Directory.CreateDirectory(Path.GetDirectoryName(strm)!); ControleerBinnen(root,strm);
        var nfo=Path.ChangeExtension(strm,".nfo");
        var oude=LeesRij(id); lock(slot)
        {
            if(oude is not null && (oude.Map!=root || oude.Item.Pad!=relativo)) VerwijderBestanden(oude.Map,oude.Item.Pad);
            SchrijfAtomisch(strm,streamAdres.Trim()+"\n");
            SchrijfAtomisch(nfo,MaakNfo(metadata,titel,Path.GetFileName(strm)));
            if(TvShowPad(relativo) is { } tvPad)
            {
                var tvFull=VeiligPad(root,tvPad.Replace("tvshow.nfo","tvshow.strm",StringComparison.Ordinal));
                var tvNfo=Path.ChangeExtension(tvFull,".nfo");
                if(!File.Exists(tvNfo)){ControleerBinnen(root,tvFull);SchrijfAtomisch(tvNfo,MaakTvNfo(metadata,titel));}
            }
            var item=new StreamerItem(id,titel,relativo,DateTimeOffset.UtcNow,groep,automatisch);
            using var c=Open(); using var q=c.CreateCommand(); q.CommandText="INSERT OR REPLACE INTO items VALUES($id,$t,$m,$p,$d,$g,$a)";
            q.Parameters.AddWithValue("$id",id);q.Parameters.AddWithValue("$t",titel);q.Parameters.AddWithValue("$m",root);q.Parameters.AddWithValue("$p",relativo);q.Parameters.AddWithValue("$d",item.Toegevoegd.ToUnixTimeMilliseconds());q.Parameters.AddWithValue("$g",(object?)groep??DBNull.Value);q.Parameters.AddWithValue("$a",automatisch?1:0);q.ExecuteNonQuery();
            return item;
        }
    }

    public bool Verwijder(string id)
    {
        lock(slot)
        {
            var rij=LeesRij(id); if(rij is null)return false;
            VerwijderBestanden(rij.Map,rij.Item.Pad);
            using(var c=Open())using(var q=c.CreateCommand()){q.CommandText="DELETE FROM items WHERE id=$id";q.Parameters.AddWithValue("$id",id);q.ExecuteNonQuery();}
            if(TvShowPad(rij.Item.Pad) is { } showPad)
            {
                var prefix=showPad[..^"tvshow.nfo".Length];
                if(!LeesRijen().Any(x=>string.Equals(x.Map,rij.Map,StringComparison.OrdinalIgnoreCase)&&x.Item.Pad.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)))
                {
                    var showStrm=VeiligPad(rij.Map,showPad.Replace("tvshow.nfo","tvshow.strm",StringComparison.Ordinal));var showNfo=Path.ChangeExtension(showStrm,".nfo");
                    if(File.Exists(showNfo)){ControleerBinnen(rij.Map,showStrm);File.Delete(showNfo);}RuimLegeMappenOp(rij.Map,showNfo);
                }
            }
            return true;
        }
    }

    public void VernieuwAdres(string id,string adres)
    {
        var rij=LeesRij(id)??throw new KeyNotFoundException("Item ontbreekt.");
        var strm=VeiligPad(rij.Map,rij.Item.Pad); Directory.CreateDirectory(Path.GetDirectoryName(strm)!); ControleerBinnen(rij.Map,strm); SchrijfAtomisch(strm,adres+"\n");
    }

    public bool Heeft(string id)=>LeesRij(id) is not null;

    private List<StreamerRij> LeesRijen(string? id=null)
    {
        using var c=Open();using var q=c.CreateCommand();q.CommandText=id is null?"SELECT id,titel,map,pad,toegevoegd,groep,automatisch FROM items ORDER BY toegevoegd DESC":"SELECT id,titel,map,pad,toegevoegd,groep,automatisch FROM items WHERE id=$id";
        if(id is not null)q.Parameters.AddWithValue("$id",id);using var r=q.ExecuteReader();var xs=new List<StreamerRij>();
        while(r.Read())xs.Add(new(new(r.GetString(0),r.GetString(1),r.GetString(3),DateTimeOffset.FromUnixTimeMilliseconds(r.GetInt64(4)),r.IsDBNull(5)?null:r.GetString(5),r.GetInt32(6)!=0),r.GetString(2)));
        return xs;
    }
    private StreamerRij? LeesRij(string id)=>LeesRijen(id).FirstOrDefault();

    private static string MaakNfo(FilmInfo? info,string titel,string filename)
    {
        var rel=ReleaseNaam.Lees(filename); var episode=rel.IsSerie;
        var root=new XElement(episode?"episodedetails":"movie",
            new XElement("title",info?.Titel is { Length: >0 } t?t:titel),
            episode?new XElement("showtitle",rel.Titel):null,
            info?.Jaar is { } y?new XElement("year",y):null,
            episode?new XElement("season",rel.Seizoen):null,
            episode?new XElement("episode",rel.Aflevering):null,
            info?.Overzicht is { Length: >0 } p?new XElement("plot",p):null,
            info is null?null:new XElement("uniqueid",new XAttribute("type","tmdb"),new XAttribute("default","true"),info.TmdbId),
            info?.ImdbId is { Length: >0 } imdb?new XElement("uniqueid",new XAttribute("type","imdb"),imdb):null);
        return new XDocument(new XDeclaration("1.0","utf-8",null),root).ToString(SaveOptions.DisableFormatting);
    }
    private static string MaakTvNfo(FilmInfo? info,string titel)
    {
        var root=new XElement("tvshow",new XElement("title",info?.Titel is {Length:>0} t?t:titel),info?.Jaar is { } y?new XElement("year",y):null,
            info is null?null:new XElement("uniqueid",new XAttribute("type","tmdb"),new XAttribute("default","true"),info.TmdbId),
            info?.ImdbId is {Length:>0} imdb?new XElement("uniqueid",new XAttribute("type","imdb"),imdb):null);
        return new XDocument(new XDeclaration("1.0","utf-8",null),root).ToString(SaveOptions.DisableFormatting);
    }
    private static string? TvShowPad(string relativo)
    {
        var delen=relativo.Replace('\\','/').Split('/');return delen.Length==4&&delen[0]=="Series"?$"Series/{delen[1]}/tvshow.nfo":null;
    }

    private static string VeiligPad(string root,string relativo)
    {
        var basis=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)+Path.DirectorySeparatorChar;
        var pad=Path.GetFullPath(Path.Combine(basis,relativo.Replace('/',Path.DirectorySeparatorChar)));
        if(!pad.StartsWith(basis,StringComparison.OrdinalIgnoreCase)||!pad.EndsWith(".strm",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Pad valt buiten de ingestelde bibliotheekmap.");
        return pad;
    }
    private static void ControleerBinnen(string root,string pad)
    {
        var rootReal=Resolve(root); var parent=Path.GetDirectoryName(pad)!; var parentReal=Resolve(parent);
        if(!parentReal.StartsWith(rootReal.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)&&!string.Equals(parentReal,rootReal,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Een koppeling in de bibliotheekmap wijst naar buiten de map.");
        if(File.Exists(pad)&&(File.GetAttributes(pad)&FileAttributes.ReparsePoint)!=0)throw new InvalidOperationException("Symbolische bestanden in de bibliotheekmap zijn niet toegestaan.");
    }
    private static string Resolve(string pad)
    {
        var info=(FileSystemInfo)new DirectoryInfo(pad);
        return info.Exists&&info.LinkTarget is not null?Path.GetFullPath(info.ResolveLinkTarget(true)!.FullName):Path.GetFullPath(pad);
    }
    private static void SchrijfAtomisch(string pad,string inhoud){var tmp=pad+".nieuw";File.WriteAllText(tmp,inhoud);File.Move(tmp,pad,true);}
    private static void VerwijderBestanden(string root,string relativo)
    {
        var pad=VeiligPad(root,relativo); var basis=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
        foreach(var f in new[]{pad,Path.ChangeExtension(pad,".nfo")})if(File.Exists(f)){ControleerBinnen(root,f);File.Delete(f);}
        RuimLegeMappenOp(basis,pad);
    }
    private static void RuimLegeMappenOp(string root,string pad)
    {var basis=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);var dir=Path.GetDirectoryName(pad);while(dir is not null&&dir.StartsWith(basis,StringComparison.OrdinalIgnoreCase)&&dir.Length>basis.Length&&Directory.Exists(dir)&&!Directory.EnumerateFileSystemEntries(dir).Any()){Directory.Delete(dir);dir=Path.GetDirectoryName(dir);}}
}
