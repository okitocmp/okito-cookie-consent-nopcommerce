using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nop.Core;
using Nop.Core.Infrastructure;
using Nop.Plugin.Widgets.OkitoCookieConsent.Services;
using Nop.Web.Framework.Infrastructure.Extensions;

namespace Nop.Plugin.Widgets.OkitoCookieConsent.Infrastructure;

/// <summary>
/// Represents object for the configuring services on application startup
/// </summary>
public class NopStartup : INopStartup
{
    /// <summary>
    /// Add and configure any of the middleware
    /// </summary>
    /// <param name="services">Collection of service descriptors</param>
    /// <param name="configuration">Configuration of the application</param>
    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpClient(OkitoDefaults.HTTP_CLIENT_NAME, OkitoCdnClient.Configure).WithProxy();

        //the connection key must never follow a redirect to another host
        var apiClientBuilder = services.AddHttpClient(OkitoApiClient.HTTP_CLIENT_NAME, OkitoCdnClient.Configure);
        apiClientBuilder.WithProxy();
        apiClientBuilder.ConfigurePrimaryHttpMessageHandler((handler, _) =>
        {
            if (handler is HttpClientHandler clientHandler)
                clientHandler.AllowAutoRedirect = false;
        });

        //singletons: they hold the answers every page of the application shares
        services.AddSingleton(_ => new LastKnownStore(CommonHelper.DefaultFileProvider.MapPath(OkitoDefaults.STORAGE_PATH)));
        services.AddSingleton(provider => new OkitoCdnClient(provider.GetRequiredService<IHttpClientFactory>(),
            TimeProvider.System, GetCdnBaseUrl(configuration)));
        services.AddSingleton(provider => new OkitoCdnService(provider.GetRequiredService<OkitoCdnClient>(),
            provider.GetRequiredService<LastKnownStore>(), TimeProvider.System));

        services.AddSingleton(provider => CreateApiClient(provider.GetRequiredService<IHttpClientFactory>(), configuration));


        services.AddScoped<OkitoHeadService>();
        services.AddScoped<OkitoLocaleInstaller>();
    }

    /// <summary>
    /// Configure the using of added middleware
    /// </summary>
    /// <param name="application">Builder for configuring an application's request pipeline</param>
    public void Configure(IApplicationBuilder application)
    {
    }

    /// <summary>
    /// Gets order of this startup configuration implementation
    /// </summary>
    public int Order => 3000;

    private static string GetCdnBaseUrl(IConfiguration configuration)
    {
        return GetUrl(configuration, OkitoDefaults.CDN_BASE_URL_CONFIG_KEY) ?? OkitoDefaults.CDN_BASE_URL;
    }

    private static OkitoApiClient CreateApiClient(IHttpClientFactory httpClientFactory, IConfiguration configuration)
    {
        //a test dashboard may also receive connection keys, besides the real Okito origins
        var testUrl = GetUrl(configuration, OkitoDefaults.APP_BASE_URL_CONFIG_KEY);
        var origins = testUrl is null ? OkitoConnection.KnownApiOrigins : [.. OkitoConnection.KnownApiOrigins, testUrl];

        return new OkitoApiClient(httpClientFactory, testUrl ?? OkitoDefaults.DASHBOARD_URL, origins);
    }

    private static string GetUrl(IConfiguration configuration, string key)
    {
        return Uri.TryCreate(configuration[key], UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            ? uri.GetLeftPart(UriPartial.Path).TrimEnd('/')
            : null;
    }
}
