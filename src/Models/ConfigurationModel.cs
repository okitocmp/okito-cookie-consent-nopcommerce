using Microsoft.AspNetCore.Mvc.Rendering;
using Nop.Web.Framework.Models;
using Nop.Web.Framework.Mvc.ModelBinding;

namespace Nop.Plugin.Widgets.OkitoCookieConsent.Models;

/// <summary>
/// Represents a configuration model
/// </summary>
public record ConfigurationModel : BaseNopModel
{
    public int ActiveStoreScopeConfiguration { get; set; }

    [NopResourceDisplayName("Plugins.Widgets.OkitoCookieConsent.Fields.Enabled")]
    public bool Enabled { get; set; }
    public bool Enabled_OverrideForStore { get; set; }

    [NopResourceDisplayName("Plugins.Widgets.OkitoCookieConsent.Fields.WebsiteKey")]
    public string WebsiteKey { get; set; }
    public bool WebsiteKey_OverrideForStore { get; set; }

    [NopResourceDisplayName("Plugins.Widgets.OkitoCookieConsent.Fields.EarlyBlocker")]
    public bool EarlyBlocker { get; set; }
    public bool EarlyBlocker_OverrideForStore { get; set; }

    [NopResourceDisplayName("Plugins.Widgets.OkitoCookieConsent.Fields.CookieTableTopicId")]
    public int CookieTableTopicId { get; set; }
    public bool CookieTableTopicId_OverrideForStore { get; set; }

    public IList<SelectListItem> AvailableTopics { get; set; } = new List<SelectListItem>();

    public ConnectionModel Connection { get; set; } = new();

    /// <summary>
    /// Gets or sets the warnings shown above the settings (HTML)
    /// </summary>
    public IList<string> Warnings { get; set; } = new List<string>();
}
