using NZBstreamer.Core.Instellingen;
using NZBstreamer.Core.Nntp;

namespace NZBstreamer.Server;

/// <summary>Console-inrichting voor nieuwe installaties. Gevoelige invoer wordt nooit naar uitvoer geschreven.</summary>
public sealed class InstallatieWizard
{
    private readonly TextReader invoer;
    private readonly TextWriter uitvoer;
    private readonly Func<string> leesGeheim;
    private readonly Func<VerbindingInstellingen, string?, Task<TestUitslag>> testVerbinding;
    private readonly Func<string, string?, Task<bool>> testTmdbSleutel;
    private readonly Func<string, string?, Task<bool>> testMdbListSleutel;

    public InstallatieWizard(TextReader invoer, TextWriter uitvoer, Func<string>? leesGeheim = null,
        Func<VerbindingInstellingen, string?, Task<TestUitslag>>? testVerbinding = null,
        Func<string, string?, Task<bool>>? testTmdbSleutel = null,
        Func<string, string?, Task<bool>>? testMdbListSleutel = null)
    {
        this.invoer = invoer;
        this.uitvoer = uitvoer;
        this.leesGeheim = leesGeheim ?? LeesGeheimVanConsole;
        this.testVerbinding = testVerbinding ?? ((v, w) => Verbindingen.TestAsync(v, w));
        this.testTmdbSleutel = testTmdbSleutel ?? TestTmdbSleutelAsync;
        this.testMdbListSleutel = testMdbListSleutel ?? TestMdbListSleutelAsync;
    }

    public async Task<int> UitvoerenAsync(string dataMap)
    {
        var opslag = new InstellingenOpslag(dataMap);
        var gebruikers = new GebruikersOpslag(dataMap);
        if (opslag.HeeftBestaandeInstellingen || gebruikers.AccountsAan)
        {
            uitvoer.WriteLine("Deze installatie bevat al instellingen of accounts. De wizard heeft niets gewijzigd.");
            return 1;
        }

        uitvoer.WriteLine("Welkom bij NZBstreamer. Je kunt later ontbrekende onderdelen instellen.");
        uitvoer.WriteLine("1. Eén gebruiker (alleen deze computer)  2. Meerdere gebruikers (aanmelden vereist)");
        var meerdere = Vraag("Kies 1 of 2: ") == "2";
        string? naam = null, wachtwoord = null;
        if (meerdere)
        {
            naam = Vraag("Beheerdersnaam: ");
            wachtwoord = VraagGeheim("Beheerderswachtwoord (invoer wordt verborgen): ");
            if (!GebruikersOpslag.NaamGeldig(naam) || !GebruikersOpslag.WachtwoordGeldig(wachtwoord))
            {
                uitvoer.WriteLine("De naam of het wachtwoord is ongeldig; het wachtwoord moet minimaal 10 tekens hebben.");
                return 2;
            }
        }

        uitvoer.WriteLine("Nieuwsserver (leeg adres slaat deze stap over):");
        var host = Vraag("Adres: ");
        var verbinding = new VerbindingInstellingen(
            Host: host,
            Poort: Getal(Vraag("Poort [563]: "), 563),
            Ssl: Vraag("TLS gebruiken? [J/n]: ").Trim().ToLowerInvariant() != "n",
            Gebruiker: LeegNaarNull(Vraag("Gebruikersnaam (optioneel): ")),
            MaxVerbindingen: Math.Clamp(Getal(Vraag("Maximaal aantal verbindingen [8]: "), 8), 2, 100),
            SyncVerbindingen: 2);
        var geheimen = new Geheimen();
        if (!string.IsNullOrWhiteSpace(host))
        {
            geheimen = geheimen with { NewsWachtwoord = VraagGeheim("Wachtwoord nieuwsserver (invoer wordt verborgen): ") };
            var uitslag = await testVerbinding(verbinding, geheimen.NewsWachtwoord);
            uitvoer.WriteLine(uitslag.Ok ? "Nieuwsserver: verbinding geslaagd." : "Nieuwsserver: " + uitslag.Melding);
        }

        uitvoer.WriteLine("Spots en metadata (leeg of Enter slaat optionele waarden over):");
        var dagenTekst = Vraag("Hoeveel dagen spots ophalen? [30, leeg = providerretentie]: ");
        int? dagen = int.TryParse(dagenTekst, out var dagGetal) && dagGetal > 0 ? Math.Clamp(dagGetal, 1, 3650) : null;
        var tmdb = LeegNaarNull(VraagGeheim("TMDB-sleutel (optioneel, invoer wordt verborgen): "));
        if (tmdb is not null && !await testTmdbSleutel(dataMap, tmdb)) { uitvoer.WriteLine("TMDB-sleuteltest mislukt; de wizard heeft niets opgeslagen."); return 3; }
        var mdbList = LeegNaarNull(VraagGeheim("MDBList-sleutel (optioneel, invoer wordt verborgen): "));
        if (mdbList is not null && !await testMdbListSleutel(dataMap, mdbList)) { uitvoer.WriteLine("MDBList-sleuteltest mislukt; de wizard heeft niets opgeslagen."); return 3; }
        var mapInvoer = Vraag("Downloadmap [leeg = map in de datamap]: ");
        string? downloadMap = null;
        if (!string.IsNullOrWhiteSpace(mapInvoer))
        {
            downloadMap = Path.GetFullPath(mapInvoer.Trim());
            Directory.CreateDirectory(downloadMap);
        }
        uitvoer.WriteLine("Pluginpakketten kun je na de eerste start via Plugins installeren.");

        opslag.Bewaar(new Instellingen(verbinding, Achtergrond: new AchtergrondInstellingen(dagen),
            Sabnzbd: new SabnzbdInstellingen(), Bijnaam: "Anoniem", DownloadMap: downloadMap), geheimen with { TmdbSleutel = tmdb, CijferSleutel = mdbList });
        if (meerdere)
        {
            var resultaat = gebruikers.EersteGebruiker(naam!, wachtwoord!, System.Net.IPAddress.Loopback, null, [], new ReleaseVoorkeur());
            if (resultaat.Gebruiker is null) throw new InvalidOperationException(resultaat.Fout ?? "Beheerdersaccount maken is mislukt.");
        }
        uitvoer.WriteLine(meerdere ? "Klaar. Meld je na het starten aan als beheerder." : "Klaar. Start NZBstreamer opnieuw om de webclient te openen.");
        return 0;
    }

