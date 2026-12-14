using Nop.Core.Configuration;
using Nop.Plugin.Widgets.OkitoCookieConsent.Services;

namespace Nop.Plugin.Widgets.OkitoCookieConsent;

/// <summary>
/// Represents plugin settings. Each can be overridden per store.
/// </summary>
public class OkitoSettings : ISettings
{
    /// <summary>
    /// Gets or sets a value indicating whether the banner is on
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Gets or sets the Okito Website Key (public, not a secret)
    /// </summary>
    public string WebsiteKey { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the early blocker is on. On by
    /// default, also for stores that update from a version without the setting.
    /// </summary>
    public bool EarlyBlocker { get; set; } = true;

    /// <summary>
    /// Gets or sets the identifier of the topic (page) that shows the cookie
    /// table; 0 for none
    /// </summary>
    public int CookieTableTopicId { get; set; }

    /// <summary>
    /// Gets or sets the key of the connection to the Okito dashboard
    /// (okito_site_..., a secret: never written into a page or a log)
    /// </summary>
    public string ConnectionToken { get; set; }

    /// <summary>
    /// Gets or sets the Okito origin that serves the connected website
    /// </summary>
    public string ConnectionApiBaseUrl { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the connected Okito website
    /// </summary>
    public string ConnectionWebsiteId { get; set; }

    /// <summary>
    /// Gets or sets the domain of the connected Okito website
    /// </summary>
    public string ConnectionDomain { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the connection in Okito
    /// </summary>
    public string ConnectionId { get; set; }

    /// <summary>
    /// Reads the connection to the Okito dashboard
    /// </summary>
    /// <param name="allowedOrigins">Origins that may receive the key</param>
    /// <returns>The connection; null when the store is not connected</returns>
    public OkitoConnection GetConnection(IEnumerable<string> allowedOrigins)
    {
        return OkitoConnection.Create(ConnectionToken, ConnectionApiBaseUrl, ConnectionWebsiteId, ConnectionDomain, ConnectionId, allowedOrigins);
    }
}
