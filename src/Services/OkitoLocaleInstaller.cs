using Nop.Core.Domain.Localization;
using Nop.Services.Localization;

namespace Nop.Plugin.Widgets.OkitoCookieConsent.Services;

/// <summary>
/// Writes the plugin's texts to nopCommerce's locale resources
/// </summary>
public class OkitoLocaleInstaller
{
    #region Fields

    protected readonly ILanguageService _languageService;
    protected readonly ILocalizationService _localizationService;

    #endregion

    #region Ctor

    public OkitoLocaleInstaller(ILanguageService languageService, ILocalizationService localizationService)
    {
        _languageService = languageService;
        _localizationService = localizationService;
    }

    #endregion

    #region Methods

    /// <summary>
    /// Add or update the texts in all languages of the store
    /// </summary>
    /// <returns>A task that represents the asynchronous operation</returns>
    public async Task InstallAsync()
    {
        foreach (var language in await _languageService.GetAllLanguagesAsync(showHidden: true))
            await InstallAsync(language);
    }

    /// <summary>
    /// Add or update the texts in one language: Turkish for tr cultures, English for the others
    /// </summary>
    /// <param name="language">Language</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    public async Task InstallAsync(Language language)
    {
        var isTurkish = language.LanguageCulture?.StartsWith("tr", StringComparison.OrdinalIgnoreCase) == true;
        await _localizationService.AddOrUpdateLocaleResourceAsync(isTurkish ? OkitoLocales.Turkish : OkitoLocales.English, language.Id);
    }

    #endregion
}
