using System.Text.Json;

namespace Nop.Plugin.Widgets.OkitoCookieConsent.Services;

/// <summary>
/// What the Google Consent Mode default in the page head must say for a site
/// </summary>
/// <param name="Off">Whether the banner sends no Consent Mode commands at all</param>
/// <param name="Regions">Countries that start denied (ISO 3166-1 alpha-2)</param>
/// <param name="ElsewhereDenied">Whether visitors outside the regions start denied too</param>
/// <param name="AdsDataRedaction">Value of ads_data_redaction</param>
/// <param name="UrlPassthrough">Whether url_passthrough is set</param>
public sealed record ConsentMode(bool Off, IReadOnlyList<string> Regions, bool ElsewhereDenied, bool AdsDataRedaction, bool UrlPassthrough);

/// <summary>
/// Okito's answer for a site (GET /api/embed/{key}/tcf-stub)
/// </summary>
/// <param name="TcfStub">Whether to print the IAB TCF stub</param>
/// <param name="GppStub">Whether to print the IAB GPP stub</param>
/// <param name="ConsentMode">The Consent Mode default; null when the answer has none</param>
/// <param name="Temporary">Whether the answer only holds while the site is paused at Okito</param>
public sealed record SiteAnswer(bool TcfStub, bool GppStub, ConsentMode ConsentMode, bool Temporary)
{
    /// <summary>
    /// Before any answer: sites with IAB TCF keep working, no GPP stub, and the
    /// built-in Consent Mode default (the same choice as the WordPress plugin).
    /// </summary>
    public static SiteAnswer Default { get; } = new(TcfStub: true, GppStub: false, ConsentMode: null, Temporary: false);

    /// <summary>
    /// Reads an answer. Everything that reaches the page is checked here.
    /// </summary>
    /// <param name="json">Response body, or the copy kept on disk</param>
    /// <returns>The answer; null when the text is not a usable one</returns>
    public static SiteAnswer Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || ReadBool(root, "tcfStub") is not bool tcfStub)
                return null;

            var consentMode = root.TryGetProperty("consentMode", out var value) ? ReadConsentMode(value) : null;

            return new SiteAnswer(tcfStub, ReadBool(root, "gppStub") == true, consentMode, ReadBool(root, "temporary") == true);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static ConsentMode ReadConsentMode(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object || ReadString(value, "mode") is not ("advanced" or "basic" or "off"))
            return null;

        var regions = new List<string>();
        if (value.TryGetProperty("regions", out var list) && list.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in list.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String && item.GetString() is { Length: 2 } region
                    && region.All(char.IsAsciiLetterUpper) && !regions.Contains(region))
                {
                    regions.Add(region);
                }
            }
        }

        return new ConsentMode(
            Off: ReadString(value, "mode") == "off",
            Regions: regions,
            ElsewhereDenied: ReadString(value, "elsewhere") == "denied",
            AdsDataRedaction: ReadBool(value, "adsDataRedaction") != false,
            UrlPassthrough: ReadBool(value, "urlPassthrough") == true);
    }

    private static bool? ReadBool(JsonElement parent, string name)
    {
        return parent.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean()
            : null;
    }

    private static string ReadString(JsonElement parent, string name)
    {
        return parent.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }
}
