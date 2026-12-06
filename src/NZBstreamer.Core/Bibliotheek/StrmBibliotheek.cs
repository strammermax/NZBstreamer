using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;
using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Core.Bibliotheek;

/// <summary>Eén film of aflevering in de bibliotheek (5.4).</summary>
public sealed record BibliotheekItem(string NzbId, string Titel, string Pad, DateTimeOffset Toegevoegd);

/// <summary>
/// Streamingbibliotheek (5.4): per NZB een <c>.strm</c>-bestand met het streamadres van deze server, in de mappen
/// die Jellyfin, Kodi en Emby verwachten: <c>Films/Titel (Jaar)/Titel (Jaar).strm</c> en
/// <c>Series/Titel/Season 01/Titel S01E02.strm</c>. Alleen binnen de ingestelde map schrijven en verwijderen.
/// </summary>
public sealed class StrmBibliotheek
{
    private readonly string verbinding;
    private readonly Lock schrijven = new();

    public StrmBibliotheek(string dataMap)
    {
        Directory.CreateDirectory(dataMap);
        verbinding = new SqliteConnectionStringBuilder { DataSource = Path.Combine(dataMap, "bibliotheek.db"), Pooling = false }.ToString();
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            PRAGMA journal_mode=WAL;
            CREATE TABLE IF NOT EXISTS items (nzbid TEXT PRIMARY KEY, titel TEXT NOT NULL, pad TEXT NOT NULL, toegevoegd INTEGER NOT NULL);
            """;
        cmd.ExecuteNonQuery();
    }

    private SqliteConnection Open()
    {
        var c = new SqliteConnection(verbinding);
        c.Open();
        return c;
    }

    /// <summary>Relatief pad (met / ) voor een release; <paramref name="jaar"/> en <paramref name="titel"/> uit TMDB gaan voor.</summary>
    public static string RelatiefPad(string releaseNaam, string? titel = null, int? jaar = null)
    {
        var r = ReleaseNaam.Lees(releaseNaam);
        var naam = Veilig(titel ?? r.Titel);
        if (r.IsSerie)
        {
            var s = r.Seizoen!.Value;
            var bestand = r.Aflevering is { } a ? $"{naam} S{s:00}E{a:00}" : $"{naam} S{s:00}";
            return $"Series/{naam}/Season {s.ToString("00", CultureInfo.InvariantCulture)}/{bestand}.strm";
        }
        var j = jaar ?? r.Jaar;
        var map = j is { } x ? $"{naam} ({x})" : naam;
        return $"Films/{map}/{map}.strm";
    }

    /// <summary>Geen tekens die Windows/Linux/SMB weigeren; geen punten of spaties aan het eind; niet leeg.</summary>
    internal static string Veilig(string naam)
    {
        var sb = new StringBuilder(naam.Length);
        foreach (var ch in naam)
            sb.Append(ch < 32 || "<>:\"/\\|?*".Contains(ch) ? ' ' : ch);
        var uit = string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries)).TrimEnd('.', ' ');
        if (uit.Length > 120) uit = uit[..120].TrimEnd('.', ' ');
        return uit.Length == 0 || uit is "." or ".." ? "Onbekend" : uit;
    }

    /// <summary>Schrijft het .strm-bestand (overschrijft) en onthoudt het. Gooit bij een pad buiten de map.</summary>
    public BibliotheekItem VoegToe(string map, string basisUrl, string nzbId, string releaseNaam, string? titel = null, int? jaar = null)
    {
        var relatief = RelatiefPad(releaseNaam, titel, jaar);
        var pad = Binnen(map, relatief);
        var adres = basisUrl.TrimEnd('/') + "/api/stream/" + Uri.EscapeDataString(nzbId);
        lock (schrijven)
        {
            if (Item(nzbId) is { } oud && oud.Pad != relatief) VerwijderBestand(map, oud.Pad);
            Directory.CreateDirectory(Path.GetDirectoryName(pad)!);
            File.WriteAllText(pad + ".nieuw", adres + "\n");
            File.Move(pad + ".nieuw", pad, overwrite: true);
            var item = new BibliotheekItem(nzbId, titel ?? ReleaseNaam.Lees(releaseNaam).Titel, relatief, DateTimeOffset.UtcNow);
            using var c = Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "INSERT OR REPLACE INTO items (nzbid, titel, pad, toegevoegd) VALUES ($a, $b, $c, $d)";
            cmd.Parameters.AddWithValue("$a", item.NzbId);
            cmd.Parameters.AddWithValue("$b", item.Titel);
            cmd.Parameters.AddWithValue("$c", item.Pad);
            cmd.Parameters.AddWithValue("$d", item.Toegevoegd.ToUnixTimeSeconds());
            cmd.ExecuteNonQuery();
            return item;
        }
    }

    /// <summary>Haalt het bestand (en lege mappen erboven) weg. False = niet in de bibliotheek.</summary>
    public bool Verwijder(string map, string nzbId)
    {
        lock (schrijven)
        {
            if (Item(nzbId) is not { } item) return false;
            VerwijderBestand(map, item.Pad);
            using var c = Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "DELETE FROM items WHERE nzbid = $a";
            cmd.Parameters.AddWithValue("$a", nzbId);
            cmd.ExecuteNonQuery();
            return true;
        }
    }

    public BibliotheekItem? Item(string nzbId) => Lijst(nzbId).FirstOrDefault();

    public List<BibliotheekItem> Lijst(string? nzbId = null)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = nzbId is null ? "SELECT nzbid, titel, pad, toegevoegd FROM items ORDER BY toegevoegd DESC"
            : "SELECT nzbid, titel, pad, toegevoegd FROM items WHERE nzbid = $a";
        if (nzbId is not null) cmd.Parameters.AddWithValue("$a", nzbId);
        using var r = cmd.ExecuteReader();
        var uit = new List<BibliotheekItem>();
        while (r.Read()) uit.Add(new BibliotheekItem(r.GetString(0), r.GetString(1), r.GetString(2), DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(3))));
        return uit;
    }

    /// <summary>Volledig pad, en zeker binnen <paramref name="map"/> (geen ../ ontsnapping).</summary>
    private static string Binnen(string map, string relatief)
    {
        var basis = Path.GetFullPath(map).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var vol = Path.GetFullPath(Path.Combine(basis, relatief.Replace('/', Path.DirectorySeparatorChar)));
        if (!vol.StartsWith(basis, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Pad valt buiten de bibliotheekmap.");
        return vol;
    }

    private static void VerwijderBestand(string map, string relatief)
    {
        var pad = Binnen(map, relatief);
        if (File.Exists(pad)) File.Delete(pad);
        var basis = Path.GetFullPath(map).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        for (var d = Path.GetDirectoryName(pad); d is not null && d.Length > basis.Length && Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any(); d = Path.GetDirectoryName(d))
            Directory.Delete(d);
    }
}
