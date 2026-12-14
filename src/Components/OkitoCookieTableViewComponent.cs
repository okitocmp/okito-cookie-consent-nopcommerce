using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using Nop.Plugin.Widgets.OkitoCookieConsent.Services;
using Nop.Web.Framework.Components;
using Nop.Web.Models.Topics;

namespace Nop.Plugin.Widgets.OkitoCookieConsent.Components;

/// <summary>
/// Prints the cookie table below the text of the topic chosen in the settings.
/// The Okito script fills it in the visitor's browser.
/// </summary>
public class OkitoCookieTableViewComponent : NopViewComponent
{
    #region Fields

    protected readonly OkitoHeadService _headService;
    protected readonly OkitoSettings _settings;

    #endregion

    #region Ctor

    public OkitoCookieTableViewComponent(OkitoHeadService headService, OkitoSettings settings)
    {
        _headService = headService;
        _settings = settings;
    }

    #endregion

    #region Methods

    /// <summary>
    /// Invoke view component
    /// </summary>
    /// <param name="widgetZone">Widget zone name</param>
    /// <param name="additionalData">Additional data</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the view component result
    /// </returns>
    public async Task<IViewComponentResult> InvokeAsync(string widgetZone, object additionalData)
    {
        if (additionalData is not TopicModel topic || topic.Id == 0 || topic.Id != _settings.CookieTableTopicId)
            return Content(string.Empty);

        //the merchant already placed the table inside the text
        if (topic.Body?.Contains("data-okito-cookie-table", StringComparison.OrdinalIgnoreCase) == true)
            return Content(string.Empty);

        //without the script nothing fills the table
        if (!await _headService.IsActiveAsync())
            return Content(string.Empty);

        return new HtmlContentViewComponentResult(new HtmlString(OkitoDefaults.COOKIE_TABLE_HTML));
    }

    #endregion
}
