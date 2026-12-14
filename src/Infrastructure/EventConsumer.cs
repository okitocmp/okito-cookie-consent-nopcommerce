using Nop.Core.Domain.Localization;
using Nop.Core.Events;
using Nop.Plugin.Widgets.OkitoCookieConsent.Services;
using Nop.Services.Cms;
using Nop.Services.Events;
using Nop.Web.Framework.Events;

namespace Nop.Plugin.Widgets.OkitoCookieConsent.Infrastructure;

/// <summary>
/// Represents plugin event consumer
/// </summary>
public class EventConsumer : IConsumer<PageRenderingEvent>, IConsumer<EntityInsertedEvent<Language>>
{
    #region Fields

    protected readonly IWidgetPluginManager _widgetPluginManager;
    protected readonly OkitoHeadService _headService;
    protected readonly OkitoLocaleInstaller _localeInstaller;

    #endregion

    #region Ctor

    public EventConsumer(IWidgetPluginManager widgetPluginManager,
        OkitoHeadService headService,
        OkitoLocaleInstaller localeInstaller)
    {
        _widgetPluginManager = widgetPluginManager;
        _headService = headService;
        _localeInstaller = localeInstaller;
    }

    #endregion

    #region Methods

    /// <summary>
    /// Handle page rendering event: print the head block
    /// </summary>
    /// <param name="eventMessage">Event message</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    /// <remarks>
    /// The layout publishes this event before it writes the head and prints the
    /// custom head parts first, right after the meta tags: before the custom
    /// tags of the SEO settings, the theme's Head view, the CSS files and the
    /// head_html_tag widget zone (Google Analytics, Facebook Pixel). "Append"
    /// in nopCommerce puts the part in front of the ones already there.
    /// </remarks>
    public async Task HandleEventAsync(PageRenderingEvent eventMessage)
    {
        eventMessage.Helper.AppendHeadCustomParts(await _headService.TakeHeadHtmlAsync());
    }

    /// <summary>
    /// Handle language inserted event: a language added after the plugin was
    /// installed gets the plugin's texts too
    /// </summary>
    /// <param name="eventMessage">Event message</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    public async Task HandleEventAsync(EntityInsertedEvent<Language> eventMessage)
    {
        if (await _widgetPluginManager.LoadPluginBySystemNameAsync(OkitoDefaults.SYSTEM_NAME) is not null)
            await _localeInstaller.InstallAsync(eventMessage.Entity);
    }

    #endregion
}
