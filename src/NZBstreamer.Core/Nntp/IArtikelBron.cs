namespace NZBstreamer.Core.Nntp;

/// <summary>Poort: haalt de body van een Usenet-artikel op (zonder NNTP-opmaak, met CRLF per regel).</summary>
public interface IArtikelBron
{
    Task<byte[]> HaalBodyAsync(string messageId, CancellationToken ct = default);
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
