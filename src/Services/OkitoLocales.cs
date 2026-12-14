namespace Nop.Plugin.Widgets.OkitoCookieConsent.Services;

/// <summary>
/// The plugin's texts. Both languages have the same names (checked by a test).
/// </summary>
public static class OkitoLocales
{
    /// <summary>
    /// Gets the English texts, used for every language without its own
    /// </summary>
    public static Dictionary<string, string> English { get; } = WithPrefix(new()
    {
        ["Links.Dashboard"] = "Okito dashboard",
        ["Settings"] = "Settings",
        ["Fields.Enabled"] = "Show the cookie banner",
        ["Fields.Enabled.Hint"] = "Adds the Okito script to every public page of the store. The design, the languages and the behaviour of the banner are set in the Okito dashboard.",
        ["Fields.WebsiteKey"] = "Website Key",
        ["Fields.WebsiteKey.Hint"] = "The key of this store's website in the Okito dashboard, for example okito-12ab34-56cd78-d or eu_okito-12ab34-56cd78-d. It is public, not a password.",
        ["Fields.WebsiteKey.GetKey"] = "Get your key",
        ["Fields.WebsiteKey.Invalid"] = "This is not a valid Website Key. Copy it from the Okito dashboard; it looks like okito-12ab34-56cd78-d.",
        ["Fields.EarlyBlocker"] = "Early blocker",
        ["Fields.EarlyBlocker.Hint"] = "Adds a small script at the very top of the page that holds tags of known tracking services (Meta Pixel, TikTok, Hotjar, Microsoft Clarity, LinkedIn and others) until the visitor agrees. Your theme, other plugins and Google tags are not affected. Recommended.",
        ["Fields.CookieTableTopicId"] = "Cookie table on page",
        ["Fields.CookieTableTopicId.Hint"] = "Choose your cookie policy page (Content management > Topics). The list of your store's cookies is shown below its text and follows every Okito scan.",
        ["Fields.CookieTableTopicId.None"] = "None",
        ["Fields.CookieTableTopicId.Manual"] = "To place the table elsewhere in the text, paste this line in the page's HTML code instead:",
        ["Test"] = "Test connection",
        ["Test.EmptyKey"] = "Enter a Website Key first.",
        ["Test.Success"] = "Connection successful. Okito knows this Website Key.",
        ["Test.KeyNotFound"] = "Okito does not know this Website Key. Check it in the Okito dashboard.",
        ["Test.UnexpectedResponse"] = "Unexpected answer from Okito (HTTP {0}). Please try again later.",
        ["Test.Unreachable"] = "Okito could not be reached from this server. Check that the server may open https://cdn.okito.com.",
        ["Test.Failed"] = "The test could not be run. Reload the page and try again.",
        ["Warning.NoKey"] = "The banner is on, but there is no Website Key yet, so nothing is shown in the store.",
        ["Warning.Inactive"] = "This plugin is not active in Configuration > Widgets, so nothing is shown in the store. Edit it there and mark it as active.",
        ["Warning.NopCookieNotice"] = "nopCommerce's own cookie notice is on in: {0}. Visitors would see two notices. Turn off \"Display EU cookie law warning\" in <a href=\"{1}\">Settings > General settings</a> once the Okito banner is running. It is not turned off for you.",
        ["Connect"] = "Connect with Okito",
        ["Connect.Back"] = "Back to the Okito settings",
        ["Connect.Success"] = "Connected. You can close this window.",
        ["Connect.Cancelled"] = "The connection was cancelled. Nothing was changed.",
        ["Connect.Expired"] = "This connection attempt has expired. Start again from the Okito settings.",
        ["Connect.Failed"] = "Okito did not confirm the connection. Please try again.",
        ["Connect.Unreachable"] = "Okito could not be reached from this server. Check that the server may open https://app.okito.com.",
        ["Connection.Connected"] = "Connected to Okito",
        ["Connection.Inherited"] = "This store uses the connection made for all stores. Connect it separately if it runs on its own domain.",
        ["Connection.ConnectStore"] = "Connect this store",
        ["Disconnect"] = "Disconnect",
        ["Disconnect.Done"] = "The store is disconnected from Okito. The banner keeps working with its Website Key.",
        ["Disconnect.NotReached"] = "Okito could not be told about it. You can also remove the connection in the Okito dashboard under the website's settings.",
        ["Menu"] = "Okito",
        ["Account"] = "Okito account",
        ["Connection.Intro"] = "Connect this store to your Okito account: the Website Key is filled in, the banner is turned on, and the Okito page in the admin menu shows the Okito dashboard of your website (banner design, cookies, consent records, reports).",
        ["OpenOkito"] = "Open Okito",
        ["Disconnect.Confirm"] = "Disconnect this store from Okito? The Okito page stops working until the store is connected again. The Website Key and the banner in your store stay as they are.",
        ["Warning.Off"] = "The banner is off. Turn it on and save to show it in your store.",
        ["Setup"] = "Setup",
        ["Setup.Steps"] = "<ol class=\"pl-3\"><li>Click <strong>Connect with Okito</strong>, sign in (or create a free account) and choose your store's website. Its Website Key is filled in for you.</li><li>Or copy the Website Key from <a href=\"https://app.okito.com\" target=\"_blank\" rel=\"noopener noreferrer\">app.okito.com</a>, paste it here and test the connection.</li><li>Turn the cookie banner on and save.</li><li>Open your store in a private window and check the banner.</li></ol><p>A Website Key works only on the domain it was created for. If you run several stores on different domains, choose each store at the top of this page and connect it or give it its own key.</p>",
        ["Dashboard.Loading"] = "Loading the Okito dashboard…",
        ["Dashboard.NotConnected"] = "This store is not connected to Okito yet. Connect it in the Okito Cookie Consent settings.",
        ["Dashboard.Revoked"] = "Okito has ended this connection (it was removed there, or the person who made it changed their password). Connect again in the settings to use this page.",
        ["Dashboard.Unreachable"] = "Okito could not be reached. Please try again later.",
        ["Dashboard.OpenSettings"] = "Go to the settings",
        ["Dashboard.Retry"] = "Try again",
    });

