using System.Security.Cryptography;
using System.Text.Json;
using NZBstreamer.Core.Plugins;
using NZBstreamer.Core.Spotnet;

namespace NZBstreamer.Core.Instellingen;

/// <summary>Inhoud van een volledige export. De plugins zitten erin als hun eigen (versleutelde) export.</summary>
public sealed record ExportInhoud(Instellingen Instellingen, Geheimen Geheimen, byte[] Plugins, List<Blokkade> Blokkades, List<string>? Bewaard = null, byte[]? Accounts = null);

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
    public async Task<byte[]?> ImporteerAsync(byte[] bestand, string wachtwoord, CancellationToken ct = default)
    {
        if (!Kluis.Herkent(Kop, bestand)) throw new ExportFout("Dit is geen volledige export van NZBstreamer.");
        var platte = Kluis.Ontsleutel(Kop, bestand, wachtwoord) ?? throw new ExportFout("Verkeerd wachtwoord, of het bestand is beschadigd.");
        ExportInhoud inhoud;
        try { inhoud = JsonSerializer.Deserialize(platte, InstellingenJson.Default.ExportInhoud) ?? throw new JsonException(); }
        catch (JsonException) { throw new ExportFout("De export is onleesbaar."); }
        finally { CryptographicOperations.ZeroMemory(platte); }
        if (inhoud is not { Instellingen.Verbindingen: not null, Geheimen: not null, Plugins: not null }) throw new ExportFout("De export is onvolledig.");
        plugins.Importeer(inhoud.Plugins, wachtwoord);
        foreach (var b in inhoud.Blokkades ?? []) await index.BlokkeerAsync(b.SpotterId, b.Poster, b.Reden, ct).ConfigureAwait(false);
        foreach (var id in Enumerable.Reverse(inhoud.Bewaard ?? [])) await index.ZetBewaardAsync(id, true, ct).ConfigureAwait(false);
        opslag.Bewaar(inhoud.Instellingen, inhoud.Geheimen);
        return inhoud.Accounts;
    }
}
