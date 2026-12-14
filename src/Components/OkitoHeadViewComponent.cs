using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using Nop.Plugin.Widgets.OkitoCookieConsent.Services;
using Nop.Web.Framework.Components;

namespace Nop.Plugin.Widgets.OkitoCookieConsent.Components;

/// <summary>
/// Prints the head block in the head_html_tag widget zone, but only on pages
/// where <see cref="Infrastructure.EventConsumer"/> has not: themes with their
/// own _Root.Head.cshtml may not publish the event it waits for. This place is
/// later in the head, which is why it is the second choice.
/// </summary>
public class OkitoHeadViewComponent : NopViewComponent
{
    #region Fields

    protected readonly OkitoHeadService _headService;

    #endregion

    #region Ctor

    public OkitoHeadViewComponent(OkitoHeadService headService)
    {
        _headService = headService;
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
        return new HtmlContentViewComponentResult(new HtmlString(await _headService.TakeHeadHtmlAsync()));
    }

    #endregion
}
