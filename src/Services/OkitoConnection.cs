using System.Text.RegularExpressions;

namespace Nop.Plugin.Widgets.OkitoCookieConsent.Services;

/// <summary>
/// A store's connection to one Okito website (docs/connect-contract.md). The
/// token is a secret: it is sent only to the Okito origins below.
/// </summary>
/// <param name="Token">Connection key (okito_site_...)</param>
/// <param name="ApiBaseUrl">Okito origin that serves the website</param>
/// <param name="WebsiteId">Okito website identifier</param>
/// <param name="Domain">Website domain, for display</param>
/// <param name="ConnectionId">Connection identifier in Okito</param>
public sealed partial record OkitoConnection(string Token, string ApiBaseUrl, string WebsiteId, string Domain, string ConnectionId)
{
    /// <summary>
    /// Gets the origins that may receive a connection key
    /// </summary>
    public static IReadOnlyList<string> KnownApiOrigins { get; } = ["https://app.okito.com", "https://eu.okito.com"];

    [GeneratedRegex("^okito_site_[A-Za-z0-9_-]{20,128}$")]
    private static partial Regex TokenRule();

    // Website ids go into URL paths, so only plain characters pass.
    [GeneratedRegex("^[A-Za-z0-9-]{1,64}$")]
    private static partial Regex IdRule();

    /// <summary>
    /// Creates a connection from stored or received values when they are all valid
    /// </summary>
    /// <param name="token">Connection key</param>
    /// <param name="apiBaseUrl">Okito origin</param>
    /// <param name="websiteId">Website identifier</param>
    /// <param name="domain">Website domain</param>
    /// <param name="connectionId">Connection identifier</param>
    /// <param name="allowedOrigins">Origins that may receive the key</param>
    /// <returns>The connection; null when a value is missing or invalid</returns>
    public static OkitoConnection Create(string token, string apiBaseUrl, string websiteId, string domain, string connectionId,
        IEnumerable<string> allowedOrigins)
    {
        var origin = apiBaseUrl?.TrimEnd('/');
        if (token is null || !TokenRule().IsMatch(token)
            || websiteId is null || !IdRule().IsMatch(websiteId)
            || origin is null || !allowedOrigins.Contains(origin, StringComparer.OrdinalIgnoreCase))
        {
            return null;
        }

        return new OkitoConnection(token, origin, websiteId, domain?.Trim() ?? string.Empty,
            connectionId is not null && IdRule().IsMatch(connectionId) ? connectionId : string.Empty);
    }

    /// <summary>
    /// Never prints the token, should the record ever reach a log
    /// </summary>
    public override string ToString() => $"Okito connection to {Domain} ({WebsiteId})";
}
