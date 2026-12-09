using System.Security.Cryptography;
using System.Text.Json;
using NZBstreamer.Core.Plugins;
using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Core.Instellingen;

/// <summary>Inhoud van een volledige export. De plugins zitten erin als hun eigen (versleutelde) export.</summary>
public sealed record ExportInhoud(Instellingen Instellingen, Geheimen Geheimen, byte[] Plugins, List<Blokkade> Blokkades, List<string>? Bewaard = null, byte[]? Accounts = null);
public sealed record ExportImportVoorbeeld(bool Nieuwsserver, bool Geheimen, bool Plugins, bool Accounts, bool Metadata, bool DownloadMap, bool Sabnzbd, int BlokkadesAantal, int BewaardeSpotsAantal, List<string> PluginIds, List<string> OntbrekendePlugins);

/// <summary>Een exportbestand dat niet te gebruiken is; de melding is voor de gebruiker.</summary>
public sealed class ExportFout(string melding) : Exception(melding);

/// <summary>
/// Alle serverinstellingen in één versleuteld bestand: instellingen, geheimen, plugininstellingen en eigen blokkades en bewaarde spots.
/// Weergavevoorkeuren staan in de browser en zitten hier niet in.
/// </summary>
public sealed class VolledigeExport(InstellingenOpslag opslag, PluginInstellingen plugins, SpotIndex index)
{
    private static ReadOnlySpan<byte> Kop => "NZBSALL1"u8;

    public byte[] Exporteer(string wachtwoord, byte[]? accounts = null)
    {
        var inhoud = new ExportInhoud(opslag.LeesInstellingen(), opslag.LeesGeheimen(), plugins.Exporteer(wachtwoord), index.Blokkades(), index.Bewaard(), accounts);
        var platte = JsonSerializer.SerializeToUtf8Bytes(inhoud, InstellingenJson.Default.ExportInhoud);
        try { return Kluis.Versleutel(Kop, platte, wachtwoord); }
        finally { CryptographicOperations.ZeroMemory(platte); }
    }

    /// <summary>Vervangt de instellingen en geheimen; plugins worden per stuk overschreven, blokkades toegevoegd.</summary>
    public ExportImportVoorbeeld Voorbeeld(byte[] bestand, string wachtwoord, IReadOnlySet<string> geinstalleerdePlugins)
    {
        var inhoud = LeesInhoud(bestand, wachtwoord);
        var ids = PluginInstellingen.ExporteerIds(inhoud.Plugins, wachtwoord);
        return new ExportImportVoorbeeld(
            Nieuwsserver: !string.IsNullOrWhiteSpace(inhoud.Instellingen.Verbindingen.Host),
            Geheimen: !string.IsNullOrWhiteSpace(inhoud.Geheimen.NewsWachtwoord) || !string.IsNullOrWhiteSpace(inhoud.Geheimen.TmdbSleutel) || !string.IsNullOrWhiteSpace(inhoud.Geheimen.CijferSleutel),
            Plugins: ids.Count > 0,
            Accounts: inhoud.Accounts is { Length: > 0 },
            Metadata: inhoud.Instellingen.Metadata is not null || !string.IsNullOrWhiteSpace(inhoud.Geheimen.TmdbSleutel) || !string.IsNullOrWhiteSpace(inhoud.Geheimen.CijferSleutel),
            DownloadMap: !string.IsNullOrWhiteSpace(inhoud.Instellingen.DownloadMap),
            Sabnzbd: inhoud.Instellingen.Sabnzbd is not null || !string.IsNullOrWhiteSpace(inhoud.Geheimen.SabnzbdApiSleutel),
            BlokkadesAantal: inhoud.Blokkades?.Count ?? 0,
            BewaardeSpotsAantal: inhoud.Bewaard?.Count ?? 0,
            PluginIds: ids,
            OntbrekendePlugins: ids.Where(id => !geinstalleerdePlugins.Contains(id)).ToList());
    }

    public void Controleer(byte[] bestand, string wachtwoord, Action<byte[]?>? controleerAccounts = null)
    {
        var inhoud = LeesInhoud(bestand, wachtwoord);
        _ = PluginInstellingen.ExporteerIds(inhoud.Plugins, wachtwoord);
        controleerAccounts?.Invoke(inhoud.Accounts);
    }

    public async Task<byte[]?> ImporteerAsync(byte[] bestand, string wachtwoord, CancellationToken ct = default, IReadOnlySet<string>? pluginIds = null)
    {
        var inhoud = LeesInhoud(bestand, wachtwoord);
        plugins.Importeer(inhoud.Plugins, wachtwoord, pluginIds);
        foreach (var b in inhoud.Blokkades ?? []) await index.BlokkeerAsync(b.SpotterId, b.Poster, b.Reden, ct).ConfigureAwait(false);
        foreach (var id in Enumerable.Reverse(inhoud.Bewaard ?? [])) await index.ZetBewaardAsync(id, true, ct).ConfigureAwait(false);
        opslag.Bewaar(inhoud.Instellingen, inhoud.Geheimen);
        return inhoud.Accounts;
    }

    private static ExportInhoud LeesInhoud(byte[] bestand, string wachtwoord)
    {
        if (!Kluis.Herkent(Kop, bestand)) throw new ExportFout("Dit is geen volledige export van NZBstreamer.");
        var platte = Kluis.Ontsleutel(Kop, bestand, wachtwoord) ?? throw new ExportFout("Verkeerd wachtwoord, of het bestand is beschadigd.");
        try
        {
            var inhoud = JsonSerializer.Deserialize(platte, InstellingenJson.Default.ExportInhoud) ?? throw new JsonException();
            if (inhoud is not { Instellingen.Verbindingen: not null, Geheimen: not null, Plugins: not null }) throw new ExportFout("De export is onvolledig.");
            return inhoud;
        }
        catch (JsonException) { throw new ExportFout("De export is onleesbaar."); }
        finally { CryptographicOperations.ZeroMemory(platte); }
    }
}
