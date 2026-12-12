using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using NZBstreamer.Core.Instellingen;
using NZBstreamer.Core.Plugins;

namespace NZBstreamer.Server;

public sealed record Gebruiker(long Id, string Naam, string Rol);
public sealed record GebruikerSessie(Gebruiker Gebruiker, bool IsApiSleutel, byte[]? SessieHash, string? Scope = null);
public sealed record GebruikerInfo(long Id, string Naam, string Rol);
public sealed record GebruikersStatus(bool AccountsAan, bool Aangemeld, string? Naam, string? Rol);
public sealed record GebruikerAanmaak(string Naam, string Wachtwoord, string Rol = "gebruiker");
public sealed record GebruikerWijziging(string? Naam, string? Wachtwoord, string? Rol);
public sealed record WachtwoordWijziging(string Oud, string Nieuw);
public sealed record GebruikersVoorkeuren(JsonElement Weergave, ReleaseVoorkeur Release);
public sealed record GebruikersVoorkeurenWijziging(JsonElement Weergave, ReleaseVoorkeur Release);
public sealed record PluginGebruikersVoorkeuren(string Id, string Naam, IReadOnlyList<PluginInstelling> Instellingen, Dictionary<string, JsonElement> Waarden);
public sealed record PluginGebruikersVoorkeurWijziging(Dictionary<string, JsonElement> Waarden);
public sealed record FilterProfiel(string Id,string Naam,int? Categorie=null,string? Sub=null,string? Poster=null,string? Veld=null,string? Jaar=null,string? Sorteer=null,bool? Oplopend=null,double? MinimumCijfer=null);
public sealed record FilterProfielen(string? ActiefId,IReadOnlyList<FilterProfiel> Profielen);
public sealed record ApiSleutelAanmaak(string? Naam);
public sealed record ApiSleutelInfo(string Id, string Naam, DateTimeOffset Aangemaakt);
public sealed record ApiSleutelEenmalig(string Id, string Naam, string Sleutel);
public sealed record GebruikersExport(List<GebruikerExport> Gebruikers);
public sealed record GebruikerExport(long Id, string Naam, byte[] Zout, byte[] Hash, string Rol, long Aangemaakt,
    JsonElement Weergave, ReleaseVoorkeur Release, List<string> Bewaard,
    Dictionary<string, Dictionary<string, JsonElement>>? PluginVoorkeuren = null);
public sealed record GebruikerResultaat(Gebruiker? Gebruiker, string? Fout);
public sealed record AanmeldResultaat(Gebruiker? Gebruiker, string? Token, int? WachttijdSeconden);

/// <summary>Account-, sessie-, watchlist- en API-sleutelopslag. Geheimen worden alleen als hash bewaard.</summary>
public sealed class GebruikersOpslag
{
    public const string SessieCookie = "nzbstreamer-sessie";
    public const string ContextSleutel = "NZBstreamer.Gebruiker";
    public const int PbkdfRondes = 600_000;
    public const long SessieLevensduurSeconden = 30L * 24 * 60 * 60;
    private const int HashLengte = 32;
    private readonly string verbinding;
    private readonly string instelcodePad;
    private readonly string modusPad;
    private readonly object eersteSlot = new();
    private volatile bool accountsAan;
    private static readonly byte[] DummyZout = RandomNumberGenerator.GetBytes(16);
    private static readonly byte[] DummyHash = Rfc2898DeriveBytes.Pbkdf2("ongeldig-wachtwoord-dummy", DummyZout, PbkdfRondes, HashAlgorithmName.SHA256, HashLengte);

