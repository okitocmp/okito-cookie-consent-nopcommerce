using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;

namespace Nop.Plugin.Widgets.OkitoCookieConsent.Services;

/// <summary>
/// One "Connect with Okito" attempt (OAuth code with PKCE). It travels in an
/// encrypted, time-limited cookie, so nothing is kept in server memory and the
/// popup's return works on any server of a web farm.
/// </summary>
/// <param name="State">Random value Okito returns unchanged</param>
/// <param name="CodeVerifier">PKCE secret, never sent to the browser in clear</param>
/// <param name="StoreScope">Store scope the connection is saved in</param>
/// <param name="CustomerId">Admin who started it</param>
/// <param name="ReturnUrl">Where Okito sends the popup back</param>
public sealed record ConnectRequest(string State, string CodeVerifier, int StoreScope, int CustomerId, string ReturnUrl)
{
    /// <summary>
    /// Gets the name of the cookie that carries the attempt
    /// </summary>
    public const string COOKIE_NAME = ".Okito.Connect";

    /// <summary>
    /// Gets how long an attempt may take
    /// </summary>
    public static TimeSpan Lifetime { get; } = TimeSpan.FromMinutes(10);

    private const string PROTECTOR_PURPOSE = "Nop.Plugin.Widgets.OkitoCookieConsent.ConnectRequest";

    /// <summary>
    /// Starts a new attempt
    /// </summary>
    /// <param name="storeScope">Store scope</param>
    /// <param name="customerId">Admin</param>
    /// <param name="returnUrl">Return URL</param>
    /// <returns>The attempt</returns>
    public static ConnectRequest Create(int storeScope, int customerId, string returnUrl)
    {
        return new ConnectRequest(RandomText(), RandomText(), storeScope, customerId, returnUrl);
    }

    /// <summary>
    /// Gets the PKCE challenge: BASE64URL(SHA256(verifier))
    /// </summary>
    public string CodeChallenge => WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(CodeVerifier)));

    /// <summary>
    /// Builds the address of the Okito popup
    /// </summary>
    /// <param name="appBaseUrl">Okito dashboard origin</param>
    /// <param name="siteUrl">Store URL</param>
    /// <param name="storeName">Store name</param>
    /// <param name="language">Two-letter language code</param>
    /// <returns>The address</returns>
    public string GetPopupUrl(string appBaseUrl, string siteUrl, string storeName, string language)
    {
        var query = new Dictionary<string, string>
        {
            ["return_url"] = ReturnUrl,
            ["state"] = State,
            ["code_challenge"] = CodeChallenge,
            ["code_challenge_method"] = "S256",
            ["site_url"] = siteUrl,
            ["store_name"] = storeName?.Length > 100 ? storeName[..100] : storeName,
            ["lang"] = language
        };

        return QueryHelpers.AddQueryString($"{appBaseUrl}/integrations/nopcommerce/connect",
            query.Where(pair => !string.IsNullOrEmpty(pair.Value)));
    }

    /// <summary>
    /// Encrypts the attempt for its cookie
    /// </summary>
    /// <param name="provider">Data protection</param>
    /// <param name="now">Current time</param>
    /// <returns>Cookie value</returns>
    public string Protect(IDataProtectionProvider provider, DateTimeOffset now)
    {
        return GetProtector(provider).Protect(JsonSerializer.Serialize(this), now + Lifetime);
    }

    /// <summary>
    /// Reads an attempt from its cookie
    /// </summary>
    /// <param name="provider">Data protection</param>
    /// <param name="value">Cookie value</param>
    /// <returns>The attempt; null when it is missing, changed or expired</returns>
    public static ConnectRequest Unprotect(IDataProtectionProvider provider, string value)
    {
        if (string.IsNullOrEmpty(value))
            return null;

        try
        {
            return JsonSerializer.Deserialize<ConnectRequest>(GetProtector(provider).Unprotect(value));
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException or FormatException)
        {
            return null;
        }
    }

    /// <summary>
    /// Checks the state Okito returned, in constant time
    /// </summary>
    /// <param name="state">Returned state</param>
    /// <returns>True when it is this attempt's state</returns>
    public bool IsState(string state)
    {
        return state is not null && CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(state), Encoding.ASCII.GetBytes(State));
    }

    private static ITimeLimitedDataProtector GetProtector(IDataProtectionProvider provider)
    {
        return provider.CreateProtector(PROTECTOR_PURPOSE).ToTimeLimitedDataProtector();
    }

    // 32 random bytes as 64 hex characters: valid both as state (letters and
    // digits only) and as a PKCE verifier (43 to 128 characters).
    private static string RandomText() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
}