    private string VraagGeheim(string prompt)
    {
        uitvoer.Write(prompt);
        return leesGeheim();
    }

    private static string LeesGeheimVanConsole()
    {
        if (Console.IsInputRedirected) return Console.ReadLine() ?? "";
        var waarde = new System.Text.StringBuilder();
        while (true)
        {
            var toets = Console.ReadKey(intercept: true);
            if (toets.Key == ConsoleKey.Enter) { Console.WriteLine(); return waarde.ToString(); }
            if (toets.Key == ConsoleKey.Backspace) { if (waarde.Length > 0) waarde.Length--; continue; }
            if (!char.IsControl(toets.KeyChar)) waarde.Append(toets.KeyChar);
        }
    }

    private string Vraag(string prompt)
    {
        uitvoer.Write(prompt);
        return invoer.ReadLine() ?? "";
    }

    private static int Getal(string tekst, int standaard) => int.TryParse(tekst, out var waarde) ? waarde : standaard;
    private static string? LeegNaarNull(string tekst) => string.IsNullOrWhiteSpace(tekst) ? null : tekst.Trim();

    private static async Task<bool> TestTmdbSleutelAsync(string dataMap, string? sleutel)
    {
        using var tmdb = new NZBstreamer.Core.Metadata.Tmdb(Path.Combine(dataMap, "metadata"), () => sleutel, () => "nl-NL");
        try { await tmdb.TestAsync(); return true; }
        catch (Exception e) when (e is NZBstreamer.Core.Metadata.TmdbFout or HttpRequestException or TaskCanceledException) { return false; }
    }

    private static async Task<bool> TestMdbListSleutelAsync(string dataMap, string? sleutel)
    {
        using var ratings = new MdbListRatings(Path.Combine(dataMap, "metadata"), () => sleutel);
        return await ratings.TestSleutelAsync(sleutel);
    }
}
