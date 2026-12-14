using System.Net;
using System.Reflection;

namespace Nop.Plugin.Widgets.OkitoCookieConsent.Services;

/// <summary>
/// Result of the connection test
/// </summary>
public enum ConnectionTestResult
{
    /// <summary>The key is known to Okito</summary>
    Success,

    /// <summary>Okito does not know the key</summary>
    KeyNotFound,

    /// <summary>Okito answered, but not with the script</summary>
    UnexpectedResponse,

    /// <summary>No answer</summary>
    Unreachable
}

/// <summary>
/// The plugin's requests to the Okito CDN. They carry the Website Key and the
/// plugin version, nothing about the store or its visitors.
/// </summary>
public sealed class OkitoCdnClient
{
    private static readonly string _userAgent =
        $"Okito nopCommerce Plugin/{Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)}";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly TimeProvider _time;

    /// <param name="httpClientFactory">HTTP client factory</param>
    /// <param name="time">Clock</param>
    /// <param name="baseUrl">CDN address without a trailing slash</param>
    public OkitoCdnClient(IHttpClientFactory httpClientFactory, TimeProvider time, string baseUrl = OkitoDefaults.CDN_BASE_URL)
    {
        _httpClientFactory = httpClientFactory;
        _time = time;
        BaseUrl = baseUrl;
    }

    /// <summary>
    /// Gets the CDN address without a trailing slash
    /// </summary>
    public string BaseUrl { get; }

    /// <summary>
    /// Sets the limits of the HTTP client. Nothing on the page waits for these
    /// requests, so the timeout only bounds the background work.
    /// </summary>
    /// <param name="client">HTTP client</param>
    public static void Configure(HttpClient client)
    {
        client.Timeout = TimeSpan.FromSeconds(10);
        client.MaxResponseContentBufferSize = 1024 * 1024;
        client.DefaultRequestHeaders.UserAgent.ParseAdd(_userAgent);
    }

    /// <summary>
    /// Asks which stubs and which Consent Mode default the site needs
    /// </summary>
    /// <param name="websiteKey">Valid Website Key</param>
    /// <returns>Response body; null when there is no answer</returns>
    public Task<string> GetSiteAnswerAsync(string websiteKey)
    {
        return GetTextAsync($"{BaseUrl}/api/embed/{websiteKey}/tcf-stub");
    }

    /// <summary>
    /// Gets the early blocker script
    /// </summary>
    /// <param name="websiteKey">Valid Website Key</param>
    /// <returns>Response body; null when there is no answer</returns>
    public Task<string> GetBlockerAsync(string websiteKey)
    {
        // A new address every hour, so a cache in front of the CDN cannot hand
        // over a copy older than that.
        var hour = _time.GetUtcNow().ToUnixTimeSeconds() / 3600;
        return GetTextAsync($"{BaseUrl}/js/{websiteKey}/blocker.js?v={hour}");
    }

    /// <summary>
    /// Checks that the CDN serves the script for a key
    /// </summary>
    /// <param name="websiteKey">Valid Website Key</param>
    /// <returns>The result, and the HTTP status when there was an answer</returns>
    public async Task<(ConnectionTestResult Result, int Status)> TestAsync(string websiteKey)
    {
        try
        {
            using var client = _httpClientFactory.CreateClient(OkitoDefaults.HTTP_CLIENT_NAME);
            using var response = await client.GetAsync($"{BaseUrl}/js/{websiteKey}?healthcheck=1", HttpCompletionOption.ResponseHeadersRead);

            // A captive portal or a firewall may answer 200 with an HTML page.
            var mediaType = response.Content.Headers.ContentType?.MediaType ?? string.Empty;
            var isScript = mediaType.Contains("javascript", StringComparison.OrdinalIgnoreCase);
            var result = response.StatusCode switch
            {
                HttpStatusCode.OK when isScript => ConnectionTestResult.Success,
                HttpStatusCode.NotFound => ConnectionTestResult.KeyNotFound,
                _ => ConnectionTestResult.UnexpectedResponse
            };

            return (result, (int)response.StatusCode);
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException)
        {
            return (ConnectionTestResult.Unreachable, 0);
        }
    }

    private async Task<string> GetTextAsync(string url)
    {
        using var client = _httpClientFactory.CreateClient(OkitoDefaults.HTTP_CLIENT_NAME);
        using var response = await client.GetAsync(url);

        return response.StatusCode == HttpStatusCode.OK ? await response.Content.ReadAsStringAsync() : null;
    }
}
