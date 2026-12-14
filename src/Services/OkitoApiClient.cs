using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Nop.Plugin.Widgets.OkitoCookieConsent.Services;

/// <summary>
/// How an Okito API request ended
/// </summary>
public enum ApiOutcome
{
    /// <summary>2xx</summary>
    Ok,

    /// <summary>The connection key no longer works: connect again</summary>
    Revoked,

    /// <summary>Not allowed for this connection, user role or plan</summary>
    Forbidden,

    /// <summary>Not found</summary>
    NotFound,

    /// <summary>Too many requests</summary>
    RateLimited,

    /// <summary>Okito refused the request or failed</summary>
    Failed,

    /// <summary>No answer</summary>
    Unreachable
}

/// <summary>
/// The answer to an Okito API request
/// </summary>
/// <param name="Outcome">How it ended</param>
/// <param name="Status">HTTP status; 0 without an answer</param>
/// <param name="Body">JSON body when there was one</param>
public sealed record ApiResponse(ApiOutcome Outcome, int Status, JsonElement? Body)
{
    /// <summary>
    /// Gets the error code Okito sent (error or code field), if any
    /// </summary>
    public string Error => Body is { ValueKind: JsonValueKind.Object } body
        && (body.TryGetProperty("error", out var error) || body.TryGetProperty("code", out error))
        && error.ValueKind == JsonValueKind.String ? error.GetString() : null;
}

/// <summary>
/// The answer of the code exchange
/// </summary>
/// <param name="Connection">The new connection; null on failure</param>
/// <param name="WebsiteKey">The website's key as Okito sent it (validate before use)</param>
/// <param name="Error">Okito's error code on failure</param>
public sealed record ExchangeResult(OkitoConnection Connection, string WebsiteKey, string Error);

/// <summary>
/// The plugin's requests to the Okito dashboard API, server to server, with
/// the store's connection key (docs/connect-contract.md).
/// </summary>
public sealed class OkitoApiClient
{
    /// <summary>
    /// Gets the name of the HTTP client for the Okito API
    /// </summary>
    public const string HTTP_CLIENT_NAME = "okito-api";

    private const string EXCHANGE_PATH = "/api/integrations/nopcommerce/token";
    private const string LAUNCH_PATH = "/api/integrations/nopcommerce/launch";

    /// <summary>
    /// Gets the path of the request that ends the connection in Okito
    /// </summary>
    public const string DISCONNECT_PATH = "/api/integrations/nopcommerce/disconnect";

    /// <summary>
    /// Gets the path of the Okito dashboard page that may be shown in the admin
    /// </summary>
    public const string PANEL_PATH = "/nopcommerce-app/";

    private readonly IHttpClientFactory _httpClientFactory;

    /// <param name="httpClientFactory">HTTP client factory</param>
    /// <param name="appBaseUrl">The Okito dashboard origin (the popup and the code exchange)</param>
    /// <param name="allowedApiOrigins">Origins that may receive the connection key</param>
    public OkitoApiClient(IHttpClientFactory httpClientFactory, string appBaseUrl, IReadOnlyList<string> allowedApiOrigins)
    {
        _httpClientFactory = httpClientFactory;
        AppBaseUrl = appBaseUrl.TrimEnd('/');
        AllowedApiOrigins = allowedApiOrigins;
    }

    /// <summary>
    /// Gets the Okito dashboard origin
    /// </summary>
    public string AppBaseUrl { get; }

    /// <summary>
    /// Gets the origins that may receive the connection key
    /// </summary>
    public IReadOnlyList<string> AllowedApiOrigins { get; }

    /// <summary>
    /// Exchanges the one-time code from the popup for a connection
    /// </summary>
    /// <param name="code">Code from the popup (opaque)</param>
    /// <param name="codeVerifier">PKCE verifier kept by the plugin</param>
    /// <param name="redirectUri">The return URL the popup was opened with</param>
    /// <returns>The result</returns>
    public async Task<ExchangeResult> ExchangeAsync(string code, string codeVerifier, string redirectUri)
    {
        var body = new { code, code_verifier = codeVerifier, redirect_uri = redirectUri };
        var response = await SendAsync(HttpMethod.Post, AppBaseUrl + EXCHANGE_PATH, null, body);
        if (response.Outcome != ApiOutcome.Ok)
            return new ExchangeResult(null, null, response.Error ?? response.Outcome.ToString());
        if (response.Body is not { ValueKind: JsonValueKind.Object } json)
            return new ExchangeResult(null, null, "invalid_response");

        var website = json.TryGetProperty("website", out var site) && site.ValueKind == JsonValueKind.Object ? site : default;
        var connection = OkitoConnection.Create(GetString(json, "accessToken"), GetString(json, "apiBaseUrl"),
            GetString(website, "id"), GetString(website, "domain"), GetString(json, "connectionId"), AllowedApiOrigins);

        return connection is null
            ? new ExchangeResult(null, null, "invalid_response")
            : new ExchangeResult(connection, GetString(website, "websiteKey"), null);
    }

