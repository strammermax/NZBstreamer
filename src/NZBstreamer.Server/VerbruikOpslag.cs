using System.Collections.Concurrent;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using System.Text.RegularExpressions;
using System.Security.AccessControl;
using System.Security.Principal;

namespace NZBstreamer.Server;

public sealed record VerbruikTotaal(string Periode, long Gedownload, long Geserveerd, long Stream, long Download, long Nzb);
public sealed record VerbruikRegel(long Begin, long Eind, string Soort, string NzbId, string Titel, string Gebruiker, long Bytes);
public sealed record VerbruikPagina(long Totaal, IReadOnlyList<VerbruikRegel> Items);
public sealed record LiveVerbruik(long Meting, long Ontvangen, long Verzonden, string Meetreeks);

public sealed class VerbruikOpslag : NZBstreamer.Core.Nntp.IUsenetVerbruik, IDisposable
{
    private readonly string cs;
    private readonly string logboekCs;
    private readonly ConcurrentDictionary<string, long> bytes = new();
    private readonly string meetreeks = Guid.NewGuid().ToString("N");
    private long ontvangen;
    private long verzonden;
    private int disposed;
    public VerbruikOpslag(string data)
    {
        Directory.CreateDirectory(data);
        cs = new SqliteConnectionStringBuilder { DataSource = Path.Combine(data, "verbruik.db"), Pooling = false }.ToString();
        logboekCs = new SqliteConnectionStringBuilder { DataSource = Path.Combine(data, "logboek.db"), Pooling = false }.ToString();
        using var c = Open(); using var q = c.CreateCommand();
        q.CommandText = "CREATE TABLE IF NOT EXISTS usenet(dag TEXT PRIMARY KEY,bytes INTEGER NOT NULL); CREATE TABLE IF NOT EXISTS serve(id INTEGER PRIMARY KEY,begin_ms INTEGER NOT NULL,eind_ms INTEGER NOT NULL,soort TEXT NOT NULL,nzb_id TEXT NOT NULL,titel TEXT NOT NULL,gebruiker TEXT NOT NULL,bytes INTEGER NOT NULL); CREATE INDEX IF NOT EXISTS serve_eind ON serve(eind_ms DESC); CREATE TABLE IF NOT EXISTS log(id INTEGER PRIMARY KEY,tijd INTEGER NOT NULL,niveau TEXT NOT NULL,bron TEXT NOT NULL,tekst TEXT NOT NULL);"; q.ExecuteNonQuery();
        using var logboek = new SqliteConnection(logboekCs); logboek.Open(); using var init = logboek.CreateCommand();
        init.CommandText = "CREATE TABLE IF NOT EXISTS log(id INTEGER PRIMARY KEY,tijd INTEGER NOT NULL,niveau TEXT NOT NULL,bron TEXT NOT NULL,tekst TEXT NOT NULL);"; init.ExecuteNonQuery();
        GeefTerminalLeesrecht();
    }
    private SqliteConnection Open() { var c = new SqliteConnection(cs); c.Open(); return c; }
    public void BytesOntvangen(long aantal) => BytesOntvangen(aantal, DateOnly.FromDateTime(DateTime.Now));
    public void BytesOntvangen(long aantal, DateOnly dag)
    {
        if (aantal <= 0) return;
        Interlocked.Add(ref ontvangen, aantal);
        bytes.AddOrUpdate(dag.ToString("yyyy-MM-dd"), aantal, (_, n) => n + aantal);
    }

    public void BytesVerzonden(long aantal) => Interlocked.Add(ref verzonden, aantal);

