using System.Collections.Concurrent;

namespace Nop.Plugin.Widgets.OkitoCookieConsent.Services;

/// <summary>
/// Keeps one value per Website Key and renews it in the background
/// </summary>
/// <remarks>
/// Reading never waits for the network: it returns the newest value at hand
/// and, when that is stale, starts a renewal. There is one request at a time
/// per key, also when many pages are built at once. A failed renewal keeps the
/// value and is tried again after <c>retryAfter</c>.
/// </remarks>
/// <typeparam name="T">Type of the value</typeparam>
public sealed class BackgroundCache<T> where T : class
{
    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private readonly Func<string, T> _loadLastKnown;
    private readonly Func<string, T, Task<T>> _fetch;
    private readonly Func<T, TimeSpan> _freshFor;
    private readonly TimeSpan _retryAfter;
    private readonly TimeProvider _time;

    /// <param name="loadLastKnown">Reads the value kept from before the last restart; null when there is none</param>
    /// <param name="fetch">Asks Okito (key, current value); null when there is no usable answer</param>
    /// <param name="freshFor">How long a fetched value is used before it is renewed</param>
    /// <param name="retryAfter">How long to wait after a failed renewal</param>
    /// <param name="time">Clock</param>
    public BackgroundCache(Func<string, T> loadLastKnown, Func<string, T, Task<T>> fetch, Func<T, TimeSpan> freshFor,
        TimeSpan retryAfter, TimeProvider time)
    {
        _loadLastKnown = loadLastKnown;
        _fetch = fetch;
        _freshFor = freshFor;
        _retryAfter = retryAfter;
        _time = time;
    }

    /// <summary>
    /// Gets the newest value known, without waiting
    /// </summary>
    /// <param name="key">Website Key</param>
    /// <returns>The value; null when there is none yet</returns>
    public T Get(string key)
    {
        var entry = GetEntry(key);
        if (_time.GetUtcNow() >= entry.StaleAt)
            _ = RenewAsync(key, entry);

        return entry.Value;
    }

    /// <summary>
    /// Renews the value now, or joins the renewal that is already running
    /// </summary>
    /// <param name="key">Website Key</param>
    /// <returns>A task that ends with the renewal; it never fails</returns>
    public Task RenewAsync(string key)
    {
        return RenewAsync(key, GetEntry(key));
    }

    private Entry GetEntry(string key)
    {
        return _entries.GetOrAdd(key, static (k, load) => new Entry { Value = load(k) }, _loadLastKnown);
    }

    private Task RenewAsync(string key, Entry entry)
    {
        lock (entry)
        {
            if (entry.Renewal is { IsCompleted: false })
                return entry.Renewal;

            // The renewal outlives the request that starts it, so it must not
            // carry that request's context (visitor, trace headers) along.
            using (ExecutionContext.SuppressFlow())
                entry.Renewal = Task.Run(() => FetchAsync(key, entry));

            return entry.Renewal;
        }
    }

    private async Task FetchAsync(string key, Entry entry)
    {
        T value = null;
        try
        {
            value = await _fetch(key, entry.Value);
        }
        catch
        {
            // The same as no answer: the last known value stays in use.
        }

        if (value is not null)
            entry.Value = value;

        entry.StaleAt = _time.GetUtcNow() + (value is null ? _retryAfter : _freshFor(value));
    }

    private sealed class Entry
    {
        private long _staleAtTicks;
        private volatile T _value;

        public T Value
        {
            get => _value;
            set => _value = value;
        }

        // Read by pages without the lock, so it has to be an atomic value.
        public DateTimeOffset StaleAt
        {
            get => new(Interlocked.Read(ref _staleAtTicks), TimeSpan.Zero);
            set => Interlocked.Exchange(ref _staleAtTicks, value.UtcTicks);
        }

        public Task Renewal { get; set; }
    }
}
