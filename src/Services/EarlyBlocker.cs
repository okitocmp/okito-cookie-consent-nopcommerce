namespace Nop.Plugin.Widgets.OkitoCookieConsent.Services;

/// <summary>
/// The early blocker: a small script that, until the visitor consents, holds
/// back tags from known tracking services written into the page
/// </summary>
public static class EarlyBlocker
{
    private const int MAX_LENGTH = 200_000;

    /// <summary>
    /// Whether a text is the blocker script and safe to print inside a script
    /// element: Okito's header, a sane size and nothing that could close the
    /// element or put the browser's parser into its escaped state.
    /// </summary>
    /// <param name="source">Response body, or the copy kept on disk</param>
    /// <returns>True when the text can be printed</returns>
    public static bool IsSource(string source)
    {
        return source is { Length: <= MAX_LENGTH }
            && source.StartsWith("/* Okito early blocker */", StringComparison.Ordinal)
            && !source.Contains("</script", StringComparison.OrdinalIgnoreCase)
            && !source.Contains("<!--", StringComparison.Ordinal);
    }
}