    public LiveVerbruik LeesLive() =>
        new(Environment.TickCount64, Interlocked.Read(ref ontvangen), Interlocked.Read(ref verzonden), meetreeks);
    public void Flush()
    {
        foreach (var kv in bytes.ToArray()) if (bytes.TryRemove(kv.Key, out var n))
        {
            try { using var c = Open(); using var q = c.CreateCommand(); q.CommandText = "INSERT INTO usenet VALUES($d,$b) ON CONFLICT(dag) DO UPDATE SET bytes=bytes+$b"; q.Parameters.AddWithValue("$d", kv.Key); q.Parameters.AddWithValue("$b", n); q.ExecuteNonQuery(); }
            catch { bytes.AddOrUpdate(kv.Key,n,(_,restored)=>restored+n); throw; }
        }
        using var db = Open(); using var prune = db.CreateCommand(); prune.CommandText = "DELETE FROM serve WHERE eind_ms<$x; DELETE FROM log WHERE id NOT IN (SELECT id FROM log ORDER BY id DESC LIMIT 10000)"; prune.Parameters.AddWithValue("$x", DateTimeOffset.Now.AddMonths(-13).ToUnixTimeMilliseconds()); prune.ExecuteNonQuery();
    }
    public void VoegToe(string soort, string id, string titel, string gebruiker, long aantal, long begin, long eind)
    {
        if (aantal <= 0) return; using var c = Open(); using var q = c.CreateCommand();
        q.CommandText = "UPDATE serve SET eind_ms=$e,bytes=bytes+$b WHERE id=(SELECT id FROM serve WHERE gebruiker=$g AND nzb_id=$n AND soort=$s AND eind_ms >= $gr ORDER BY eind_ms DESC LIMIT 1); SELECT changes();";
        q.Parameters.AddWithValue("$e", eind); q.Parameters.AddWithValue("$b", aantal); q.Parameters.AddWithValue("$g", gebruiker); q.Parameters.AddWithValue("$n", id); q.Parameters.AddWithValue("$s", soort); q.Parameters.AddWithValue("$gr", eind - 30 * 60_000L);
        if (Convert.ToInt64(q.ExecuteScalar()) == 0) { q.CommandText = "INSERT INTO serve(begin_ms,eind_ms,soort,nzb_id,titel,gebruiker,bytes) VALUES($bgn,$e,$s,$n,$t,$g,$b)"; q.Parameters.AddWithValue("$bgn", begin); q.Parameters.AddWithValue("$t", titel); q.ExecuteNonQuery(); }
    }
    public void Log(string niveau, string bron, string tekst)
    {
        var tijd = DateTimeOffset.Now.ToUnixTimeMilliseconds();
        using (var c = Open()) using (var q = c.CreateCommand())
        {
            q.CommandText = "INSERT INTO log(tijd,niveau,bron,tekst) VALUES($t,$n,$b,$x)";
            q.Parameters.AddWithValue("$t", tijd); q.Parameters.AddWithValue("$n", niveau); q.Parameters.AddWithValue("$b", bron); q.Parameters.AddWithValue("$x", tekst); q.ExecuteNonQuery();
        }
        try
        {
            using var c = new SqliteConnection(logboekCs); c.Open(); using var q = c.CreateCommand();
            q.CommandText = "INSERT INTO log(tijd,niveau,bron,tekst) VALUES($t,$n,$b,$x)";
            q.Parameters.AddWithValue("$t", tijd); q.Parameters.AddWithValue("$n", niveau); q.Parameters.AddWithValue("$b", bron); q.Parameters.AddWithValue("$x", tekst); q.ExecuteNonQuery();
            GeefTerminalLeesrecht();
        }
        catch (Exception e) when (e is SqliteException or IOException or UnauthorizedAccessException) { }
    }