    /// <summary>
    /// Asks Okito for a short-lived address of the website's dashboard that
    /// only <paramref name="adminOrigin"/> may show in a frame. The connection
    /// key stays on the server; the address is all the browser gets.
    /// </summary>
    /// <param name="connection">Store connection</param>
    /// <param name="adminOrigin">Origin of the nopCommerce admin, e.g. https://shop.example</param>
    /// <returns>The outcome, and the address when it is Ok</returns>
    public async Task<(ApiOutcome Outcome, string Url)> LaunchAsync(OkitoConnection connection, string adminOrigin)
    {
        var response = await SendAsync(connection, HttpMethod.Post, LAUNCH_PATH, new { origin = adminOrigin });
        if (response.Outcome != ApiOutcome.Ok)
            return (response.Outcome, null);

        //it goes into an iframe: only the dashboard page of the connection's own Okito origin
        var url = response.Body is { ValueKind: JsonValueKind.Object } json ? GetString(json, "url") : null;
        return url is not null && url.StartsWith(connection.ApiBaseUrl + PANEL_PATH, StringComparison.OrdinalIgnoreCase)
            && Uri.TryCreate(url, UriKind.Absolute, out _)
            ? (ApiOutcome.Ok, url)
            : (ApiOutcome.Failed, null);
    }

    /// <summary>
    /// The origin of an admin page as Okito accepts it (scheme, host and port,
    /// nothing else), or null
    /// </summary>
    /// <param name="value">Origin as the browser reports it</param>
    public static string NormalizeOrigin(string value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > 300 || !Uri.TryCreate(value, UriKind.Absolute, out var uri))
            return null;

        var origin = uri.GetLeftPart(UriPartial.Authority).ToLowerInvariant();
        return uri.UserInfo.Length == 0 && origin == value.TrimEnd('/').ToLowerInvariant()
            && System.Text.RegularExpressions.Regex.IsMatch(origin, "^https?://[a-z0-9.-]+(:[0-9]{1,5})?$")
            ? origin
            : null;
    }

    /// <summary>
    /// Calls the Okito API as the connection
    /// </summary>
    /// <param name="connection">Store connection</param>
    /// <param name="method">HTTP method</param>
    /// <param name="path">Path starting with /api/ (values in it must already be escaped)</param>
    /// <param name="body">JSON body, or null</param>
    /// <returns>The answer</returns>
    public Task<ApiResponse> SendAsync(OkitoConnection connection, HttpMethod method, string path, object body = null)
    {
        if (!path.StartsWith("/api/", StringComparison.Ordinal))
            throw new ArgumentException("The path must start with /api/.", nameof(path));

        return SendAsync(method, connection.ApiBaseUrl + path, connection.Token, body);
    }

    private async Task<ApiResponse> SendAsync(HttpMethod method, string url, string token, object body)
    {
        try
        {
            using var client = _httpClientFactory.CreateClient(HTTP_CLIENT_NAME);
            using var request = new HttpRequestMessage(method, url);
            if (token is not null)
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            if (body is not null)
                request.Content = JsonContent.Create(body);

            using var response = await client.SendAsync(request);
            var json = await ReadJsonAsync(response);
            var outcome = response.StatusCode switch
            {
                >= HttpStatusCode.OK and < HttpStatusCode.MultipleChoices => ApiOutcome.Ok,
                HttpStatusCode.Unauthorized => ApiOutcome.Revoked,
                HttpStatusCode.Forbidden => ApiOutcome.Forbidden,
                HttpStatusCode.NotFound => ApiOutcome.NotFound,
                HttpStatusCode.TooManyRequests => ApiOutcome.RateLimited,
                _ => ApiOutcome.Failed
            };

            return new ApiResponse(outcome, (int)response.StatusCode, json);
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException)
        {
            return new ApiResponse(ApiOutcome.Unreachable, 0, null);
        }
    }

    private static async Task<JsonElement?> ReadJsonAsync(HttpResponseMessage response)
    {
        var mediaType = response.Content.Headers.ContentType?.MediaType ?? string.Empty;
        if (!mediaType.Contains("json", StringComparison.OrdinalIgnoreCase))
            return null;

        try
        {
            using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string GetString(JsonElement element, string name)
    {
        return element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }
}
