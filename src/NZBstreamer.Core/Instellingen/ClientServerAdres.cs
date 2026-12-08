namespace NZBstreamer.Core.Instellingen;

public static class ClientServerAdres
{
    public static bool IsGeldig(string? tekst) => Uri.TryCreate(tekst, UriKind.Absolute, out var uri)
        && (uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            || uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        && string.IsNullOrEmpty(uri.UserInfo);
}
