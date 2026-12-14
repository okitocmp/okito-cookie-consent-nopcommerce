namespace Nop.Plugin.Widgets.OkitoCookieConsent.Services;

/// <summary>
/// Keeps Okito's last answers on disk, so a store that restarts while Okito is
/// unreachable still prints the right page head
/// </summary>
/// <remarks>
/// Files and not settings: the blocker is longer than a setting value may be,
/// and saving a setting clears nopCommerce's whole settings cache. The store
/// works without the files, so disk errors are ignored.
/// </remarks>
public sealed class LastKnownStore
{
    private readonly string _directory;

    /// <param name="directory">Physical path of the folder</param>
    public LastKnownStore(string directory)
    {
        _directory = directory;
    }

    /// <summary>
    /// Reads a text
    /// </summary>
    /// <param name="websiteKey">Valid Website Key (safe as a file name)</param>
    /// <param name="kind">File suffix</param>
    /// <returns>The text; null when there is none</returns>
    public string Read(string websiteKey, string kind)
    {
        try
        {
            var path = GetPath(websiteKey, kind);
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// Writes a text; null deletes it
    /// </summary>
    /// <param name="websiteKey">Valid Website Key (safe as a file name)</param>
    /// <param name="kind">File suffix</param>
    /// <param name="text">Text</param>
    public void Write(string websiteKey, string kind, string text)
    {
        try
        {
            var path = GetPath(websiteKey, kind);
            if (text is null)
            {
                File.Delete(path);
                return;
            }

            Directory.CreateDirectory(_directory);

            // Moved into place, so a restart never finds half a file.
            var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";
            File.WriteAllText(temporaryPath, text);
            File.Move(temporaryPath, path, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The value stays in memory; only a restart would miss it.
        }
    }

    /// <summary>
    /// Deletes the folder (on uninstall)
    /// </summary>
    public void Clear()
    {
        try
        {
            if (Directory.Exists(_directory))
                Directory.Delete(_directory, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Leftover files are harmless and must not stop the uninstall.
        }
    }

    private string GetPath(string websiteKey, string kind)
    {
        return Path.Combine(_directory, $"{websiteKey}.{kind}");
    }
}
