using NZBstreamer.Streamer;

namespace NZBstreamer.Tests;

public sealed class StreamerOpslagTests
{
    private string data = "", map = "";

    [SetUp]
    public void Maak()
    {
        data = Directory.CreateTempSubdirectory("streamer-data").FullName;
        map = Directory.CreateTempSubdirectory("streamer-map").FullName;
    }

    [TearDown]
    public void Ruim()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var pad in new[] { data, map })
            try { Directory.Delete(pad, true); } catch (IOException) { }
    }

    [Test]
    public void VoegtBestandenToe_EnVerwijderenRuimtOp()
    {
        var opslag = new StreamerOpslag(data);
        const string relatief = "Films/Dune (2021)/Dune (2021).strm";
        var item = opslag.VoegToeOpPad(map, "http://server/api/stream/abcdef0123456789", "abcdef0123456789", relatief, "Dune", "film", false);
        var strm = Path.Combine(map, relatief.Replace('/', Path.DirectorySeparatorChar));

        Assert.That(File.ReadAllText(strm).Trim(), Is.EqualTo("http://server/api/stream/abcdef0123456789"));
        Assert.That(File.ReadAllText(Path.ChangeExtension(strm, ".nfo")), Does.Contain("<title>Dune</title>"));
        Assert.That(opslag.Item(item.NzbId), Is.Not.Null);
        Assert.That(opslag.Verwijder(item.NzbId), Is.True);
        Assert.That(File.Exists(strm), Is.False);
        Assert.That(File.Exists(Path.ChangeExtension(strm, ".nfo")), Is.False);
    }

    [Test]
    public void WeigertPadBuitenBibliotheek()
    {
        var opslag = new StreamerOpslag(data);
        Assert.Throws<InvalidOperationException>(() => opslag.VoegToeOpPad(map, "http://server/stream", "abcdef0123456789", "../buiten.strm", "Titel", null, false));
        Assert.That(File.Exists(Path.Combine(Directory.GetParent(map)!.FullName, "buiten.strm")), Is.False);
    }
}
