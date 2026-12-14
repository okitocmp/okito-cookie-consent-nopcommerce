using Nop.Core.Domain.Cms;
using Nop.Plugin.Widgets.OkitoCookieConsent.Components;
using Nop.Plugin.Widgets.OkitoCookieConsent.Services;
using Nop.Services.Cms;
using Nop.Services.Configuration;
using Nop.Services.Localization;
using Nop.Services.Plugins;
using Nop.Services.Stores;
using Nop.Web.Framework.Infrastructure;
using Nop.Web.Framework.Mvc.Routing;

namespace Nop.Plugin.Widgets.OkitoCookieConsent;

/// <summary>
/// Represents the Okito Cookie Consent plugin
/// </summary>
public class OkitoPlugin : BasePlugin, IWidgetPlugin
{
    #region Fields

    protected readonly ILocalizationService _localizationService;
    protected readonly INopUrlHelper _nopUrlHelper;
    protected readonly ISettingService _settingService;
    protected readonly IStoreService _storeService;
    protected readonly LastKnownStore _lastKnownStore;
    protected readonly OkitoApiClient _apiClient;
    protected readonly OkitoLocaleInstaller _localeInstaller;
    protected readonly WidgetSettings _widgetSettings;

    #endregion

    #region Ctor

    public OkitoPlugin(ILocalizationService localizationService,
        INopUrlHelper nopUrlHelper,
        ISettingService settingService,
        IStoreService storeService,
        LastKnownStore lastKnownStore,
        OkitoApiClient apiClient,
        OkitoLocaleInstaller localeInstaller,
        WidgetSettings widgetSettings)
    {
        _localizationService = localizationService;
        _nopUrlHelper = nopUrlHelper;
        _settingService = settingService;
        _storeService = storeService;
        _lastKnownStore = lastKnownStore;
        _apiClient = apiClient;
        _localeInstaller = localeInstaller;
        _widgetSettings = widgetSettings;
    }

    #endregion

    #region Methods

    /// <summary>
    /// Gets a configuration page URL
    /// </summary>
    public override string GetConfigurationPageUrl()
    {
        return _nopUrlHelper.RouteUrl(OkitoDefaults.CONFIGURATION_ROUTE_NAME);
    }

    /// <summary>
    /// Gets widget zones where this widget should be rendered
    /// </summary>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the widget zones
    /// </returns>
    public Task<IList<string>> GetWidgetZonesAsync()
    {
        return Task.FromResult<IList<string>>(
        [
            PublicWidgetZones.HeadHtmlTag,
            PublicWidgetZones.CustomerTopicDetailsBottom
        ]);
    }

    /// <summary>
    /// Gets a type of a view component for displaying widget
    /// </summary>
    /// <param name="widgetZone">Name of the widget zone</param>
    /// <returns>View component type</returns>
    public Type GetWidgetViewComponent(string widgetZone)
    {
        return widgetZone == PublicWidgetZones.HeadHtmlTag
            ? typeof(OkitoHeadViewComponent)
            : typeof(OkitoCookieTableViewComponent);
    }

    /// <summary>
    /// Install the plugin
    /// </summary>
    /// <returns>A task that represents the asynchronous operation</returns>
    public override async Task InstallAsync()
    {
        await _settingService.SaveSettingAsync(new OkitoSettings());

        //active from the start, so the merchant has one switch to turn on (the plugin's own), not two
        if (!_widgetSettings.ActiveWidgetSystemNames.Contains(OkitoDefaults.SYSTEM_NAME))
        {
            _widgetSettings.ActiveWidgetSystemNames.Add(OkitoDefaults.SYSTEM_NAME);
            await _settingService.SaveSettingAsync(_widgetSettings);
        }

        await _localeInstaller.InstallAsync();

        await base.InstallAsync();
    }

    /// <summary>
    /// Update the plugin
    /// </summary>
    /// <param name="currentVersion">Current version of plugin</param>
    /// <param name="targetVersion">New version of plugin</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    public override async Task UpdateAsync(string currentVersion, string targetVersion)
    {
        //settings need no step: one that a new version adds has its default until it is saved
        await _localeInstaller.InstallAsync();

        await base.UpdateAsync(currentVersion, targetVersion);
    }

    /// <summary>
    /// Uninstall the plugin
    /// </summary>
    /// <returns>A task that represents the asynchronous operation</returns>
    public override async Task UninstallAsync()
    {
        if (_widgetSettings.ActiveWidgetSystemNames.Remove(OkitoDefaults.SYSTEM_NAME))
            await _settingService.SaveSettingAsync(_widgetSettings);

        await DisconnectAllAsync();
        await _settingService.DeleteSettingAsync<OkitoSettings>();
        await _localizationService.DeleteLocaleResourcesAsync(OkitoDefaults.RESOURCE_PREFIX);
        _lastKnownStore.Clear();

        await base.UninstallAsync();
    }

    #endregion

    #region Utilities

    /// <summary>
    /// Ends the store's connections in Okito, so no working key stays behind.
    /// Best effort: uninstalling never fails because Okito cannot be reached
    /// (the merchant can still remove a connection in the Okito dashboard).
    /// </summary>
    protected virtual async Task DisconnectAllAsync()
    {
        var tokens = new HashSet<string>();
        foreach (var storeId in (await _storeService.GetAllStoresAsync()).Select(store => store.Id).Prepend(0))
        {
            var connection = (await _settingService.LoadSettingAsync<OkitoSettings>(storeId)).GetConnection(_apiClient.AllowedApiOrigins);
            if (connection is not null && tokens.Add(connection.Token))
                await _apiClient.SendAsync(connection, HttpMethod.Post, OkitoApiClient.DISCONNECT_PATH);
        }
    }

    #endregion

    #region Properties

    /// <summary>
    /// Gets a value indicating whether to hide this plugin on the widget list page in the admin area
    /// </summary>
    public bool HideInWidgetList => false;

    #endregion
}
