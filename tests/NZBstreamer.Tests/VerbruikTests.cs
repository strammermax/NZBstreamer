using NZBstreamer.Server;
using Microsoft.Extensions.Logging;

namespace NZBstreamer.Tests;

public sealed class VerbruikTests
{
    private string map = "";
    [SetUp] public void Start() => map = Path.Combine(Path.GetTempPath(), "verbruik-" + Guid.NewGuid().ToString("N"));
    [TearDown] public void Stop() { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); if (Directory.Exists(map)) Directory.Delete(map, true); }

    [Test]
    public void UsenetBytes_WordenPeriodiekOpgeteldEnBlijvenNaHerstart()
    {
        using (var v = new VerbruikOpslag(map)) { v.BytesOntvangen(1234); v.Flush(); }
        using var opnieuw = new VerbruikOpslag(map);
        Assert.That(opnieuw.Totalen("dag").Sum(x => x.Gedownload), Is.EqualTo(1234));
    }

    [Test]
    public void ZelfdeGebruikerReleaseEnSoort_BinnenDertigMinutenWordtSamengevoegd()
    {
        using var v = new VerbruikOpslag(map); var now = DateTimeOffset.Now.ToUnixTimeMilliseconds();
        v.VoegToe("stream", "release", "Film", "ana", 100, now, now);
        v.VoegToe("stream", "release", "Film", "ana", 55, now + 1000, now + 1000);
        Assert.That(v.Pagina(1, 10).Items, Has.Count.EqualTo(1));
        Assert.That(v.Pagina(1, 10).Items[0].Bytes, Is.EqualTo(155));
    }

    [Test]
    public void Totalen_DagWeekEnMaand_LeverenLegePeriodesEnGroeperenOverGrenzen()
    {
        using var v = new VerbruikOpslag(Path.Combine(map,"week"));
        var today = DateOnly.FromDateTime(DateTime.Now);
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var monthStart = new DateOnly(today.Year,today.Month,1);
        v.BytesOntvangen(10,monday); v.BytesOntvangen(20,monday.AddDays(6));
        v.Flush();
        Assert.That(v.Totalen("dag"), Has.Count.EqualTo(30));
        Assert.That(v.Totalen("week"), Has.Count.EqualTo(12));
        Assert.That(v.Totalen("week")[0].Gedownload, Is.EqualTo(30));
        using var maand = new VerbruikOpslag(Path.Combine(map,"maand"));
        maand.BytesOntvangen(30,monthStart); maand.BytesOntvangen(40,monthStart.AddMonths(1).AddDays(-1)); maand.Flush();
        Assert.That(maand.Totalen("maand"), Has.Count.EqualTo(12));
        Assert.That(maand.Totalen("maand")[0].Gedownload, Is.EqualTo(70));
    }

    [Test]
    public void GeheimenEnQuerystrings_WordenVoorOpslagGemaskeerd()
    {
        using var v = new VerbruikOpslag(map); using var logger = new PersistentLoggerProvider(v);
        logger.CreateLogger("test").LogInformation("request https://host/api?token=zeer-geheim voltooid");
        var tekst = v.Logs(null, null, 10).Single().Tekst;
        Assert.That(tekst, Does.Not.Contain("zeer-geheim"));
        Assert.That(tekst, Does.Contain("gemaskeerd"));
        Assert.That(logger.CreateLogger("Microsoft.AspNetCore.Http.Result.OkObjectResult").IsEnabled(Microsoft.Extensions.Logging.LogLevel.Information), Is.False);
    }

    [Test]
    public void FoutdetailsEnPluginfouten_WordenOpgeslagenMaarGeheimenGemaskeerd()
    {
        using var v = new VerbruikOpslag(map); using var provider = new PersistentLoggerProvider(v);
        var logger = provider.CreateLogger("NZBstreamer.Core.Plugins.PluginBeheer");
        logger.LogError(new InvalidOperationException("plugin token=geheim42 faalde"), "Plugin crasht");
        var tekst = v.Logs("Error", null, 10).Single().Tekst;
        Assert.That(tekst, Does.Contain("InvalidOperationException"));
        Assert.That(tekst, Does.Contain("Plugin crasht"));
        Assert.That(tekst, Does.Not.Contain("geheim42"));
        Assert.That(tekst, Does.Contain("gemaskeerd"));
    }

    [Test]
    public void TerminalLogboekIsGescheidenVanVerbruiksdatabaseEnMaskeertInstallatiecode()
    {
        using var v = new VerbruikOpslag(map); using var provider = new PersistentLoggerProvider(v);
        provider.CreateLogger("setup").LogWarning("Eenmalige installatiecode: code-die-niet-mag-lekken");
        var dbPad = Path.Combine(map, "logboek.db");
        Assert.That(File.Exists(dbPad), Is.True);
        using var db = new Microsoft.Data.Sqlite.SqliteConnection(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder { DataSource = dbPad, Mode = Microsoft.Data.Sqlite.SqliteOpenMode.ReadOnly }.ToString());
        db.Open(); using var query = db.CreateCommand(); query.CommandText = "SELECT tekst FROM log";
        var tekst = (string)query.ExecuteScalar()!;
        Assert.That(tekst, Does.Contain("gemaskeerd"));
        Assert.That(tekst, Does.Not.Contain("code-die-niet-mag-lekken"));
        Assert.That(v.Logs("Warning", null, 10), Has.Count.EqualTo(1));
    }

    [Test]
    public void ResponseTeller_NeemtAlleenSuccesvolGeschrevenBytesMee()
    {
        using var verbruik = new VerbruikOpslag(map);
        verbruik.BytesOntvangen(12);
        verbruik.Flush();
        using var teller = new TelResponseStream(new EenKeerSchrijvendStream(), aantal => verbruik.BytesVerzonden(aantal));
        teller.Write(new byte[7], 0, 7);
        Assert.Throws<IOException>(() => teller.Write(new byte[11], 0, 11));
        Assert.That(teller.Bytes, Is.EqualTo(7));
        Assert.That(verbruik.LeesLive().Verzonden, Is.EqualTo(7));
        Assert.That(verbruik.LeesLive().Ontvangen, Is.EqualTo(12));
    }

    [Test]
    public void FoutBijLogboekSchrijven_LaatDeLoggerNietVastlopen()
    {
        using var v = new VerbruikOpslag(map); using var provider = new PersistentLoggerProvider(v);
        var db = Path.Combine(map,"verbruik.db"); File.SetAttributes(db,FileAttributes.ReadOnly);
        try { Assert.DoesNotThrow(() => provider.CreateLogger("app").LogError("log write failure test")); }
        finally { File.SetAttributes(db,FileAttributes.Normal); }
    }

    private sealed class EenKeerSchrijvendStream : Stream
    {
        private int writes;
        public override bool CanRead => false; public override bool CanSeek => false; public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException(); public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override void Write(byte[] buffer,int offset,int count) { if (writes++ > 0) throw new IOException("afgebroken"); }
        public override void Write(ReadOnlySpan<byte> buffer) { if (writes++ > 0) throw new IOException("afgebroken"); }
        public override int Read(byte[] buffer,int offset,int count) => throw new NotSupportedException();
        public override long Seek(long offset,SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
