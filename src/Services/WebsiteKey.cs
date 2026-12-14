using System.Text.RegularExpressions;

namespace Nop.Plugin.Widgets.OkitoCookieConsent.Services;

/// <summary>
/// The format check for Okito Website Keys. The same rule as the Okito CDN
/// (core-high-traffic ScriptNamingService.isValidWebsiteKey), so the plugin
/// never refuses a key the CDN serves.
/// </summary>
/// <remarks>
/// Every accepted format consists of ASCII letters, digits, "-" and "_" only.
/// The rest of the plugin relies on that: a valid key is safe in a URL, in an
/// HTML attribute, in a JavaScript string and as a file name.
/// </remarks>
public static partial class WebsiteKey
{
    /// <summary>
    /// Trims the value and checks its format
    /// </summary>
    /// <param name="value">Value as typed or as stored in the settings</param>
    /// <param name="key">The valid key; null when the value is not one</param>
    /// <returns>True when the value is a valid Website Key</returns>
    public static bool TryNormalize(string value, out string key)
    {
        key = value?.Trim();
        if (!string.IsNullOrEmpty(key) && Format().IsMatch(key))
            return true;

        key = null;
        return false;
    }

    // In the order of the CDN's own list: the current format with an optional
    // zone prefix (eu_, tr_), then the older formats it still accepts.
    // \z and not $: $ would also accept a key followed by a line break.
    [GeneratedRegex(@"\A(?:
        (?:[a-z]{2}_)?okito-[a-z0-9]{6}-[a-f0-9]{6}-[dsp]
        | cmk_[0-9]{10,}_[a-zA-Z0-9]{5,}
        | (?:demo|test)-key-[a-zA-Z0-9]+
        | test-[0-9]{10,}
        | [0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}
        | (?=[a-z0-9]*-)[a-z0-9-]{10,50}
        )\z", RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Format();
}
