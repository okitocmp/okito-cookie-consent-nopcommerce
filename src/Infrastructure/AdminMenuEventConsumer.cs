using Nop.Plugin.Widgets.OkitoCookieConsent.Services;
using Nop.Services.Cms;
using Nop.Services.Events;
using Nop.Services.Localization;
using Nop.Services.Security;
using Nop.Web.Framework.Events;
using Nop.Web.Framework.Menu;

namespace Nop.Plugin.Widgets.OkitoCookieConsent.Infrastructure;

/// <summary>
/// Adds "Okito" to the admin menu: the Okito dashboard of the connected website
/// </summary>
public class AdminMenuEventConsumer : IConsumer<AdminMenuCreatedEvent>
{
    #region Fields

    protected readonly ILocalizationService _localizationService;
    protected readonly IWidgetPluginManager _widgetPluginManager;

    #endregion

    #region Ctor

    public AdminMenuEventConsumer(ILocalizationService localizationService,
        IWidgetPluginManager widgetPluginManager)
    {
        _localizationService = localizationService;
        _widgetPluginManager = widgetPluginManager;
    }

    #endregion

    #region Methods

    /// <summary>
    /// Handle admin menu created event
    /// </summary>
    /// <param name="eventMessage">Event message</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    public async Task HandleEventAsync(AdminMenuCreatedEvent eventMessage)
    {
        //only installed plugins are loaded; the event can come before the installation is complete
        if (await _widgetPluginManager.LoadPluginBySystemNameAsync(OkitoDefaults.SYSTEM_NAME) is null)
            return;

        var item = new AdminMenuItem
        {
            SystemName = OkitoDefaults.MENU_SYSTEM_NAME,
            Title = await _localizationService.GetResourceAsync($"{OkitoDefaults.RESOURCE_PREFIX}.Menu"),
            IconClass = "fas fa-cookie-bite",
            Url = eventMessage.GetMenuItemUrl("OkitoCookieConsent", "Dashboard"),
            PermissionNames = new List<string> { StandardPermission.Configuration.MANAGE_WIDGETS }
        };

        if (!eventMessage.RootMenuItem.InsertBefore("Configuration", item))
            eventMessage.RootMenuItem.ChildNodes.Add(item);
    }

    #endregion
}
