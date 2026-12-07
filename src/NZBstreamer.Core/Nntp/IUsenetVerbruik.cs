namespace NZBstreamer.Core.Nntp;

/// <summary>Ontvangstteller op de NNTP-verbinding; implementaties moeten snel en thread-safe zijn.</summary>
public interface IUsenetVerbruik
{
    void BytesOntvangen(long aantal);
}
