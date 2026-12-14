namespace Nop.Plugin.Widgets.OkitoCookieConsent;

/// <summary>
/// Represents plugin constants
/// </summary>
public static class OkitoDefaults
{
    /// <summary>
    /// Gets the plugin system name
    /// </summary>
    public const string SYSTEM_NAME = "Widgets.OkitoCookieConsent";

    /// <summary>
    /// Gets the system name of the admin menu item
    /// </summary>
    public const string MENU_SYSTEM_NAME = "Okito";

    /// <summary>
    /// Gets the name of the configuration page route
    /// </summary>
    public const string CONFIGURATION_ROUTE_NAME = "Plugin.Widgets.OkitoCookieConsent.Configure";

    /// <summary>
    /// Gets the prefix of the plugin's locale resources
    /// </summary>
    public const string RESOURCE_PREFIX = "Plugins.Widgets.OkitoCookieConsent";

    /// <summary>
    /// Gets the address of the Okito CDN
    /// </summary>
    public const string CDN_BASE_URL = "https://cdn.okito.com";

    /// <summary>
    /// Gets the configuration value that points the plugin to another CDN
    /// (a local stub in tests; not meant for stores)
    /// </summary>
    public const string CDN_BASE_URL_CONFIG_KEY = "Okito:CdnBaseUrl";

    /// <summary>
    /// Gets the configuration value that points the connection and the admin
    /// screens to another Okito dashboard (a local stub in tests; not meant for stores)
    /// </summary>
    public const string APP_BASE_URL_CONFIG_KEY = "Okito:AppBaseUrl";

    /// <summary>
    /// Gets the address of the Okito dashboard
    /// </summary>
    public const string DASHBOARD_URL = "https://app.okito.com";

    /// <summary>
    /// Gets the name of the HTTP client for the Okito CDN
    /// </summary>
    public const string HTTP_CLIENT_NAME = "okito-cdn";

    /// <summary>
    /// Gets the folder that keeps the last known answers of Okito
    /// </summary>
    public const string STORAGE_PATH = "~/App_Data/OkitoCookieConsent";

    /// <summary>
    /// Gets the element the Okito script fills with the site's cookies
    /// </summary>
    public const string COOKIE_TABLE_HTML = "<div class=\"okito-cookie-table\" data-okito-cookie-table></div>";
}