    private void GeefTerminalLeesrecht()
    {
        if (!OperatingSystem.IsWindows() || !Microsoft.Extensions.Hosting.WindowsServices.WindowsServiceHelpers.IsWindowsService()) return;
        var database = new SqliteConnectionStringBuilder(logboekCs).DataSource;
        var gebruikers = new SecurityIdentifier("S-1-5-32-545");
        foreach (var pad in new[] { database, database + "-wal", database + "-shm" })
        {
            if (!File.Exists(pad)) continue;
            try
            {
                var acl = new FileInfo(pad).GetAccessControl();
                acl.AddAccessRule(new FileSystemAccessRule(gebruikers, FileSystemRights.Read, AccessControlType.Allow));
                new FileInfo(pad).SetAccessControl(acl);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
        }
    }
    public IReadOnlyList<VerbruikTotaal> Totalen(string per)
    {
        var now = DateTime.Now; var periods = per switch { "week" => Enumerable.Range(0,12).Select(i => now.Date.AddDays(-((int)now.DayOfWeek + 6)%7 - i*7)).Reverse().ToArray(), "maand" => Enumerable.Range(0,12).Select(i => new DateTime(now.Year,now.Month,1).AddMonths(-i)).Reverse().ToArray(), _ => Enumerable.Range(0,30).Select(i => now.Date.AddDays(-29+i)).ToArray() };
        var from = periods[0].ToString("yyyy-MM-dd"); var to = periods[^1].AddDays(per=="week"?7:per=="maand"?DateTime.DaysInMonth(periods[^1].Year,periods[^1].Month):1).ToString("yyyy-MM-dd");
        var dl = new Dictionary<string,long>(); using (var c=Open()) using(var q=c.CreateCommand()) { q.CommandText="SELECT dag,bytes FROM usenet WHERE dag >= $a AND dag < $b"; q.Parameters.AddWithValue("$a",from); q.Parameters.AddWithValue("$b",to); using var r=q.ExecuteReader(); while(r.Read())dl[r.GetString(0)]=r.GetInt64(1); }
        foreach (var kv in bytes) dl[kv.Key] = dl.GetValueOrDefault(kv.Key) + kv.Value;
        return periods.Select(d => { var start=per=="week"?d:d; var end=per=="week"?d.AddDays(7):per=="maand"?d.AddMonths(1):d.AddDays(1); var (s,down,nzb)=Serv(start,end); var downloaded=dl.Where(x=>DateTime.TryParse(x.Key,out var day)&&day>=start&&day<end).Sum(x=>x.Value); return new VerbruikTotaal(per=="maand"?d.ToString("yyyy-MM"):per=="week"?d.AddDays(6).ToString("yyyy-MM-dd"):d.ToString("yyyy-MM-dd"),downloaded,s,s-down-nzb,down,nzb); }).Reverse().ToArray();
    }
    private (long total,long down,long nzb) Serv(DateTime a,DateTime b) { using var c=Open(); using var q=c.CreateCommand(); q.CommandText="SELECT soort,COALESCE(SUM(bytes),0) FROM serve WHERE begin_ms >= $a AND begin_ms < $b GROUP BY soort"; q.Parameters.AddWithValue("$a",new DateTimeOffset(a).ToUnixTimeMilliseconds()); q.Parameters.AddWithValue("$b",new DateTimeOffset(b).ToUnixTimeMilliseconds()); using var r=q.ExecuteReader(); long t=0,d=0,n=0; while(r.Read()){var x=r.GetInt64(1);t+=x;if(r.GetString(0)=="download")d=x;if(r.GetString(0)=="nzb")n=x;} return(t,d,n); }
    public VerbruikPagina Pagina(int pagina,int perPagina) { using var c=Open(); using var q=c.CreateCommand(); q.CommandText="SELECT COUNT(*) FROM serve"; var total=(long)q.ExecuteScalar()!; q.CommandText="SELECT begin_ms,eind_ms,soort,nzb_id,titel,gebruiker,bytes FROM serve ORDER BY eind_ms DESC LIMIT $l OFFSET $o"; q.Parameters.AddWithValue("$l",perPagina); q.Parameters.AddWithValue("$o",(pagina-1)*perPagina); using var r=q.ExecuteReader(); var items=new List<VerbruikRegel>(); while(r.Read())items.Add(new(r.GetInt64(0),r.GetInt64(1),r.GetString(2),r.GetString(3),r.GetString(4),r.GetString(5),r.GetInt64(6))); return new(total,items); }
    public IReadOnlyList<LogRegel> Logs(string? niveau,string? zoek,int aantal,int? minuten = null) { using var c=Open(); using var q=c.CreateCommand(); q.Parameters.AddWithValue("$t",minuten is > 0 ? DateTimeOffset.UtcNow.AddMinutes(-minuten.Value).ToUnixTimeMilliseconds() : 0L); q.CommandText="SELECT tijd,niveau,bron,tekst FROM log WHERE tijd>=$t AND ($n IS NULL OR niveau=$n) AND ($s IS NULL OR tekst LIKE '%'||$s||'%') ORDER BY id DESC LIMIT $a"; q.Parameters.AddWithValue("$n",(object?)niveau??DBNull.Value); q.Parameters.AddWithValue("$s",(object?)zoek??DBNull.Value); q.Parameters.AddWithValue("$a",aantal); using var r=q.ExecuteReader(); var xs=new List<LogRegel>(); while(r.Read())xs.Add(new(r.GetInt64(0),r.GetString(1),r.GetString(2),r.GetString(3))); return xs; }
    public void Dispose() { if (Interlocked.Exchange(ref disposed,1)==0) Flush(); }
}
public sealed record LogRegel(long Tijd,string Niveau,string Bron,string Tekst);

public sealed class VerbruikFlusher(VerbruikOpslag opslag) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken); opslag.Flush(); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception) { }
        }
        try { opslag.Flush(); } catch (Exception) { }
    }
    public override async Task StopAsync(CancellationToken ct)
    {
        await base.StopAsync(ct);
        try { opslag.Dispose(); } catch (Exception) { }
    }
}
public sealed class PersistentLoggerProvider(VerbruikOpslag opslag) : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) => new PersistentLogger(opslag, categoryName);
    public void Dispose() { }
    private sealed class PersistentLogger(VerbruikOpslag opslag,string category) : ILogger
    {
        private static readonly Regex geheim = new(@"(?i)(apikey|api[_-]?key|sleutel|token|password|wachtwoord|installatiecode|setupcode)(\s*[=:]\s*)[^&\s,;]+|Bearer\s+[A-Za-z0-9._~+/-]+=*", RegexOptions.Compiled);
        public IDisposable? BeginScope<TState>(TState state) where TState:notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information
            && !category.StartsWith("Microsoft.AspNetCore.Hosting.Diagnostics")
            && !category.StartsWith("Microsoft.AspNetCore.Routing.EndpointMiddleware")
            && !category.StartsWith("Microsoft.AspNetCore.Http.Result");
        public void Log<TState>(LogLevel logLevel,EventId eventId,TState state,Exception? exception,Func<TState,Exception?,string> formatter)
        {
            if (!IsEnabled(logLevel)) return;
            var text = formatter(state,exception);
            if (exception is not null) text += Environment.NewLine + exception;
            text = geheim.Replace(text,"$1$2[gemaskeerd]");
            text = Regex.Replace(text,@"(?i)(https?://)[^/\s@]+@","$1[gemaskeerd]@");
            text = Regex.Replace(text,@"\?[^\s]+","?[query gemaskeerd]");
            try { opslag.Log(logLevel.ToString(),category,text); }
            catch (Exception) { }
        }
    }
}