    public GebruikersOpslag(string dataMap)
    {
        Directory.CreateDirectory(dataMap);
        var db = Path.Combine(dataMap, "gebruikers.db");
        verbinding = new SqliteConnectionStringBuilder { DataSource = db, Mode = SqliteOpenMode.ReadWriteCreate, Pooling = false, ForeignKeys = true }.ToString();
        instelcodePad = Path.Combine(dataMap, "gebruikers-instelcode.txt");
        modusPad = Path.Combine(dataMap, "gebruikers-modus.txt");
        using (var c = Open())
        using (var cmd = c.CreateCommand())
        {
            cmd.CommandText = """
                PRAGMA journal_mode=WAL;
                CREATE TABLE IF NOT EXISTS gebruikers (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    naam TEXT NOT NULL COLLATE NOCASE UNIQUE,
                    zout BLOB NOT NULL,
                    hash BLOB NOT NULL,
                    rol TEXT NOT NULL CHECK (rol IN ('beheerder', 'gebruiker')),
                    aangemaakt INTEGER NOT NULL
                );
                CREATE TABLE IF NOT EXISTS sessies (
                    hash BLOB PRIMARY KEY,
                    gebruiker_id INTEGER NOT NULL REFERENCES gebruikers(id) ON DELETE CASCADE,
                    laatst_gebruikt INTEGER NOT NULL
                );
                CREATE TABLE IF NOT EXISTS api_sleutels (
                    id TEXT PRIMARY KEY,
                    gebruiker_id INTEGER NOT NULL REFERENCES gebruikers(id) ON DELETE CASCADE,
                    hash BLOB NOT NULL UNIQUE,
                    naam TEXT NOT NULL,
                    scope TEXT,
                    aangemaakt INTEGER NOT NULL,
                    ingetrokken INTEGER
                );
                CREATE TABLE IF NOT EXISTS bewaard (
                    gebruiker_id INTEGER NOT NULL REFERENCES gebruikers(id) ON DELETE CASCADE,
                    message_id TEXT NOT NULL,
                    aangemaakt INTEGER NOT NULL,
                    PRIMARY KEY (gebruiker_id, message_id)
                );
                CREATE TABLE IF NOT EXISTS voorkeuren (
                    gebruiker_id INTEGER PRIMARY KEY REFERENCES gebruikers(id) ON DELETE CASCADE,
                    weergave TEXT NOT NULL,
                    release TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS plugin_voorkeuren (
                    gebruiker_id INTEGER NOT NULL REFERENCES gebruikers(id) ON DELETE CASCADE,
                    plugin_id TEXT NOT NULL,
                    waarden TEXT NOT NULL,
                    PRIMARY KEY (gebruiker_id, plugin_id)
                );
                CREATE TABLE IF NOT EXISTS steam_sleutels (
                    gebruiker_id INTEGER PRIMARY KEY REFERENCES gebruikers(id) ON DELETE CASCADE,
                    sleutel TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS filterprofielen (gebruiker_id INTEGER PRIMARY KEY REFERENCES gebruikers(id) ON DELETE CASCADE, json TEXT NOT NULL);
                CREATE TABLE IF NOT EXISTS aanmeldpogingen (
                    naam TEXT NOT NULL,
                    adres TEXT NOT NULL,
                    aantal INTEGER NOT NULL,
                    geblokkeerd_tot INTEGER NOT NULL,
                    PRIMARY KEY (naam, adres)
                );
                """;
            cmd.ExecuteNonQuery();
            cmd.CommandText = "SELECT EXISTS(SELECT 1 FROM gebruikers)";
            var heeftGebruikers = Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture) != 0;
            // Een MSI-keuze voor meerdere gebruikers bepaalt de eerste setup, maar zet het aanmelden pas
            // aan nadat het eerste beheerdersaccount bestaat.
            accountsAan = heeftGebruikers && (File.Exists(modusPad)
                ? File.ReadAllText(modusPad).Trim() switch { "meerdere" => true, "een" => false, _ => true }
                : true);
            if (!heeftGebruikers) MaakInstelcodeAlsOntbreekt();
            else VerwijderInstelcode();
        }
        BeveiligBestand(db);
    }

    public bool AccountsAan => accountsAan;

    public void ZetAccountsAan(bool aan)
    {
        lock (eersteSlot)
        {
            if (aan)
            {
                using var c = Open();
                using var cmd = c.CreateCommand();
                cmd.CommandText = "SELECT EXISTS(SELECT 1 FROM gebruikers WHERE rol='beheerder')";
                if (Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture) == 0)
                    throw new InvalidOperationException("Maak eerst een beheerdersaccount aan.");
            }
            BewaarModus(aan);
            accountsAan = aan;
        }
    }

    private void BewaarModus(bool aan)
    {
        var tijdelijk = modusPad + ".nieuw";
        File.WriteAllText(tijdelijk, aan ? "meerdere" : "een");
        File.Move(tijdelijk, modusPad, overwrite: true);
        if (OperatingSystem.IsWindows() && Microsoft.Extensions.Hosting.WindowsServices.WindowsServiceHelpers.IsWindowsService())
        {
            var acl = new FileInfo(modusPad).GetAccessControl();
            acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier("S-1-5-32-545"), FileSystemRights.Read, AccessControlType.Allow));
            new FileInfo(modusPad).SetAccessControl(acl);
        }
        BeveiligBestand(modusPad);
    }

    public SqliteConnection Open()
    {
        var c = new SqliteConnection(verbinding);
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "PRAGMA busy_timeout=10000; PRAGMA foreign_keys=ON;";
        cmd.ExecuteNonQuery();
        return c;
    }

    public bool InstelcodeGeldig(string? code)
    {
        if (string.IsNullOrWhiteSpace(code) || !File.Exists(instelcodePad)) return false;
        try
        {
            var verwacht = Encoding.ASCII.GetBytes(File.ReadAllText(instelcodePad).Trim());
            var ontvangen = Encoding.ASCII.GetBytes(code.Trim());
            try { return verwacht.Length == ontvangen.Length && CryptographicOperations.FixedTimeEquals(verwacht, ontvangen); }
            finally { CryptographicOperations.ZeroMemory(verwacht); CryptographicOperations.ZeroMemory(ontvangen); }
        }
        catch (IOException) { return false; }
    }

    /// <summary>Alleen voor de expliciete installatie-uitvoer; nooit opnemen in API-antwoorden.</summary>
    public string? LeesInstelcodeVoorConsole()
    {
        if (accountsAan || !File.Exists(instelcodePad)) return null;
        try { return File.ReadAllText(instelcodePad).Trim(); }
        catch (IOException) { return null; }
    }

    public static bool IsLokaal(IPAddress? adres) => adres is null || IPAddress.IsLoopback(adres);

    public GebruikerResultaat EersteGebruiker(string naam, string wachtwoord, IPAddress? adres, string? code,
        IEnumerable<string> bewaardeSpots, ReleaseVoorkeur standaardRelease, JsonElement? weergave = null)
    {
        if (!NaamGeldig(naam) || !WachtwoordGeldig(wachtwoord)) return new(null, "Naam of wachtwoord is ongeldig.");
        if (!IsLokaal(adres) && !InstelcodeGeldig(code)) return new(null, "Een geldige eenmalige instelcode is vereist.");
        lock (eersteSlot)
        {
            using var c = Open();
            using var tx = c.BeginTransaction();
            using var tel = c.CreateCommand();
            tel.Transaction = tx;
            tel.CommandText = "SELECT COUNT(*) FROM gebruikers";
            if (Convert.ToInt32(tel.ExecuteScalar(), CultureInfo.InvariantCulture) != 0) return new(null, "Het eerste account bestaat al.");
            var gebruiker = VoegGebruikerToe(c, tx, naam.Trim(), wachtwoord, "beheerder");
            using (var pref = c.CreateCommand())
            {
                pref.Transaction = tx;
                pref.CommandText = "INSERT INTO voorkeuren (gebruiker_id, weergave, release) VALUES ($id, $w, $r)";
                pref.Parameters.AddWithValue("$id", gebruiker.Id);
                pref.Parameters.AddWithValue("$w", weergave?.GetRawText() ?? "{}");
                pref.Parameters.AddWithValue("$r", JsonSerializer.Serialize(standaardRelease, ServerJson.Default.ReleaseVoorkeur));
                pref.ExecuteNonQuery();
            }
            BewaarIds(c, tx, gebruiker.Id, bewaardeSpots);
            tx.Commit();
            accountsAan = true;
            BewaarModus(true);
            VerwijderInstelcode();
            return new(gebruiker, null);
        }
    }

    public static bool NaamGeldig(string? naam) => !string.IsNullOrWhiteSpace(naam) && naam.Trim().Length <= 64 && !naam.Any(char.IsControl);
    public static bool WachtwoordGeldig(string? wachtwoord) => wachtwoord is { Length: >= 10 and <= 1024 };

    private static Gebruiker VoegGebruikerToe(SqliteConnection c, SqliteTransaction tx, string naam, string wachtwoord, string rol)
    {
        var zout = RandomNumberGenerator.GetBytes(16);
        var hash = HashWachtwoord(wachtwoord, zout);
        try
        {
            using var cmd = c.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "INSERT INTO gebruikers (naam, zout, hash, rol, aangemaakt) VALUES ($naam, $zout, $hash, $rol, $nu); SELECT last_insert_rowid();";
            cmd.Parameters.AddWithValue("$naam", naam);
            cmd.Parameters.AddWithValue("$zout", zout);
            cmd.Parameters.AddWithValue("$hash", hash);
            cmd.Parameters.AddWithValue("$rol", rol);
            cmd.Parameters.AddWithValue("$nu", Nu());
            var id = Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
            return new(id, naam, rol);
        }
        finally { CryptographicOperations.ZeroMemory(zout); CryptographicOperations.ZeroMemory(hash); }
    }

    public GebruikerResultaat VoegToe(string naam, string wachtwoord, string rol)
    {
        if (!NaamGeldig(naam) || !WachtwoordGeldig(wachtwoord) || rol is not ("beheerder" or "gebruiker"))
            return new(null, "Naam, rol of wachtwoord is ongeldig.");
        using var c = Open();
        using var tx = c.BeginTransaction();
        try
        {
            var gebruiker = VoegGebruikerToe(c, tx, naam.Trim(), wachtwoord, rol);
            using var pref = c.CreateCommand();
            pref.Transaction = tx;
            pref.CommandText = "INSERT INTO voorkeuren (gebruiker_id, weergave, release) VALUES ($id, '{}', $r)";
            pref.Parameters.AddWithValue("$id", gebruiker.Id);
            pref.Parameters.AddWithValue("$r", JsonSerializer.Serialize(new ReleaseVoorkeur(), ServerJson.Default.ReleaseVoorkeur));
            pref.ExecuteNonQuery();
            tx.Commit();
            return new(gebruiker, null);
        }
        catch (SqliteException e) when (e.SqliteErrorCode == 19) { return new(null, "Deze naam is al in gebruik."); }
    }

    public List<GebruikerInfo> LijstGebruikers()
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT id, naam, rol FROM gebruikers ORDER BY naam COLLATE NOCASE";
        using var r = cmd.ExecuteReader();
        var lijst = new List<GebruikerInfo>();
        while (r.Read()) lijst.Add(new(r.GetInt64(0), r.GetString(1), r.GetString(2)));
        return lijst;
    }

    public GebruikerResultaat WijzigGebruiker(long id, GebruikerWijziging wijziging)
    {
        if (wijziging.Naam is { } naam && !NaamGeldig(naam) || wijziging.Wachtwoord is { } wachtwoord && !WachtwoordGeldig(wachtwoord)
            || wijziging.Rol is { } rol && rol is not ("beheerder" or "gebruiker")) return new(null, "Naam, rol of wachtwoord is ongeldig.");
        using var c = Open();
        using var tx = c.BeginTransaction();
        using var lees = c.CreateCommand();
        lees.Transaction = tx;
        lees.CommandText = "SELECT naam, zout, hash, rol FROM gebruikers WHERE id=$id";
        lees.Parameters.AddWithValue("$id", id);
        using var r = lees.ExecuteReader();
        if (!r.Read()) return new(null, "Gebruiker niet gevonden.");
        var huidig = new Gebruiker(id, r.GetString(0), r.GetString(3));
        var zout = (byte[])r[1]; var oudeHash = (byte[])r[2];
        r.Close();
        var nieuweRol = wijziging.Rol ?? huidig.Rol;
        if (huidig.Rol == "beheerder" && nieuweRol != "beheerder" && AantalBeheerders(c, tx) <= 1) return new(null, "De laatste beheerder kan niet worden gedegradeerd.");
        var nieuweNaam = wijziging.Naam?.Trim() ?? huidig.Naam;
        byte[]? nieuwZout = null; byte[]? nieuwHash = null;
        if (wijziging.Wachtwoord is { } nieuwWachtwoord)
        {
            nieuwZout = RandomNumberGenerator.GetBytes(16);
            nieuwHash = HashWachtwoord(nieuwWachtwoord, nieuwZout);
        }
        try
        {
            using var cmd = c.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "UPDATE gebruikers SET naam=$naam, rol=$rol, zout=COALESCE($zout,zout), hash=COALESCE($hash,hash) WHERE id=$id";
            cmd.Parameters.AddWithValue("$id", id); cmd.Parameters.AddWithValue("$naam", nieuweNaam); cmd.Parameters.AddWithValue("$rol", nieuweRol);
            cmd.Parameters.AddWithValue("$zout", (object?)nieuwZout ?? DBNull.Value); cmd.Parameters.AddWithValue("$hash", (object?)nieuwHash ?? DBNull.Value);
            cmd.ExecuteNonQuery();
            if (nieuwHash is not null)
            {
                using var sessies = c.CreateCommand(); sessies.Transaction = tx;
                sessies.CommandText = "DELETE FROM sessies WHERE gebruiker_id=$id"; sessies.Parameters.AddWithValue("$id", id); sessies.ExecuteNonQuery();
            }
            tx.Commit();
            return new(new(id, nieuweNaam, nieuweRol), null);
        }
        catch (SqliteException e) when (e.SqliteErrorCode == 19) { return new(null, "Deze naam is al in gebruik."); }
        finally
        {
            CryptographicOperations.ZeroMemory(zout); CryptographicOperations.ZeroMemory(oudeHash);
            if (nieuwZout is not null) CryptographicOperations.ZeroMemory(nieuwZout);
            if (nieuwHash is not null) CryptographicOperations.ZeroMemory(nieuwHash);
        }
    }

    public string? VerwijderGebruiker(long id)
    {
        using var c = Open(); using var tx = c.BeginTransaction();
        using var lees = c.CreateCommand(); lees.Transaction = tx;
        lees.CommandText = "SELECT rol FROM gebruikers WHERE id=$id"; lees.Parameters.AddWithValue("$id", id);
        var rol = lees.ExecuteScalar() as string;
        if (rol is null) return "Gebruiker niet gevonden.";
        if (rol == "beheerder" && AantalBeheerders(c, tx) <= 1) return "De laatste beheerder kan niet worden verwijderd.";
        using var verwijder = c.CreateCommand(); verwijder.Transaction = tx;
        verwijder.CommandText = "DELETE FROM gebruikers WHERE id=$id"; verwijder.Parameters.AddWithValue("$id", id); verwijder.ExecuteNonQuery();
        tx.Commit(); return null;
    }

    private static int AantalBeheerders(SqliteConnection c, SqliteTransaction? tx)
    {
        using var cmd = c.CreateCommand(); cmd.Transaction = tx;
        cmd.CommandText = "SELECT COUNT(*) FROM gebruikers WHERE rol='beheerder'";
        return Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    public AanmeldResultaat Aanmelden(string? naam, string? wachtwoord, IPAddress? adres)
    {
        var naamSleutel = (naam ?? "").Trim().ToLowerInvariant();
        var adresSleutel = adres?.ToString() ?? "onbekend";
        using var c = Open();
        using (var check = c.CreateCommand())
        {
            check.CommandText = "SELECT geblokkeerd_tot FROM aanmeldpogingen WHERE naam=$n AND adres=$a";
            check.Parameters.AddWithValue("$n", naamSleutel); check.Parameters.AddWithValue("$a", adresSleutel);
            var blok = check.ExecuteScalar();
            if (blok is not null && Convert.ToInt64(blok, CultureInfo.InvariantCulture) > Nu())
                return new(null, null, (int)Math.Ceiling((Convert.ToInt64(blok, CultureInfo.InvariantCulture) - Nu()) / (double)TimeSpan.TicksPerSecond));
        }
        Gebruiker? gebruiker = null; byte[] zout = DummyZout; byte[] opgeslagenHash = DummyHash;
        using (var cmd = c.CreateCommand())
        {
            cmd.CommandText = "SELECT id, naam, rol, zout, hash FROM gebruikers WHERE naam=$n COLLATE NOCASE";
            cmd.Parameters.AddWithValue("$n", (naam ?? "").Trim());
            using var r = cmd.ExecuteReader();
            if (r.Read()) { gebruiker = new(r.GetInt64(0), r.GetString(1), r.GetString(2)); zout = (byte[])r[3]; opgeslagenHash = (byte[])r[4]; }
        }
        var kandidaat = HashWachtwoord(wachtwoord ?? "", zout);
        var goed = gebruiker is not null && wachtwoord is not null && CryptographicOperations.FixedTimeEquals(kandidaat, opgeslagenHash);
        if (zout != DummyZout) { CryptographicOperations.ZeroMemory(zout); CryptographicOperations.ZeroMemory(opgeslagenHash); }
        CryptographicOperations.ZeroMemory(kandidaat);
        using var poging = c.CreateCommand();
        if (goed)
        {
            poging.CommandText = "DELETE FROM aanmeldpogingen WHERE naam=$n AND adres=$a";
            poging.Parameters.AddWithValue("$n", naamSleutel); poging.Parameters.AddWithValue("$a", adresSleutel); poging.ExecuteNonQuery();
            return new(gebruiker, NieuwSessie(gebruiker!.Id), null);
        }
        poging.CommandText = """
            INSERT INTO aanmeldpogingen (naam, adres, aantal, geblokkeerd_tot) VALUES ($n, $a, 1, 0)
            ON CONFLICT(naam, adres) DO UPDATE SET aantal=aantal+1,
              geblokkeerd_tot=CASE WHEN aantal+1 < 5 THEN 0 ELSE $nu + MIN(3600, 30 * (1 << MIN(7, aantal+1-5))) * 10000000 END
            RETURNING aantal, geblokkeerd_tot
            """;
        poging.Parameters.AddWithValue("$n", naamSleutel); poging.Parameters.AddWithValue("$a", adresSleutel); poging.Parameters.AddWithValue("$nu", Nu());
        using var uit = poging.ExecuteReader(); uit.Read();
        var aantal = uit.GetInt32(0); var tot = uit.GetInt64(1);
        return new(null, null, aantal >= 5 ? (int)Math.Max(1, Math.Ceiling((tot - Nu()) / (double)TimeSpan.TicksPerSecond)) : null);
    }

    public string NieuwSessie(long gebruikerId)
    {
        var token = NieuwToken(); var hash = HashToken(token);
        try
        {
            using var c = Open(); using var cmd = c.CreateCommand();
            cmd.CommandText = "INSERT INTO sessies (hash, gebruiker_id, laatst_gebruikt) VALUES ($h,$u,$n)";
            cmd.Parameters.AddWithValue("$h", hash); cmd.Parameters.AddWithValue("$u", gebruikerId); cmd.Parameters.AddWithValue("$n", Nu()); cmd.ExecuteNonQuery();
            return token;
        }
        finally { CryptographicOperations.ZeroMemory(hash); }
    }

    public GebruikerSessie? VerifieerAanvraag(string? sessieToken, string? apiToken)
    {
        if (!string.IsNullOrEmpty(sessieToken))
        {
            var hash = HashToken(sessieToken);
            try
            {
                using var c = Open(); using var cmd = c.CreateCommand();
                cmd.CommandText = "SELECT u.id,u.naam,u.rol,s.laatst_gebruikt FROM sessies s JOIN gebruikers u ON u.id=s.gebruiker_id WHERE s.hash=$h";
                cmd.Parameters.AddWithValue("$h", hash);
                using var r = cmd.ExecuteReader();
                if (r.Read())
                {
                    var id = r.GetInt64(0); var gebruiker = new Gebruiker(id, r.GetString(1), r.GetString(2)); var laatst = r.GetInt64(3); r.Close();
                    if (Nu() - laatst > SessieLevensduurSeconden * TimeSpan.TicksPerSecond)
                    {
                        using var wis = c.CreateCommand(); wis.CommandText = "DELETE FROM sessies WHERE hash=$h"; wis.Parameters.AddWithValue("$h", hash); wis.ExecuteNonQuery();
                    }
                    else
                    {
                        using var werk = c.CreateCommand(); werk.CommandText = "UPDATE sessies SET laatst_gebruikt=$n WHERE hash=$h";
                        werk.Parameters.AddWithValue("$n", Nu()); werk.Parameters.AddWithValue("$h", hash); werk.ExecuteNonQuery();
                        return new(gebruiker, false, hash);
                    }
                }
            }
            finally { /* The hash is retained in the request context for logout. */ }
        }
        if (string.IsNullOrEmpty(apiToken)) return null;
        var apiHash = HashToken(apiToken);
        try
        {
            using var c = Open(); using var cmd = c.CreateCommand();
            cmd.CommandText = "SELECT u.id,u.naam,u.rol,k.scope FROM api_sleutels k JOIN gebruikers u ON u.id=k.gebruiker_id WHERE k.hash=$h AND k.ingetrokken IS NULL";
            cmd.Parameters.AddWithValue("$h", apiHash);
            using var r = cmd.ExecuteReader();
            return r.Read() ? new(new(r.GetInt64(0), r.GetString(1), r.GetString(2)), true, null, r.IsDBNull(3) ? null : r.GetString(3)) : null;
        }
        finally { CryptographicOperations.ZeroMemory(apiHash); }
    }

    public void SluitSessie(byte[]? hash)
    {
        if (hash is null) return;
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "DELETE FROM sessies WHERE hash=$h"; cmd.Parameters.AddWithValue("$h", hash); cmd.ExecuteNonQuery();
    }

    public void SluitAlleSessies()
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "DELETE FROM sessies";
        cmd.ExecuteNonQuery();
    }

    public ApiSleutelEenmalig NieuweApiSleutel(long gebruikerId, string? naam, string? scope = null)
    {
        var label = string.IsNullOrWhiteSpace(naam) ? "Externe speler" : naam.Trim();
        if (label.Length > 80 || label.Any(char.IsControl)) throw new ArgumentException("De naam van de sleutel is ongeldig.");
        var id = Guid.NewGuid().ToString("N"); var secret = NieuwToken(); var hash = HashToken(secret);
        try
        {
            using var c = Open(); using var cmd = c.CreateCommand();
            cmd.CommandText = "INSERT INTO api_sleutels (id,gebruiker_id,hash,naam,scope,aangemaakt) VALUES ($id,$u,$h,$n,$s,$nu)";
            cmd.Parameters.AddWithValue("$id", id); cmd.Parameters.AddWithValue("$u", gebruikerId); cmd.Parameters.AddWithValue("$h", hash);
            cmd.Parameters.AddWithValue("$n", label); cmd.Parameters.AddWithValue("$s", (object?)scope ?? DBNull.Value); cmd.Parameters.AddWithValue("$nu", Nu()); cmd.ExecuteNonQuery();
            return new(id, label, secret);
        }
        finally { CryptographicOperations.ZeroMemory(hash); }
    }

    public ApiSleutelEenmalig VervangBibliotheekSleutel(long gebruikerId, string nzbId)
    {
        var scope = "bibliotheek:" + nzbId;
        using (var c = Open()) using (var cmd = c.CreateCommand())
        {
            cmd.CommandText = "UPDATE api_sleutels SET ingetrokken=$n WHERE gebruiker_id=$u AND scope=$s AND ingetrokken IS NULL";
            cmd.Parameters.AddWithValue("$n", Nu()); cmd.Parameters.AddWithValue("$u", gebruikerId); cmd.Parameters.AddWithValue("$s", scope); cmd.ExecuteNonQuery();
        }
        return NieuweApiSleutel(gebruikerId, "Bibliotheekbestand", scope);
    }

    public void TrekBibliotheekSleutelIn(long gebruikerId, string nzbId)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "UPDATE api_sleutels SET ingetrokken=$n WHERE gebruiker_id=$u AND scope=$s AND ingetrokken IS NULL";
        cmd.Parameters.AddWithValue("$n", Nu()); cmd.Parameters.AddWithValue("$u", gebruikerId); cmd.Parameters.AddWithValue("$s", "bibliotheek:" + nzbId); cmd.ExecuteNonQuery();
    }

    public void TrekPluginBibliotheekSleutelIn(long gebruikerId, string nzbId, string pluginId)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "UPDATE api_sleutels SET ingetrokken=$n WHERE gebruiker_id=$u AND scope=$s AND ingetrokken IS NULL";
        cmd.Parameters.AddWithValue("$n", Nu()); cmd.Parameters.AddWithValue("$u", gebruikerId);
        cmd.Parameters.AddWithValue("$s", $"bibliotheek:{nzbId}:plugin:{pluginId}"); cmd.ExecuteNonQuery();
    }

    public void TrekPluginBibliotheekSleutelsIn(string pluginId)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "UPDATE api_sleutels SET ingetrokken=$n WHERE scope LIKE $s AND ingetrokken IS NULL";
        cmd.Parameters.AddWithValue("$n", Nu()); cmd.Parameters.AddWithValue("$s", "%:plugin:" + pluginId); cmd.ExecuteNonQuery();
    }

    public List<ApiSleutelInfo> LijstSleutels(long gebruikerId)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT id,naam,aangemaakt FROM api_sleutels WHERE gebruiker_id=$u AND ingetrokken IS NULL ORDER BY aangemaakt DESC";
        cmd.Parameters.AddWithValue("$u", gebruikerId); using var r = cmd.ExecuteReader(); var lijst = new List<ApiSleutelInfo>();
        while (r.Read()) lijst.Add(new(r.GetString(0), r.GetString(1), DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(2))));
        return lijst;
    }

    public bool TrekSleutelIn(long gebruikerId, string id)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "UPDATE api_sleutels SET ingetrokken=$n WHERE id=$id AND gebruiker_id=$u AND ingetrokken IS NULL";
        cmd.Parameters.AddWithValue("$n", Nu()); cmd.Parameters.AddWithValue("$id", id); cmd.Parameters.AddWithValue("$u", gebruikerId);
        return cmd.ExecuteNonQuery() > 0;
    }

    public List<string> BewaardeIds(long gebruikerId)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT message_id FROM bewaard WHERE gebruiker_id=$u ORDER BY aangemaakt DESC,message_id";
        cmd.Parameters.AddWithValue("$u", gebruikerId); using var r = cmd.ExecuteReader(); var ids = new List<string>();
        while (r.Read()) ids.Add(r.GetString(0)); return ids;
    }

    public void ZetBewaard(long gebruikerId, string messageId, bool bewaren)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = bewaren
            ? "INSERT INTO bewaard (gebruiker_id,message_id,aangemaakt) VALUES ($u,$m,$n) ON CONFLICT(gebruiker_id,message_id) DO NOTHING"
            : "DELETE FROM bewaard WHERE gebruiker_id=$u AND message_id=$m";
        cmd.Parameters.AddWithValue("$u", gebruikerId); cmd.Parameters.AddWithValue("$m", messageId); cmd.Parameters.AddWithValue("$n", Nu()); cmd.ExecuteNonQuery();
    }

    private static void BewaarIds(SqliteConnection c, SqliteTransaction tx, long userId, IEnumerable<string> ids)
    {
        using var cmd = c.CreateCommand(); cmd.Transaction = tx;
        cmd.CommandText = "INSERT OR IGNORE INTO bewaard (gebruiker_id,message_id,aangemaakt) VALUES ($u,$m,$n)";
        var u = cmd.Parameters.Add("$u", SqliteType.Integer); var m = cmd.Parameters.Add("$m", SqliteType.Text); var n = cmd.Parameters.Add("$n", SqliteType.Integer);
        foreach (var id in ids.Where(x => !string.IsNullOrWhiteSpace(x) && x.Length <= 250).Distinct(StringComparer.Ordinal))
        { u.Value = userId; m.Value = id; n.Value = Nu(); cmd.ExecuteNonQuery(); }
    }

    public GebruikersVoorkeuren LeesVoorkeuren(long gebruikerId)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT weergave,release FROM voorkeuren WHERE gebruiker_id=$u"; cmd.Parameters.AddWithValue("$u", gebruikerId);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return new(JsonDocument.Parse("{}").RootElement.Clone(), new ReleaseVoorkeur());
        using var doc = JsonDocument.Parse(r.GetString(0));
        var release = JsonSerializer.Deserialize(r.GetString(1), ServerJson.Default.ReleaseVoorkeur) ?? new ReleaseVoorkeur();
        return new(doc.RootElement.Clone(), release);
    }

    public void BewaarVoorkeuren(long gebruikerId, GebruikersVoorkeurenWijziging waarden)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "INSERT INTO voorkeuren (gebruiker_id,weergave,release) VALUES ($u,$w,$r) ON CONFLICT(gebruiker_id) DO UPDATE SET weergave=excluded.weergave,release=excluded.release";
        cmd.Parameters.AddWithValue("$u", gebruikerId); cmd.Parameters.AddWithValue("$w", waarden.Weergave.GetRawText());
        cmd.Parameters.AddWithValue("$r", JsonSerializer.Serialize(waarden.Release, ServerJson.Default.ReleaseVoorkeur)); cmd.ExecuteNonQuery();
    }

    public Dictionary<string, JsonElement> LeesPluginVoorkeuren(long gebruikerId, string pluginId)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT waarden FROM plugin_voorkeuren WHERE gebruiker_id=$u AND plugin_id=$p";
        cmd.Parameters.AddWithValue("$u", gebruikerId); cmd.Parameters.AddWithValue("$p", pluginId);
        return cmd.ExecuteScalar() is string json
            ? JsonSerializer.Deserialize(json, ServerJson.Default.DictionaryStringJsonElement) ?? []
            : [];
    }

    public void BewaarPluginVoorkeuren(long gebruikerId, string pluginId, Dictionary<string, JsonElement> waarden)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "INSERT INTO plugin_voorkeuren(gebruiker_id,plugin_id,waarden) VALUES($u,$p,$w) ON CONFLICT(gebruiker_id,plugin_id) DO UPDATE SET waarden=excluded.waarden";
        cmd.Parameters.AddWithValue("$u", gebruikerId); cmd.Parameters.AddWithValue("$p", pluginId);
        cmd.Parameters.AddWithValue("$w", JsonSerializer.Serialize(waarden, ServerJson.Default.DictionaryStringJsonElement)); cmd.ExecuteNonQuery();
    }

    public string? LeesSteamSleutel(long gebruikerId)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT sleutel FROM steam_sleutels WHERE gebruiker_id=$u";
        cmd.Parameters.AddWithValue("$u", gebruikerId);
        return cmd.ExecuteScalar() as string;
    }

    public void BewaarSteamSleutel(long gebruikerId, string? sleutel)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        if (string.IsNullOrWhiteSpace(sleutel))
        {
            cmd.CommandText = "DELETE FROM steam_sleutels WHERE gebruiker_id=$u";
        }
        else
        {
            cmd.CommandText = "INSERT INTO steam_sleutels(gebruiker_id,sleutel) VALUES($u,$s) ON CONFLICT(gebruiker_id) DO UPDATE SET sleutel=excluded.sleutel";
            cmd.Parameters.AddWithValue("$s", sleutel.Trim());
        }
        cmd.Parameters.AddWithValue("$u", gebruikerId);
        cmd.ExecuteNonQuery();
    }

    public FilterProfielen LeesFilterProfielen(long uid){using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="SELECT json FROM filterprofielen WHERE gebruiker_id=$u";cmd.Parameters.AddWithValue("$u",uid);var json=cmd.ExecuteScalar() as string;return json is null?new(null,[]):JsonSerializer.Deserialize(json,ServerJson.Default.FilterProfielen)??new(null,[]);}
    public bool BewaarFilterProfielen(long uid,FilterProfielen waarden)
    {
        if(waarden.Profielen is null||waarden.Profielen.Count>30||waarden.ActiefId is {Length:>100}||waarden.Profielen.Any(p=>p is null||string.IsNullOrWhiteSpace(p.Id)||p.Id.Length>100||string.IsNullOrWhiteSpace(p.Naam)||p.Naam.Length>60||p.Categorie is <0 or >3||p.Sub?.Length>500||p.Poster?.Length>250||p.Veld is not(null or "titel" or "spotter" or "acteur")||p.Jaar?.Length>20||p.Sorteer is not(null or "datum" or "titel" or "grootte" or "afzender" or "score")||p.MinimumCijfer is <0 or >10)||waarden.Profielen.Select(p=>p.Id).Distinct(StringComparer.Ordinal).Count()!=waarden.Profielen.Count||waarden.ActiefId is not null&&!waarden.Profielen.Any(p=>p.Id==waarden.ActiefId))return false;
        using var c=Open();using var cmd=c.CreateCommand();cmd.CommandText="INSERT INTO filterprofielen(gebruiker_id,json) VALUES($u,$j) ON CONFLICT(gebruiker_id) DO UPDATE SET json=excluded.json";cmd.Parameters.AddWithValue("$u",uid);cmd.Parameters.AddWithValue("$j",JsonSerializer.Serialize(waarden,ServerJson.Default.FilterProfielen));cmd.ExecuteNonQuery();return true;
    }

    public bool WachtwoordWijzigen(long gebruikerId, string oud, string nieuw)
    {
        if (!WachtwoordGeldig(nieuw)) return false;
        using var c = Open();
        byte[] zout; byte[] hash;
        using (var cmd = c.CreateCommand())
        {
            cmd.CommandText = "SELECT zout,hash FROM gebruikers WHERE id=$u"; cmd.Parameters.AddWithValue("$u", gebruikerId);
            using var r = cmd.ExecuteReader(); if (!r.Read()) return false; zout = (byte[])r[0]; hash = (byte[])r[1];
        }
        var kandidaat = HashWachtwoord(oud, zout); var goed = CryptographicOperations.FixedTimeEquals(kandidaat, hash);
        CryptographicOperations.ZeroMemory(kandidaat);
        if (!goed) { CryptographicOperations.ZeroMemory(zout); CryptographicOperations.ZeroMemory(hash); return false; }
        var nieuwZout = RandomNumberGenerator.GetBytes(16); var nieuwHash = HashWachtwoord(nieuw, nieuwZout);
        try
        {
            using var tx = c.BeginTransaction();
            using var update = c.CreateCommand(); update.Transaction = tx;
            update.CommandText = "UPDATE gebruikers SET zout=$z,hash=$h WHERE id=$u";
            update.Parameters.AddWithValue("$z", nieuwZout); update.Parameters.AddWithValue("$h", nieuwHash); update.Parameters.AddWithValue("$u", gebruikerId); update.ExecuteNonQuery();
            using var delete = c.CreateCommand(); delete.Transaction = tx; delete.CommandText = "DELETE FROM sessies WHERE gebruiker_id=$u"; delete.Parameters.AddWithValue("$u", gebruikerId); delete.ExecuteNonQuery();
            tx.Commit(); return true;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(zout); CryptographicOperations.ZeroMemory(hash);
            CryptographicOperations.ZeroMemory(nieuwZout); CryptographicOperations.ZeroMemory(nieuwHash);
        }
    }

    public bool HerstelWachtwoord(string naam, string nieuw)
    {
        if (!WachtwoordGeldig(nieuw)) return false;
        using var c = Open();
        using var tx = c.BeginTransaction();
        using var lees = c.CreateCommand(); lees.Transaction = tx;
        lees.CommandText = "SELECT id FROM gebruikers WHERE naam=$n COLLATE NOCASE"; lees.Parameters.AddWithValue("$n", naam.Trim());
        if (lees.ExecuteScalar() is not long id) return false;
        var zout = RandomNumberGenerator.GetBytes(16); var hash = HashWachtwoord(nieuw, zout);
        try
        {
            using var wijzig = c.CreateCommand(); wijzig.Transaction = tx;
            wijzig.CommandText = "UPDATE gebruikers SET zout=$z,hash=$h WHERE id=$u";
            wijzig.Parameters.AddWithValue("$z", zout); wijzig.Parameters.AddWithValue("$h", hash); wijzig.Parameters.AddWithValue("$u", id); wijzig.ExecuteNonQuery();
            using var sessies = c.CreateCommand(); sessies.Transaction = tx;
            sessies.CommandText = "DELETE FROM sessies WHERE gebruiker_id=$u"; sessies.Parameters.AddWithValue("$u", id); sessies.ExecuteNonQuery();
            tx.Commit(); return true;
        }
        finally { CryptographicOperations.ZeroMemory(zout); CryptographicOperations.ZeroMemory(hash); }
    }

    public byte[]? ExporteerAccounts()
    {
        using var c = Open();
        using var cmd = c.CreateCommand(); cmd.CommandText = "SELECT id,naam,zout,hash,rol,aangemaakt FROM gebruikers ORDER BY id";
        using var r = cmd.ExecuteReader();
        var basis = new List<(long Id, string Naam, byte[] Zout, byte[] Hash, string Rol, long Aangemaakt)>();
        while (r.Read()) basis.Add((r.GetInt64(0), r.GetString(1), (byte[])r[2], (byte[])r[3], r.GetString(4), r.GetInt64(5)));
        if (basis.Count == 0) return null;
        r.Close();
        var gebruikers = new List<GebruikerExport>(basis.Count);
        foreach (var u in basis)
        {
            using var pref = c.CreateCommand(); pref.CommandText = "SELECT weergave,release FROM voorkeuren WHERE gebruiker_id=$u"; pref.Parameters.AddWithValue("$u", u.Id);
            using var pr = pref.ExecuteReader();
            var weergave = JsonDocument.Parse("{}").RootElement.Clone(); var release = new ReleaseVoorkeur();
            if (pr.Read())
            {
                using var doc = JsonDocument.Parse(pr.GetString(0)); weergave = doc.RootElement.Clone();
                release = JsonSerializer.Deserialize(pr.GetString(1), ServerJson.Default.ReleaseVoorkeur) ?? release;
            }
            pr.Close();
            var ids = BewaardeIds(u.Id);
            var pluginVoorkeuren = new Dictionary<string, Dictionary<string, JsonElement>>(StringComparer.Ordinal);
            using (var pv = c.CreateCommand())
            {
                pv.CommandText = "SELECT plugin_id, waarden FROM plugin_voorkeuren WHERE gebruiker_id=$u"; pv.Parameters.AddWithValue("$u", u.Id);
                using var rpv = pv.ExecuteReader();
                while (rpv.Read()) pluginVoorkeuren[rpv.GetString(0)] = JsonSerializer.Deserialize(rpv.GetString(1), ServerJson.Default.DictionaryStringJsonElement) ?? [];
            }
            gebruikers.Add(new(u.Id, u.Naam, u.Zout, u.Hash, u.Rol, u.Aangemaakt, weergave, release, ids, pluginVoorkeuren));
        }
        return JsonSerializer.SerializeToUtf8Bytes(new GebruikersExport(gebruikers), ServerJson.Default.GebruikersExport);
    }

    public void ImporteerAccounts(byte[]? json)
    {
        if (json is null || json.Length == 0) return;
        var lijst = ControleerAccountsImport(json).Gebruikers;
        using var c = Open(); using var tx = c.BeginTransaction();
        using (var wis = c.CreateCommand()) { wis.Transaction = tx; wis.CommandText = "DELETE FROM gebruikers"; wis.ExecuteNonQuery(); }
        foreach (var g in lijst)
        {
            using var user = c.CreateCommand(); user.Transaction = tx;
            user.CommandText = "INSERT INTO gebruikers (id,naam,zout,hash,rol,aangemaakt) VALUES ($id,$n,$z,$h,$r,$a)";
            user.Parameters.AddWithValue("$id", g.Id); user.Parameters.AddWithValue("$n", g.Naam.Trim()); user.Parameters.AddWithValue("$z", g.Zout); user.Parameters.AddWithValue("$h", g.Hash); user.Parameters.AddWithValue("$r", g.Rol); user.Parameters.AddWithValue("$a", g.Aangemaakt); user.ExecuteNonQuery();
            using var pref = c.CreateCommand(); pref.Transaction = tx;
            pref.CommandText = "INSERT INTO voorkeuren (gebruiker_id,weergave,release) VALUES ($u,$w,$r)";
            pref.Parameters.AddWithValue("$u", g.Id); pref.Parameters.AddWithValue("$w", g.Weergave.ValueKind == JsonValueKind.Undefined ? "{}" : g.Weergave.GetRawText());
            pref.Parameters.AddWithValue("$r", JsonSerializer.Serialize(g.Release, ServerJson.Default.ReleaseVoorkeur)); pref.ExecuteNonQuery();
            foreach (var (pluginId, waarden) in g.PluginVoorkeuren ?? [])
            {
                using var pv = c.CreateCommand(); pv.Transaction = tx;
                pv.CommandText = "INSERT INTO plugin_voorkeuren(gebruiker_id,plugin_id,waarden) VALUES($u,$p,$w)";
                pv.Parameters.AddWithValue("$u", g.Id); pv.Parameters.AddWithValue("$p", pluginId);
                pv.Parameters.AddWithValue("$w", JsonSerializer.Serialize(waarden, ServerJson.Default.DictionaryStringJsonElement)); pv.ExecuteNonQuery();
            }
            BewaarIds(c, tx, g.Id, g.Bewaard ?? []);
        }
        tx.Commit(); ZetAccountsAan(true); VerwijderInstelcode();
    }

    public GebruikersExport ControleerAccountsImport(byte[]? json)
    {
        if (json is null || json.Length == 0) return new GebruikersExport([]);
        GebruikersExport export;
        try { export = JsonSerializer.Deserialize(json, ServerJson.Default.GebruikersExport) ?? throw new InvalidDataException("De accountgegevens in de export zijn onleesbaar."); }
        catch (JsonException) { throw new InvalidDataException("De accountgegevens in de export zijn onleesbaar."); }
        var lijst = export.Gebruikers;
        if (lijst.Count == 0 || !lijst.Any(g => g.Rol == "beheerder")
            || lijst.Any(g => g is null || g.Id <= 0 || !NaamGeldig(g.Naam) || g.Rol is not ("beheerder" or "gebruiker") || g.Zout is not { Length: 16 } || g.Hash is not { Length: HashLengte } || g.Bewaard is null || g.Release is null)
            || lijst.Any(g => (g.PluginVoorkeuren?.Count ?? 0) > 100 || (g.PluginVoorkeuren ?? []).Any(p => !PluginPakket.GeldigId(p.Key) || p.Value.Count > 100 || p.Value.Any(v => v.Value.GetRawText().Length > 20_000)))
            || lijst.Select(g => g.Naam.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != lijst.Count
            || lijst.Select(g => g.Id).Distinct().Count() != lijst.Count)
            throw new InvalidDataException("De accountgegevens in de export zijn ongeldig.");
        return export;
    }

    private void MaakInstelcodeAlsOntbreekt()
    {
        if (File.Exists(instelcodePad)) return;
        var code = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        try
        {
            using var fs = new FileStream(instelcodePad, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            var bytes = Encoding.ASCII.GetBytes(code + Environment.NewLine); fs.Write(bytes); CryptographicOperations.ZeroMemory(bytes);
            BeveiligBestand(instelcodePad);
        }
        catch (IOException) { }
    }

    private void VerwijderInstelcode()
    {
        try { if (File.Exists(instelcodePad)) File.Delete(instelcodePad); } catch (IOException) { }
    }

    private static void BeveiligBestand(string path)
    {
        if (OperatingSystem.IsWindows()) return;
        try { File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static long Nu() => DateTimeOffset.UtcNow.ToUnixTimeSeconds() * TimeSpan.TicksPerSecond;
    private static byte[] HashWachtwoord(string wachtwoord, byte[] zout) => Rfc2898DeriveBytes.Pbkdf2(wachtwoord, zout, PbkdfRondes, HashAlgorithmName.SHA256, HashLengte);
    private static byte[] HashToken(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));
    private static string NieuwToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
