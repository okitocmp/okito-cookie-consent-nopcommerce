using System.Net;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Nop.Core;
using Nop.Core.Domain;
using Nop.Plugin.Widgets.OkitoCookieConsent.Models;
using Nop.Plugin.Widgets.OkitoCookieConsent.Services;
using Nop.Services.Cms;
using Nop.Services.Configuration;
using Nop.Services.Localization;
using Nop.Services.Messages;
using Nop.Services.Security;
using Nop.Services.Stores;
using Nop.Services.Topics;
using Nop.Web.Framework;
using Nop.Web.Framework.Controllers;
using Nop.Web.Framework.Mvc.Filters;

namespace Nop.Plugin.Widgets.OkitoCookieConsent.Controllers;

[Area(AreaNames.ADMIN)]
[AuthorizeAdmin]
[AutoValidateAntiforgeryToken]
public class OkitoCookieConsentController : BasePluginController
{
    #region Fields

    //how long saving waits for Okito; the requests go on in the background after that
    private static readonly TimeSpan _maxRenewalWait = TimeSpan.FromSeconds(3);

    //the contract asks for exactly this path (docs/connect-contract.md)
    private const string CONNECTED_PATH = "Admin/OkitoCookieConsent/Connected";

    protected readonly IDataProtectionProvider _dataProtectionProvider;
    protected readonly ILocalizationService _localizationService;
    protected readonly INotificationService _notificationService;
    protected readonly ISettingService _settingService;
    protected readonly IStoreContext _storeContext;
    protected readonly IStoreService _storeService;
    protected readonly ITopicService _topicService;
    protected readonly IWidgetPluginManager _widgetPluginManager;
    protected readonly IWorkContext _workContext;
    protected readonly OkitoApiClient _apiClient;
    protected readonly OkitoCdnClient _cdnClient;
    protected readonly OkitoCdnService _cdnService;

    #endregion

    #region Ctor

    public OkitoCookieConsentController(IDataProtectionProvider dataProtectionProvider,
        ILocalizationService localizationService,
        INotificationService notificationService,
        ISettingService settingService,
        IStoreContext storeContext,
        IStoreService storeService,
        ITopicService topicService,
        IWidgetPluginManager widgetPluginManager,
        IWorkContext workContext,
        OkitoApiClient apiClient,
        OkitoCdnClient cdnClient,
        OkitoCdnService cdnService)
    {
        _dataProtectionProvider = dataProtectionProvider;
        _localizationService = localizationService;
        _notificationService = notificationService;
        _settingService = settingService;
        _storeContext = storeContext;
        _storeService = storeService;
        _topicService = topicService;
        _widgetPluginManager = widgetPluginManager;
        _workContext = workContext;
        _apiClient = apiClient;
        _cdnClient = cdnClient;
        _cdnService = cdnService;
    }

    #endregion

    #region Utilities

    private Task<string> GetTextAsync(string name)
    {
        return _localizationService.GetResourceAsync($"{OkitoDefaults.RESOURCE_PREFIX}.{name}");
    }

    /// <summary>
    /// Prepare the parts of the model that are not settings
    /// </summary>
    private async Task PrepareModelAsync(ConfigurationModel model, int storeScope, OkitoSettings saved)
    {
        model.ActiveStoreScopeConfiguration = storeScope;

        var connection = saved.GetConnection(_apiClient.AllowedApiOrigins);
        model.Connection = new ConnectionModel
        {
            IsConnected = connection is not null,
            Domain = connection?.Domain,
            IsInherited = connection is not null && storeScope > 0
                && !await _settingService.SettingExistsAsync(saved, x => x.ConnectionToken, storeScope)
        };

        model.AvailableTopics.Add(new SelectListItem(await GetTextAsync("Fields.CookieTableTopicId.None"), "0"));
        foreach (var topic in await _topicService.GetAllTopicsAsync(storeScope, ignoreAcl: true, showHidden: true))
        {
            var name = string.IsNullOrEmpty(topic.SystemName) ? topic.Title : topic.SystemName;
            model.AvailableTopics.Add(new SelectListItem(name, topic.Id.ToString()));
        }

        var widget = await _widgetPluginManager.LoadPluginBySystemNameAsync(OkitoDefaults.SYSTEM_NAME);
        if (widget is not null && !_widgetPluginManager.IsPluginActive(widget))
            model.Warnings.Add(await GetTextAsync("Warning.Inactive"));

        if (saved.Enabled && string.IsNullOrEmpty(saved.WebsiteKey))
            model.Warnings.Add(await GetTextAsync("Warning.NoKey"));
        else if (!saved.Enabled)
            model.Warnings.Add(await GetTextAsync("Warning.Off"));

        var storesWithNotice = new List<string>();
        foreach (var store in await _storeService.GetAllStoresAsync())
        {
            if (storeScope > 0 && store.Id != storeScope)
                continue;

            if ((await _settingService.LoadSettingAsync<StoreInformationSettings>(store.Id)).DisplayEuCookieLawWarning)
                storesWithNotice.Add(WebUtility.HtmlEncode(store.Name));
        }

        if (storesWithNotice.Any())
        {
            model.Warnings.Add(string.Format(await GetTextAsync("Warning.NopCookieNotice"),
                string.Join(", ", storesWithNotice), Url.Action("GeneralCommon", "Setting", new { area = AreaNames.ADMIN })));
        }
    }


