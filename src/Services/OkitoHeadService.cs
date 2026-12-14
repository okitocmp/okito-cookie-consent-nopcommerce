using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Nop.Core;
using Nop.Services.Cms;
using Nop.Services.Logging;
using Nop.Web.Framework;

namespace Nop.Plugin.Widgets.OkitoCookieConsent.Services;

/// <summary>
/// Decides whether, and what, the plugin prints on the current page
/// </summary>
public class OkitoHeadService
{
    #region Fields

    private static readonly object _printedKey = new();

    protected readonly IHttpContextAccessor _httpContextAccessor;
    protected readonly ILogger _logger;
    protected readonly IStoreContext _storeContext;
    protected readonly IWidgetPluginManager _widgetPluginManager;
    protected readonly IWorkContext _workContext;
    protected readonly OkitoCdnService _cdnService;
    protected readonly OkitoSettings _settings;

    #endregion

    #region Ctor

    public OkitoHeadService(IHttpContextAccessor httpContextAccessor,
        ILogger logger,
        IStoreContext storeContext,
        IWidgetPluginManager widgetPluginManager,
        IWorkContext workContext,
        OkitoCdnService cdnService,
        OkitoSettings settings)
    {
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
        _storeContext = storeContext;
        _widgetPluginManager = widgetPluginManager;
        _workContext = workContext;
        _cdnService = cdnService;
        _settings = settings;
    }

    #endregion

    #region Methods

    /// <summary>
    /// Whether the banner runs on the current page: a public page of a store
    /// where the plugin is on and has a valid Website Key
    /// </summary>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the check result
    /// </returns>
    public async Task<bool> IsActiveAsync()
    {
        if (!_settings.Enabled || !WebsiteKey.TryNormalize(_settings.WebsiteKey, out _))
            return false;

        if (_httpContextAccessor.HttpContext?.GetRouteValue("area") is string area && area.Equals(AreaNames.ADMIN, StringComparison.OrdinalIgnoreCase))
            return false;

        //event consumers also run when the widget is inactive or limited to other stores, or the plugin is not installed
        var customer = await _workContext.GetCurrentCustomerAsync();
        var store = await _storeContext.GetCurrentStoreAsync();
        return await _widgetPluginManager.IsPluginActiveAsync(OkitoDefaults.SYSTEM_NAME, customer, store.Id);
    }

    /// <summary>
    /// Get the page head block, once per page: later calls for the same page
    /// get an empty text
    /// </summary>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the HTML
    /// </returns>
    public async Task<string> TakeHeadHtmlAsync()
    {
        try
        {
            var items = _httpContextAccessor.HttpContext?.Items;
            if (items is null || items.ContainsKey(_printedKey) || !await IsActiveAsync())
                return string.Empty;

            var html = _cdnService.BuildHead(_settings.WebsiteKey, _settings.EarlyBlocker);
            items[_printedKey] = true;

            return html;
        }
        catch (Exception exception)
        {
            //a store page without the banner is better than no store page
            await _logger.ErrorAsync($"Okito Cookie Consent: {exception.Message}", exception);
            return string.Empty;
        }
    }

    #endregion
}
