namespace Nop.Plugin.Widgets.OkitoCookieConsent.Services;

/// <summary>
/// What the page head needs from Okito, always at hand: the site's answer and
/// the early blocker. One instance per application.
/// </summary>
/// <remarks>
/// The same times as the WordPress plugin: the answer is renewed every hour
/// (every 5 minutes while Okito is unreachable or the site is paused), the
/// blocker every 12 hours (10 minutes after a failure).
/// </remarks>
public sealed class OkitoCdnService
{
    private const string ANSWER_FILE = "answer.json";
    private const string PAUSED_FILE = "paused.json";
    private const string BLOCKER_FILE = "blocker.js";

    private static readonly TimeSpan _answerFreshFor = TimeSpan.FromHours(1);
    private static readonly TimeSpan _answerRetryAfter = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan _blockerFreshFor = TimeSpan.FromHours(12);
    private static readonly TimeSpan _blockerRetryAfter = TimeSpan.FromMinutes(10);

    private readonly BackgroundCache<KnownAnswers> _answers;
    private readonly BackgroundCache<string> _blockers;
    private readonly OkitoCdnClient _client;
    private readonly LastKnownStore _store;

    /// <param name="client">CDN client</param>
    /// <param name="store">Last known answers</param>
    /// <param name="time">Clock</param>
    public OkitoCdnService(OkitoCdnClient client, LastKnownStore store, TimeProvider time)
    {
        _client = client;
        _store = store;
        _answers = new BackgroundCache<KnownAnswers>(LoadAnswers, FetchAnswerAsync,
            known => known.Paused is null ? _answerFreshFor : _answerRetryAfter, _answerRetryAfter, time);
        _blockers = new BackgroundCache<string>(LoadBlocker, FetchBlockerAsync,
            _ => _blockerFreshFor, _blockerRetryAfter, time);
    }

    /// <summary>
    /// Builds the page head block with what is known now
    /// </summary>
    /// <param name="websiteKey">Website Key as stored in the settings</param>
    /// <param name="useEarlyBlocker">Whether the early blocker is on</param>
    /// <returns>HTML; empty when the key is not valid</returns>
    public string BuildHead(string websiteKey, bool useEarlyBlocker)
    {
        if (!WebsiteKey.TryNormalize(websiteKey, out var key))
            return string.Empty;

        return HeadMarkup.Build(key, GetAnswer(key), useEarlyBlocker, useEarlyBlocker ? _blockers.Get(key) : null, _client.BaseUrl);
    }

    /// <summary>
    /// Gets Okito's newest answer for the site, or the default before any
    /// </summary>
    /// <param name="websiteKey">Valid Website Key</param>
    /// <returns>The answer</returns>
    public SiteAnswer GetAnswer(string websiteKey)
    {
        return _answers.Get(websiteKey)?.Effective ?? SiteAnswer.Default;
    }

    /// <summary>
    /// Asks Okito again now, so the first page after a change in the admin area
    /// already has the right head
    /// </summary>
    /// <param name="websiteKey">Valid Website Key</param>
    /// <param name="includeBlocker">Whether the early blocker is needed too</param>
    /// <param name="maxWait">How long the caller waits; the requests go on after that</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    public async Task RenewAsync(string websiteKey, bool includeBlocker, TimeSpan maxWait)
    {
        var renewal = Task.WhenAll(
            _answers.RenewAsync(websiteKey),
            includeBlocker ? _blockers.RenewAsync(websiteKey) : Task.CompletedTask);

        await Task.WhenAny(renewal, Task.Delay(maxWait));
    }

    private KnownAnswers LoadAnswers(string websiteKey)
    {
        // Parsed again, so a changed file is checked like a fresh answer.
        var last = SiteAnswer.Parse(_store.Read(websiteKey, ANSWER_FILE));
        var paused = SiteAnswer.Parse(_store.Read(websiteKey, PAUSED_FILE));

        return last is null && paused is null ? null : new KnownAnswers(last, paused);
    }

    private async Task<KnownAnswers> FetchAnswerAsync(string websiteKey, KnownAnswers known)
    {
        var json = await _client.GetSiteAnswerAsync(websiteKey);
        var answer = SiteAnswer.Parse(json);
        if (answer is null)
            return null;

        if (answer.Temporary)
        {
            _store.Write(websiteKey, PAUSED_FILE, json);
            return new KnownAnswers(known?.Last, answer);
        }

        _store.Write(websiteKey, ANSWER_FILE, json);
        _store.Write(websiteKey, PAUSED_FILE, null);
        return new KnownAnswers(answer, null);
    }

    private string LoadBlocker(string websiteKey)
    {
        var source = _store.Read(websiteKey, BLOCKER_FILE);
        return EarlyBlocker.IsSource(source) ? source : null;
    }

    private async Task<string> FetchBlockerAsync(string websiteKey, string _)
    {
        var source = await _client.GetBlockerAsync(websiteKey);
        if (!EarlyBlocker.IsSource(source))
            return null;

        _store.Write(websiteKey, BLOCKER_FILE, source);
        return source;
    }

    /// <summary>
    /// The last lasting answer, and the temporary one of a paused site, which
    /// counts until Okito answers again but never replaces the lasting one
    /// </summary>
    private sealed record KnownAnswers(SiteAnswer Last, SiteAnswer Paused)
    {
        // A paused site's answer carries no Consent Mode default: the last one
        // that did still applies.
        public SiteAnswer Effective { get; } = Paused is null
            ? Last
            : Paused with { ConsentMode = Paused.ConsentMode ?? Last?.ConsentMode };
    }
}