    /// <summary>
    /// Saves a connection (or removes it, when null) in a store scope. A new
    /// connection also sets the Website Key and turns the banner on, as the
    /// WordPress plugin's "Connect with Okito" does.
    /// </summary>
    private async Task SaveConnectionAsync(int storeScope, OkitoConnection connection, string websiteKey)
    {
        var settings = await _settingService.LoadSettingAsync<OkitoSettings>(storeScope);
        var forStore = storeScope > 0 && connection is not null;

        settings.ConnectionToken = connection?.Token ?? string.Empty;
        settings.ConnectionApiBaseUrl = connection?.ApiBaseUrl ?? string.Empty;
        settings.ConnectionWebsiteId = connection?.WebsiteId ?? string.Empty;
        settings.ConnectionDomain = connection?.Domain ?? string.Empty;
        settings.ConnectionId = connection?.ConnectionId ?? string.Empty;
        await _settingService.SaveSettingOverridablePerStoreAsync(settings, x => x.ConnectionToken, forStore, storeScope, false);
        await _settingService.SaveSettingOverridablePerStoreAsync(settings, x => x.ConnectionApiBaseUrl, forStore, storeScope, false);
        await _settingService.SaveSettingOverridablePerStoreAsync(settings, x => x.ConnectionWebsiteId, forStore, storeScope, false);
        await _settingService.SaveSettingOverridablePerStoreAsync(settings, x => x.ConnectionDomain, forStore, storeScope, false);
        await _settingService.SaveSettingOverridablePerStoreAsync(settings, x => x.ConnectionId, forStore, storeScope, false);

        if (connection is not null && WebsiteKey.TryNormalize(websiteKey, out var key))
        {
            settings.WebsiteKey = key;
            settings.Enabled = true;
            await _settingService.SaveSettingOverridablePerStoreAsync(settings, x => x.WebsiteKey, forStore, storeScope, false);
            await _settingService.SaveSettingOverridablePerStoreAsync(settings, x => x.Enabled, forStore, storeScope, false);
        }

        await _settingService.ClearCacheAsync();

        if (connection is not null && WebsiteKey.TryNormalize(websiteKey, out var savedKey))
            await _cdnService.RenewAsync(savedKey, settings.EarlyBlocker, _maxRenewalWait);
    }

    private async Task<IActionResult> ConnectedViewAsync(bool success, string message)
    {
        var model = new ConnectedModel { Success = success, Message = await GetTextAsync(message) };

        return View("~/Plugins/Widgets.OkitoCookieConsent/Views/Connected.cshtml", model);
    }


    private async Task<OkitoConnection> GetConnectionAsync()
    {
        var storeScope = await _storeContext.GetActiveStoreScopeConfigurationAsync();
        var settings = await _settingService.LoadSettingAsync<OkitoSettings>(storeScope);

        return settings.GetConnection(_apiClient.AllowedApiOrigins);
    }


    #endregion

    #region Methods

    [CheckPermission(StandardPermission.Configuration.MANAGE_WIDGETS)]
    public async Task<IActionResult> Configure()
    {
        //load settings for a chosen store scope
        var storeScope = await _storeContext.GetActiveStoreScopeConfigurationAsync();
        var settings = await _settingService.LoadSettingAsync<OkitoSettings>(storeScope);

        var model = new ConfigurationModel
        {
            Enabled = settings.Enabled,
            WebsiteKey = settings.WebsiteKey,
            EarlyBlocker = settings.EarlyBlocker,
            CookieTableTopicId = settings.CookieTableTopicId
        };

        if (storeScope > 0)
        {
            model.Enabled_OverrideForStore = await _settingService.SettingExistsAsync(settings, x => x.Enabled, storeScope);
            model.WebsiteKey_OverrideForStore = await _settingService.SettingExistsAsync(settings, x => x.WebsiteKey, storeScope);
            model.EarlyBlocker_OverrideForStore = await _settingService.SettingExistsAsync(settings, x => x.EarlyBlocker, storeScope);
            model.CookieTableTopicId_OverrideForStore = await _settingService.SettingExistsAsync(settings, x => x.CookieTableTopicId, storeScope);
        }

        await PrepareModelAsync(model, storeScope, settings);

        return View("~/Plugins/Widgets.OkitoCookieConsent/Views/Configure.cshtml", model);
    }