    /// <summary>
    /// Gets the Turkish texts
    /// </summary>
    public static Dictionary<string, string> Turkish { get; } = WithPrefix(new()
    {
        ["Links.Dashboard"] = "Okito paneli",
        ["Settings"] = "Ayarlar",
        ["Fields.Enabled"] = "Çerez bandını göster",
        ["Fields.Enabled.Hint"] = "Okito betiğini mağazanın herkese açık tüm sayfalarına ekler. Bandın tasarımı, dilleri ve davranışı Okito panelinden ayarlanır.",
        ["Fields.WebsiteKey"] = "Website Key",
        ["Fields.WebsiteKey.Hint"] = "Bu mağazanın Okito panelindeki anahtarı, örneğin okito-12ab34-56cd78-d veya tr_okito-12ab34-56cd78-d. Herkese açıktır, parola değildir.",
        ["Fields.WebsiteKey.GetKey"] = "Anahtarınızı alın",
        ["Fields.WebsiteKey.Invalid"] = "Bu geçerli bir Website Key değil. Okito panelinden kopyalayın; okito-12ab34-56cd78-d biçimindedir.",
        ["Fields.EarlyBlocker"] = "Erken engelleyici",
        ["Fields.EarlyBlocker.Hint"] = "Sayfanın en başına, bilinen izleme servislerinin (Meta Pixel, TikTok, Hotjar, Microsoft Clarity, LinkedIn ve diğerleri) etiketlerini ziyaretçi izin verene kadar bekleten küçük bir betik ekler. Temanız, diğer eklentiler ve Google etiketleri etkilenmez. Açık kalması önerilir.",
        ["Fields.CookieTableTopicId"] = "Çerez tablosunun sayfası",
        ["Fields.CookieTableTopicId.Hint"] = "Çerez politikası sayfanızı seçin (İçerik yönetimi > Konular). Mağazanızın çerez listesi sayfa metninin altında gösterilir ve her Okito taramasından sonra güncellenir.",
        ["Fields.CookieTableTopicId.None"] = "Yok",
        ["Fields.CookieTableTopicId.Manual"] = "Tabloyu metnin başka bir yerine koymak için bunun yerine şu satırı sayfanın HTML koduna yapıştırın:",
        ["Test"] = "Bağlantıyı test et",
        ["Test.EmptyKey"] = "Önce bir Website Key girin.",
        ["Test.Success"] = "Bağlantı başarılı. Okito bu Website Key'i tanıyor.",
        ["Test.KeyNotFound"] = "Okito bu Website Key'i tanımıyor. Okito panelinden kontrol edin.",
        ["Test.UnexpectedResponse"] = "Okito'dan beklenmeyen yanıt geldi (HTTP {0}). Lütfen daha sonra tekrar deneyin.",
        ["Test.Unreachable"] = "Bu sunucudan Okito'ya ulaşılamadı. Sunucunun https://cdn.okito.com adresine erişebildiğini kontrol edin.",
        ["Test.Failed"] = "Test yapılamadı. Sayfayı yenileyip tekrar deneyin.",
        ["Warning.NoKey"] = "Bant açık ama henüz Website Key girilmemiş; bu yüzden mağazada hiçbir şey gösterilmiyor.",
        ["Warning.Inactive"] = "Bu eklenti Yapılandırma > Widget'lar sayfasında etkin değil; bu yüzden mağazada hiçbir şey gösterilmiyor. Orada düzenleyip etkinleştirin.",
        ["Warning.NopCookieNotice"] = "nopCommerce'in kendi çerez uyarısı şu mağazalarda açık: {0}. Ziyaretçiler iki uyarı görür. Okito bandı çalışmaya başlayınca <a href=\"{1}\">Ayarlar > Genel ayarlar</a> sayfasından AB çerez yasası uyarısını (\"Display EU cookie law warning\") kapatın. Sizin yerinize kapatılmaz.",
        ["Connect"] = "Okito ile bağlan",
        ["Connect.Back"] = "Okito ayarlarına dön",
        ["Connect.Success"] = "Bağlandı. Bu pencereyi kapatabilirsiniz.",
        ["Connect.Cancelled"] = "Bağlantı iptal edildi. Hiçbir şey değişmedi.",
        ["Connect.Expired"] = "Bu bağlantı denemesinin süresi doldu. Okito ayarlarından yeniden başlayın.",
        ["Connect.Failed"] = "Okito bağlantıyı onaylamadı. Lütfen tekrar deneyin.",
        ["Connect.Unreachable"] = "Bu sunucudan Okito'ya ulaşılamadı. Sunucunun https://app.okito.com adresine erişebildiğini kontrol edin.",
        ["Connection.Connected"] = "Okito'ya bağlı",
        ["Connection.Inherited"] = "Bu mağaza, tüm mağazalar için yapılan bağlantıyı kullanıyor. Kendi alan adında çalışıyorsa ayrıca bağlayın.",
        ["Connection.ConnectStore"] = "Bu mağazayı bağla",
        ["Disconnect"] = "Bağlantıyı kes",
        ["Disconnect.Done"] = "Mağazanın Okito bağlantısı kesildi. Bant, Website Key ile çalışmaya devam ediyor.",
        ["Disconnect.NotReached"] = "Okito'ya bildirilemedi. Bağlantıyı Okito panelinde web sitesinin ayarlarından da kaldırabilirsiniz.",
        ["Menu"] = "Okito",
        ["Account"] = "Okito hesabı",
        ["Connection.Intro"] = "Bu mağazayı Okito hesabınıza bağlayın: Website Key kendiliğinden dolar, bant açılır ve yönetim menüsündeki Okito sayfası web sitenizin Okito panelini gösterir (bant tasarımı, çerezler, onay kayıtları, raporlar).",
        ["OpenOkito"] = "Okito'yu aç",
        ["Disconnect.Confirm"] = "Bu mağazanın Okito bağlantısı kesilsin mi? Mağaza yeniden bağlanana kadar Okito sayfası çalışmaz. Website Key ve mağazadaki bant olduğu gibi kalır.",
        ["Warning.Off"] = "Bant kapalı. Mağazada göstermek için açıp kaydedin.",
        ["Setup"] = "Kurulum",
        ["Setup.Steps"] = "<ol class=\"pl-3\"><li><strong>Okito ile bağlan</strong> düğmesine basın, giriş yapın (ya da ücretsiz hesap açın) ve mağazanızın web sitesini seçin. Website Key kendiliğinden dolar.</li><li>Ya da Website Key'i <a href=\"https://app.okito.com\" target=\"_blank\" rel=\"noopener noreferrer\">app.okito.com</a> adresinden kopyalayıp buraya yapıştırın ve bağlantıyı test edin.</li><li>Çerez bandını açıp kaydedin.</li><li>Mağazanızı gizli pencerede açıp bandı kontrol edin.</li></ol><p>Bir Website Key yalnızca oluşturulduğu alan adında çalışır. Farklı alan adlarında birden çok mağazanız varsa sayfanın üstünden her mağazayı seçip ayrıca bağlayın ya da kendi anahtarını verin.</p>",
        ["Dashboard.Loading"] = "Okito paneli yükleniyor…",
        ["Dashboard.NotConnected"] = "Bu mağaza henüz Okito'ya bağlı değil. Okito Cookie Consent ayarlarından bağlayın.",
        ["Dashboard.Revoked"] = "Okito bu bağlantıyı sonlandırdı (orada kaldırıldı ya da bağlantıyı kuran kişi şifresini değiştirdi). Bu sayfayı kullanmak için ayarlardan yeniden bağlanın.",
        ["Dashboard.Unreachable"] = "Okito'ya ulaşılamadı. Lütfen daha sonra tekrar deneyin.",
        ["Dashboard.OpenSettings"] = "Ayarlara git",
        ["Dashboard.Retry"] = "Tekrar dene",
    });

    private static Dictionary<string, string> WithPrefix(Dictionary<string, string> texts)
    {
        return texts.ToDictionary(text => $"{OkitoDefaults.RESOURCE_PREFIX}.{text.Key}", text => text.Value);
    }
}
