namespace Nop.Plugin.Widgets.OkitoCookieConsent.Models;

/// <summary>
/// What the popup shows when it comes back from Okito
/// </summary>
public record ConnectedModel
{
    public bool Success { get; set; }

    public string Message { get; set; }
}

/// <summary>
/// The Okito account box of the settings page
/// </summary>
public record ConnectionModel
{
    public bool IsConnected { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether a store uses the connection made for all stores
    /// </summary>
    public bool IsInherited { get; set; }

    public string Domain { get; set; }
}

/// <summary>
/// The Okito page of the admin menu
/// </summary>
public record DashboardModel
{
    public bool IsConnected { get; set; }

    public string Domain { get; set; }
}