    [HttpPost]
    [CheckPermission(StandardPermission.Configuration.MANAGE_WIDGETS)]
    public async Task<IActionResult> Configure(ConfigurationModel model)
    {
        var storeScope = await _storeContext.GetActiveStoreScopeConfigurationAsync();

        //a store that does not override the key posts none (the field is disabled)
        var isKeyPosted = storeScope == 0 || model.WebsiteKey_OverrideForStore;
        var websiteKey = string.Empty;
        if (isKeyPosted && !string.IsNullOrWhiteSpace(model.WebsiteKey) && !WebsiteKey.TryNormalize(model.WebsiteKey, out websiteKey))
        {
            ModelState.AddModelError(nameof(model.WebsiteKey), await GetTextAsync("Fields.WebsiteKey.Invalid"));
            await PrepareModelAsync(model, storeScope, await _settingService.LoadSettingAsync<OkitoSettings>(storeScope));

            return View("~/Plugins/Widgets.OkitoCookieConsent/Views/Configure.cshtml", model);
        }

        var settings = await _settingService.LoadSettingAsync<OkitoSettings>(storeScope);
        settings.Enabled = model.Enabled;
        settings.WebsiteKey = websiteKey;
        settings.EarlyBlocker = model.EarlyBlocker;
        settings.CookieTableTopicId = model.CookieTableTopicId;

        /* We do not clear cache after each setting update.
         * This behavior can increase performance because cached settings will not be cleared
         * and loaded from database after each update */
        await _settingService.SaveSettingOverridablePerStoreAsync(settings, x => x.Enabled, model.Enabled_OverrideForStore, storeScope, false);
        await _settingService.SaveSettingOverridablePerStoreAsync(settings, x => x.WebsiteKey, model.WebsiteKey_OverrideForStore, storeScope, false);
        await _settingService.SaveSettingOverridablePerStoreAsync(settings, x => x.EarlyBlocker, model.EarlyBlocker_OverrideForStore, storeScope, false);
        await _settingService.SaveSettingOverridablePerStoreAsync(settings, x => x.CookieTableTopicId, model.CookieTableTopicId_OverrideForStore, storeScope, false);

        //now clear settings cache
        await _settingService.ClearCacheAsync();

        //ask Okito now, so the first page already has the right head; saving again also picks up changes made in the Okito dashboard
        var saved = await _settingService.LoadSettingAsync<OkitoSettings>(storeScope);
        if (saved.Enabled && WebsiteKey.TryNormalize(saved.WebsiteKey, out var savedKey))
            await _cdnService.RenewAsync(savedKey, saved.EarlyBlocker, _maxRenewalWait);

        _notificationService.SuccessNotification(await _localizationService.GetResourceAsync("Admin.Plugins.Saved"));

        return RedirectToAction(nameof(Configure));
    }

    [HttpPost]
    [CheckPermission(StandardPermission.Configuration.MANAGE_WIDGETS)]
    public async Task<IActionResult> TestConnection(string websiteKey)
    {
        if (string.IsNullOrWhiteSpace(websiteKey))
            return Json(new { success = false, message = await GetTextAsync("Test.EmptyKey") });

        if (!WebsiteKey.TryNormalize(websiteKey, out var key))
            return Json(new { success = false, message = await GetTextAsync("Fields.WebsiteKey.Invalid") });

        var (result, status) = await _cdnClient.TestAsync(key);
        var message = string.Format(await GetTextAsync($"Test.{result}"), status);

        return Json(new { success = result == ConnectionTestResult.Success, message });
    }


    [CheckPermission(StandardPermission.Configuration.MANAGE_WIDGETS)]
    public async Task<IActionResult> Connect()
    {
        var storeScope = await _storeContext.GetActiveStoreScopeConfigurationAsync();
        var customer = await _workContext.GetCurrentCustomerAsync();
        var store = storeScope > 0
            ? await _storeService.GetStoreByIdAsync(storeScope) ?? await _storeContext.GetCurrentStoreAsync()
            : await _storeContext.GetCurrentStoreAsync();
        var language = await _workContext.GetWorkingLanguageAsync();

        //the popup returns to the address the admin is using now
        var returnUrl = $"{Request.Scheme}://{Request.Host}{Request.PathBase}/{CONNECTED_PATH}";
        var request = ConnectRequest.Create(storeScope, customer.Id, returnUrl);

        Response.Cookies.Append(ConnectRequest.COOKIE_NAME, request.Protect(_dataProtectionProvider, DateTimeOffset.UtcNow), new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            //Lax: the cookie must come back with Okito's top-level redirect
            SameSite = SameSiteMode.Lax,
            Path = $"{Request.PathBase}/Admin/OkitoCookieConsent",
            MaxAge = ConnectRequest.Lifetime,
            IsEssential = true
        });

