using System.Text;
using System.Text.Encodings.Web;

namespace Nop.Plugin.Widgets.OkitoCookieConsent.Services;

/// <summary>
/// Builds what the plugin prints at the top of the page head, in the order it
/// has to run: early blocker, IAB stubs with the Google Consent Mode default,
/// Okito script
/// </summary>
/// <remarks>
/// The output depends on the store only, never on the visitor, so pages stay
/// safe to cache. Text for text the output of the WordPress plugin 1.1.8
/// (class-public.php); the unit tests compare the two.
/// </remarks>
public static class HeadMarkup
{
    /// <summary>
    /// The countries that start denied until Okito has answered with the site's
    /// own list
    /// </summary>
    public static IReadOnlyList<string> BuiltInRegions { get; } =
    [
        "AT", "BE", "BG", "HR", "CY", "CZ", "DK", "EE", "FI", "FR", "DE", "GR", "HU", "IE", "IT",
        "LV", "LT", "LU", "MT", "NL", "PL", "PT", "RO", "SK", "SI", "ES", "SE", "IS", "LI", "NO",
        "GB", "CH", "TR", "BR", "CA", "ZA", "AU", "SA", "AR", "AD", "FO", "KR", "CN", "IN", "US"
    ];

    // Cloudflare Rocket Loader otherwise delays scripts; consent has to run first.
    private const string NO_DELAY = "data-cfasync=\"false\"";

    /// <summary>
    /// Builds the whole block
    /// </summary>
    /// <param name="websiteKey">Website Key; must be valid (<see cref="WebsiteKey"/>)</param>
    /// <param name="answer">Okito's answer for the site</param>
    /// <param name="useEarlyBlocker">Whether the early blocker is on</param>
    /// <param name="blockerSource">The blocker to print inline; null to load it from the CDN</param>
    /// <param name="cdnBaseUrl">CDN address without a trailing slash</param>
    /// <returns>HTML; empty when the key is not valid</returns>
    public static string Build(string websiteKey, SiteAnswer answer, bool useEarlyBlocker, string blockerSource,
        string cdnBaseUrl = OkitoDefaults.CDN_BASE_URL)
    {
        // The last line of defence: whatever the settings table holds, only a
        // valid key is ever written into the page.
        if (!WebsiteKey.TryNormalize(websiteKey, out var key))
            return string.Empty;

        var html = new StringBuilder();
        var scriptUrl = HtmlEncoder.Default.Encode($"{cdnBaseUrl}/js/{key}");

        if (useEarlyBlocker)
        {
            html.Append(EarlyBlocker.IsSource(blockerSource)
                ? $"<script id=\"okito-early-blocker\" {NO_DELAY}>\n{blockerSource}\n</script>\n"
                : $"<script id=\"okito-early-blocker\" src=\"{scriptUrl}/blocker.js\" {NO_DELAY}></script>\n");
        }

        AppendConsentMode(html, key, answer);

        // async: a page must not wait when the CDN is slow or unreachable.
        html.Append($"<script id=\"okito\" src=\"{scriptUrl}\" async fetchpriority=\"high\" {NO_DELAY}></script>");

        return html.ToString();
    }

    private static void AppendConsentMode(StringBuilder html, string key, SiteAnswer answer)
    {
        var mode = answer.ConsentMode;
        var printDefaults = mode is not { Off: true };
        if (!answer.TcfStub && !answer.GppStub && !printDefaults)
            return;

        html.Append("<!-- Okito Consent Mode -->\n");
        html.Append($"<script {NO_DELAY}>\n");
        if (answer.TcfStub)
        {
            html.Append("  // IAB TCF stub: __tcfapi exists before Google tags; the Okito script takes over.\n");
            html.Append(HeadScripts.TCF_STUB).Append('\n');
        }

        if (answer.GppStub)
        {
            html.Append("  // IAB GPP stub: __gpp exists before ad tags on a US State Laws site; the Okito script takes over.\n");
            html.Append(HeadScripts.GPP_STUB).Append('\n');
        }

        if (printDefaults)
            AppendDefaults(html, key, mode);

        html.Append("</script>\n<!-- End Okito Consent Mode -->\n");
    }

    private static void AppendDefaults(StringBuilder html, string key, ConsentMode mode)
    {
        var elsewhereDenied = mode?.ElsewhereDenied == true;

        html.Append("  window.dataLayer = window.dataLayer || [];\n");
        html.Append("  function gtag(){dataLayer.push(arguments);}\n");

        if (elsewhereDenied)
        {
            html.Append("  var okitoState = 'denied';\n");
            html.Append("  var okitoWait = 500;\n");
        }
        else
        {
            // Never a granted-only default: without a list the built-in one applies.
            var regions = mode is { Regions.Count: > 0 } ? mode.Regions : BuiltInRegions;
            html.Append($$"""
                  gtag('consent', 'default', {
                    ad_storage: 'denied',
                    ad_user_data: 'denied',
                    ad_personalization: 'denied',
                    analytics_storage: 'denied',
                    functionality_storage: 'granted',
                    personalization_storage: 'denied',
                    security_storage: 'granted',
                    region: ['{{string.Join("','", regions)}}'],
                    wait_for_update: 500
                  });
                  var okitoGpc = navigator.globalPrivacyControl === true;
                  var okitoState = okitoGpc ? 'denied' : 'granted';
                  var okitoWait = okitoGpc ? 500 : 0;

                """);
        }

        html.Append("""
              gtag('consent', 'default', {
                ad_storage: okitoState,
                ad_user_data: okitoState,
                ad_personalization: okitoState,
                analytics_storage: okitoState,
                functionality_storage: 'granted',
                personalization_storage: okitoState,
                security_storage: 'granted',
                wait_for_update: okitoWait
              });

            """);
        html.Append($"  gtag('set', 'ads_data_redaction', {(mode?.AdsDataRedaction == false ? "false" : "true")});\n");
        if (mode?.UrlPassthrough == true)
            html.Append("  gtag('set', 'url_passthrough', true);\n");

        html.Append($$"""
              gtag('set', 'developer_id.dZGJiMm', true);
              // Okito's inline default: the Okito script adds no second one.
              window.__okitoInlineConsent = {v: 1, src: 'nopcommerce', dl: dataLayer.length};
              // A returning visitor's stored choice, before any Google tag: the Consent
              // Mode state the Okito script applied for it (okito_gcm_state), while the
              // choice is still stored and valid.
              {{HeadScripts.STORED_CHOICE.Replace("{0}", JavaScriptEncoder.Default.Encode(key))}}

            """);
    }
}
