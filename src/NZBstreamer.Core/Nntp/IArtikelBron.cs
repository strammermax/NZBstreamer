namespace NZBstreamer.Core.Nntp;

/// <summary>Poort: haalt de body van een Usenet-artikel op (zonder NNTP-opmaak, met CRLF per regel).</summary>
public interface IArtikelBron
{
    Task<byte[]> HaalBodyAsync(string messageId, CancellationToken ct = default);

    /// <summary>Bestaat het artikel nog? Standaard via BODY; de pool gebruikt het lichte STAT.</summary>
    async Task<bool> BestaatAsync(string messageId, CancellationToken ct = default)
    {
        try { await HaalBodyAsync(messageId, ct).ConfigureAwait(false); return true; }
        catch (ArtikelNietGevonden) { return false; }
    }
}

public class NntpFout(int code, string bericht) : Exception(bericht)
{
    public int Code { get; } = code;
}

/// <summary>430: het artikel bestaat niet (meer) op de server.</summary>
public sealed class ArtikelNietGevonden(string messageId)
    : NntpFout(430, $"Artikel niet gevonden: <{messageId}>");

public sealed record NntpInstellingen(
    string Host,
    int Poort = 563,
    bool Ssl = true,
    string? Gebruiker = null,
    string? Wachtwoord = null,
    int MaxVerbindingen = 8)
{
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(30);
    public override string ToString() => $"{Host}:{Poort} (ssl={Ssl}, max={MaxVerbindingen})";   // nooit het wachtwoord
}

/// <summary>Eén XOVER-regel. Teksten Latin-1 zoals op de draad.</summary>
public sealed record OverzichtRegel(long Nummer, string Onderwerp, string Van, string Datum, string MessageId);

/// <summary>Poort: headers van een groep ophalen (spots, reacties).</summary>
public interface IOverzichtBron
{
    Task<(long Laag, long Hoog)> GroepAsync(string groep, CancellationToken ct = default);
    Task<List<OverzichtRegel>> OverzichtAsync(string groep, long van, long tot, CancellationToken ct = default);
    Task<List<string>> HaalKopAsync(string messageId, CancellationToken ct = default);
}