        return Redirect(request.GetPopupUrl(_apiClient.AppBaseUrl, store.Url, store.Name, language.UniqueSeoCode));
    }

    [CheckPermission(StandardPermission.Configuration.MANAGE_WIDGETS)]
    public async Task<IActionResult> Connected(string code, string state, string error)
    {
        var request = ConnectRequest.Unprotect(_dataProtectionProvider, Request.Cookies[ConnectRequest.COOKIE_NAME]);
        Response.Cookies.Delete(ConnectRequest.COOKIE_NAME, new CookieOptions { Path = $"{Request.PathBase}/Admin/OkitoCookieConsent" });

        var customer = await _workContext.GetCurrentCustomerAsync();
        if (request is null || request.CustomerId != customer.Id || !request.IsState(state))
            return await ConnectedViewAsync(false, "Connect.Expired");

        if (!string.IsNullOrEmpty(error) || string.IsNullOrEmpty(code))
            return await ConnectedViewAsync(false, error == "access_denied" ? "Connect.Cancelled" : "Connect.Failed");

        var result = await _apiClient.ExchangeAsync(code, request.CodeVerifier, request.ReturnUrl);
        if (result.Connection is null)
        {
            return await ConnectedViewAsync(false, result.Error switch
            {
                nameof(ApiOutcome.Unreachable) => "Connect.Unreachable",
                "invalid_grant" => "Connect.Expired",
                _ => "Connect.Failed"
            });
        }

        await SaveConnectionAsync(request.StoreScope, result.Connection, result.WebsiteKey);

        return await ConnectedViewAsync(true, "Connect.Success");
    }

    [HttpPost]
    [CheckPermission(StandardPermission.Configuration.MANAGE_WIDGETS)]
    public async Task<IActionResult> Disconnect()
    {
        var storeScope = await _storeContext.GetActiveStoreScopeConfigurationAsync();
        var settings = await _settingService.LoadSettingAsync<OkitoSettings>(storeScope);

        //a store that uses the connection of all stores must not end it for the others
        if (storeScope > 0 && !await _settingService.SettingExistsAsync(settings, x => x.ConnectionToken, storeScope))
            return RedirectToAction(nameof(Configure));

        var connection = settings.GetConnection(_apiClient.AllowedApiOrigins);
        if (connection is not null)
        {
            var response = await _apiClient.SendAsync(connection, HttpMethod.Post, OkitoApiClient.DISCONNECT_PATH);
            if (response.Outcome is not (ApiOutcome.Ok or ApiOutcome.Revoked))
                _notificationService.WarningNotification(await GetTextAsync("Disconnect.NotReached"));
        }

        await SaveConnectionAsync(storeScope, null, null);
        _notificationService.SuccessNotification(await GetTextAsync("Disconnect.Done"));

        return RedirectToAction(nameof(Configure));
    }


    /// <summary>
    /// The Okito dashboard of the connected website, in the nopCommerce admin
    /// </summary>
    [CheckPermission(StandardPermission.Configuration.MANAGE_WIDGETS)]
    public async Task<IActionResult> Dashboard()
    {
        var connection = await GetConnectionAsync();
        var model = new DashboardModel { IsConnected = connection is not null, Domain = connection?.Domain };

        return View("~/Plugins/Widgets.OkitoCookieConsent/Views/Dashboard.cshtml", model);
    }

    /// <summary>
    /// A short-lived address of the Okito dashboard for the frame on the Dashboard page
    /// </summary>
    /// <param name="origin">Origin of the admin page, as the browser sees it (behind a proxy it can differ from this request's)</param>
    [HttpPost]
    [CheckPermission(StandardPermission.Configuration.MANAGE_WIDGETS)]
    public async Task<IActionResult> Launch(string origin)
    {
        var connection = await GetConnectionAsync();
        if (connection is null)
            return Json(new { status = "notConnected" });

        var adminOrigin = OkitoApiClient.NormalizeOrigin(origin);
        if (adminOrigin is null)
            return Json(new { status = "unreachable" });

        var (outcome, url) = await _apiClient.LaunchAsync(connection, adminOrigin);
        return outcome switch
        {
            ApiOutcome.Ok => Json(new { status = "ok", url }),
            ApiOutcome.Revoked => Json(new { status = "revoked" }),
            _ => Json(new { status = "unreachable" })
        };
    }

    #endregion
}
