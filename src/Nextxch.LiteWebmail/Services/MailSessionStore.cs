using System.Collections.Concurrent;
using System.Security.Cryptography;
using MailKit;
using MailKit.Net.Imap;
using Microsoft.Extensions.Options;
using Nextxch.LiteWebmail.Options;

namespace Nextxch.LiteWebmail.Services;

public sealed record CachedSearchResult(
    string Folder,
    string Query,
    string Filter,
    string Scope,
    string SortOrder,
    int FolderCount,
    IReadOnlyList<UniqueId> OrderedUids,
    DateTimeOffset CachedUtc);

public sealed record CachedFolderOrder(
    string Folder,
    uint UidValidity,
    int FolderCount,
    uint UidNext,
    string SortOrder,
    IReadOnlyList<UniqueId> OrderedUids,
    DateTimeOffset CachedUtc);

public sealed record CachedSubscriptions(
    HashSet<string> SubscribedPaths,
    DateTimeOffset CachedUtc);

public sealed class UserMailSession : IDisposable
{
    public string Token { get; }
    public string Email { get; }
    private string _password;
    public string Password => Volatile.Read(ref _password);
    public MailServerTarget Server { get; }
    public string AccountGroupKey { get; }
    public DateTimeOffset CreatedUtc { get; }
    public DateTimeOffset LastAccessUtc { get; private set; }
    public SemaphoreSlim Gate { get; } = new(1, 1);
    public ImapClient? Client { get; set; }
    private volatile CachedSearchResult? _lastSearch;
    public CachedSearchResult? LastSearch
    {
        get => _lastSearch;
        set => _lastSearch = value;
    }
    private volatile CachedSubscriptions? _subscriptions;
    public CachedSubscriptions? Subscriptions
    {
        get => _subscriptions;
        set => _subscriptions = value;
    }

    private readonly ConcurrentDictionary<string, CachedFolderOrder> _folderOrderCache = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<UniqueId>? TryGetFolderOrder(
        string folder,
        uint uidValidity,
        int folderCount,
        uint uidNext,
        string sortOrder,
        TimeSpan? maxAge = null)
    {
        string key = $"{folder}|{sortOrder}";
        if (_folderOrderCache.TryGetValue(key, out var cached) &&
            cached.UidValidity == uidValidity &&
            cached.FolderCount == folderCount &&
            cached.UidNext == uidNext &&
            DateTimeOffset.UtcNow - cached.CachedUtc < (maxAge ?? TimeSpan.FromSeconds(120)))
        {
            return cached.OrderedUids;
        }
        return null;
    }

    public void SetFolderOrder(CachedFolderOrder entry)
    {
        if (_folderOrderCache.Count >= 16)
        {
            var oldest = _folderOrderCache.OrderBy(kv => kv.Value.CachedUtc).FirstOrDefault();
            if (!string.IsNullOrEmpty(oldest.Key))
            {
                _folderOrderCache.TryRemove(oldest.Key, out _);
            }
        }
        _folderOrderCache[$"{entry.Folder}|{entry.SortOrder}"] = entry;
    }

    public void InvalidateFolderOrder(string? folder = null)
    {
        if (string.IsNullOrWhiteSpace(folder))
        {
            _folderOrderCache.Clear();
            return;
        }
        _folderOrderCache.TryRemove($"{folder}|desc", out _);
        _folderOrderCache.TryRemove($"{folder}|asc", out _);
    }

    private readonly Lock _lifecycleLock = new();
    private int _activeUsers;
    private int _disposed;
    private bool _resourcesDisposed;
    public bool IsDisposed => Volatile.Read(ref _disposed) != 0;
    internal bool IsResourcesDisposed
    {
        get
        {
            lock (_lifecycleLock)
            {
                return _resourcesDisposed;
            }
        }
    }

    public UserMailSession(string token, string email, string password, MailServerTarget server)
    {
        Token = token;
        Email = email;
        _password = password;
        Server = server;
        AccountGroupKey = $"acct:{email.Trim().ToLowerInvariant()}@{server.ImapHost.Trim().ToLowerInvariant()}:{server.ImapPort}";
        CreatedUtc = DateTimeOffset.UtcNow;
        LastAccessUtc = CreatedUtc;
    }

    public void Touch() => LastAccessUtc = DateTimeOffset.UtcNow;

    public sealed class ImapOperationLease : IDisposable
    {
        private readonly UserMailSession _session;
        private int _released;

        internal ImapOperationLease(UserMailSession session, string passwordSnapshot)
        {
            _session = session;
            PasswordSnapshot = passwordSnapshot;
        }

        public string PasswordSnapshot { get; }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0)
            {
                _session.ReleaseImapLease(gateAcquired: true);
            }
        }
    }

    /// <summary>
    /// Acquires exclusive access to the session's IMAP client while deferring any concurrent
    /// Dispose() cleanup until the in-flight operation finishes, eliminating Gate/ImapClient UAF races.
    /// Returns null if the session has already been disposed or was disposed while waiting for the gate.
    /// </summary>
    public async Task<ImapOperationLease?> TryAcquireImapLeaseAsync(CancellationToken ct)
    {
        string passwordSnapshot;
        lock (_lifecycleLock)
        {
            if (_disposed != 0)
            {
                return null;
            }
            _activeUsers++;
            passwordSnapshot = _password;
        }

        try
        {
            await Gate.WaitAsync(ct).ConfigureAwait(false);
        }
        catch
        {
            ReleaseImapLease(gateAcquired: false);
            throw;
        }

        if (IsDisposed)
        {
            ReleaseImapLease(gateAcquired: true);
            return null;
        }

        return new ImapOperationLease(this, passwordSnapshot);
    }

    private void ReleaseImapLease(bool gateAcquired)
    {
        // Release Gate BEFORE decrementing _activeUsers so Gate cannot be disposed while Release() executes.
        if (gateAcquired)
        {
            Gate.Release();
        }

        bool cleanupNow = false;
        lock (_lifecycleLock)
        {
            _activeUsers--;
            if (_activeUsers == 0 && _disposed != 0 && !_resourcesDisposed)
            {
                _resourcesDisposed = true;
                cleanupNow = true;
            }
        }

        if (cleanupNow)
        {
            CleanupResources();
        }
    }

    public void Dispose()
    {
        bool cleanupNow = false;
        lock (_lifecycleLock)
        {
            if (_disposed != 0) return;
            Volatile.Write(ref _disposed, 1);
            Volatile.Write(ref _password, string.Empty);

            if (_activeUsers == 0 && !_resourcesDisposed)
            {
                _resourcesDisposed = true;
                cleanupNow = true;
            }
        }

        if (cleanupNow)
        {
            CleanupResources();
        }
    }

    private void CleanupResources()
    {
        try
        {
            var client = Client;
            Client = null;
            if (client is not null)
            {
                if (client.IsConnected)
                {
                    try { client.Disconnect(true); } catch { }
                }
                client.Dispose();
            }
        }
        catch { }

        try { Gate.Dispose(); } catch { }
    }
}

/// <summary>
/// Strictly in-memory per-tab session store + sliding idle expiration + login brute-force protection.
/// Each browser tab holds its own opaque Bearer token(s) in sessionStorage, enabling simultaneous
/// logins to multiple different mail accounts across tabs without cookie collisions.
/// </summary>
public sealed class MailSessionStore : IDisposable
{
    private readonly ConcurrentDictionary<string, UserMailSession> _sessions = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, FailedAttemptWindow> _loginFailures = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, RealtimeTicket> _realtimeTickets = new(StringComparer.Ordinal);
    private readonly IOptionsMonitor<WebmailOptions> _options;

    private const int MaxActiveSessions = 2000;
    private const int MaxTrackedLoginFailureKeys = 10_000;
    private static readonly TimeSpan RealtimeTicketLifetime = TimeSpan.FromSeconds(30);

    public event Action<string>? SessionRemoved;

    private sealed class FailedAttemptWindow
    {
        public int Count;
        public DateTimeOffset WindowStartUtc;
    }

    private sealed record RealtimeTicket(string SessionToken, DateTimeOffset ExpiresUtc);

    public MailSessionStore(IOptionsMonitor<WebmailOptions> options)
    {
        _options = options;
    }

    public bool IsLoginRateLimited(string clientIp, string email)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        return IsWindowExceeded($"ip:{clientIp}", maxAttempts: 25, now) ||
               IsWindowExceeded($"acc:{clientIp}:{email.ToLowerInvariant()}", maxAttempts: 10, now);
    }

    public void RecordLoginFailure(string clientIp, string email)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        IncrementWindow($"ip:{clientIp}", now);
        IncrementWindow($"acc:{clientIp}:{email.ToLowerInvariant()}", now);
    }

    public void ClearLoginFailures(string clientIp, string email)
    {
        _loginFailures.TryRemove($"acc:{clientIp}:{email.ToLowerInvariant()}", out _);
    }

    public UserMailSession Create(string email, string password, MailServerTarget server, ImapClient connectedClient)
    {
        if (_sessions.Count >= MaxActiveSessions)
        {
            EvictExpired();
            if (_sessions.Count >= MaxActiveSessions)
            {
                // Evict oldest idle session to prevent unbounded RAM growth
                var oldest = _sessions.Values.OrderBy(s => s.LastAccessUtc).FirstOrDefault();
                if (oldest is not null) Remove(oldest.Token);
            }
        }

        byte[] bytes = RandomNumberGenerator.GetBytes(32);
        string token = Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var session = new UserMailSession(token, email, password, server)
        {
            Client = connectedClient
        };
        _sessions[token] = session;
        return session;
    }

    /// <summary>
    /// Issues a short-lived (30s) single-use ticket exclusively for SignalR /hubs/mail authentication
    /// so full Bearer session tokens never appear in WebSocket URLs or web server access logs.
    /// </summary>
    public string CreateRealtimeTicket(UserMailSession session)
    {
        byte[] bytes = RandomNumberGenerator.GetBytes(24);
        string ticket = "rt_" + Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        _realtimeTickets[ticket] = new RealtimeTicket(session.Token, DateTimeOffset.UtcNow.Add(RealtimeTicketLifetime));
        return ticket;
    }

    public UserMailSession? ValidateRealtimeTicket(string? ticket, bool consume)
    {
        if (string.IsNullOrWhiteSpace(ticket) || !ticket.StartsWith("rt_", StringComparison.Ordinal))
        {
            return null;
        }

        RealtimeTicket? entry;
        if (consume)
        {
            if (!_realtimeTickets.TryRemove(ticket, out entry)) return null;
        }
        else
        {
            if (!_realtimeTickets.TryGetValue(ticket, out entry)) return null;
        }

        if (entry is null || entry.ExpiresUtc < DateTimeOffset.UtcNow)
        {
            _realtimeTickets.TryRemove(ticket, out _);
            return null;
        }

        return TryGet(entry.SessionToken);
    }

    public UserMailSession? TryGet(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        if (!_sessions.TryGetValue(token, out var session)) return null;
        if (session.IsDisposed) return null;

        int idleMinutes = Math.Clamp(_options.CurrentValue.SessionIdleMinutes, 5, 1440);
        if (DateTimeOffset.UtcNow - session.LastAccessUtc > TimeSpan.FromMinutes(idleMinutes))
        {
            Remove(token);
            return null;
        }

        session.Touch();
        return session;
    }

    public void Remove(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return;
        if (_sessions.TryRemove(token, out var session))
        {
            try { SessionRemoved?.Invoke(token); } catch { }
            session.Dispose();
        }
    }

    public int EvictExpired()
    {
        int removed = 0;
        DateTimeOffset now = DateTimeOffset.UtcNow;
        int idleMinutes = Math.Clamp(_options.CurrentValue.SessionIdleMinutes, 5, 1440);
        TimeSpan idleLimit = TimeSpan.FromMinutes(idleMinutes);

        foreach (var kv in _sessions)
        {
            if (now - kv.Value.LastAccessUtc > idleLimit)
            {
                if (_sessions.TryRemove(kv.Key, out var expired))
                {
                    try { SessionRemoved?.Invoke(kv.Key); } catch { }
                    expired.Dispose();
                    removed++;
                }
            }
        }

        foreach (var kv in _loginFailures)
        {
            if (now - kv.Value.WindowStartUtc > TimeSpan.FromMinutes(10))
            {
                _loginFailures.TryRemove(kv.Key, out _);
            }
        }

        foreach (var kv in _realtimeTickets)
        {
            if (kv.Value.ExpiresUtc < now)
            {
                _realtimeTickets.TryRemove(kv.Key, out _);
            }
        }

        return removed;
    }

    private bool IsWindowExceeded(string key, int maxAttempts, DateTimeOffset now)
    {
        if (!_loginFailures.TryGetValue(key, out var win)) return false;
        lock (win)
        {
            if (now - win.WindowStartUtc > TimeSpan.FromMinutes(5)) return false;
            return win.Count >= maxAttempts;
        }
    }

    private void IncrementWindow(string key, DateTimeOffset now)
    {
        if (_loginFailures.Count >= MaxTrackedLoginFailureKeys && !_loginFailures.ContainsKey(key))
        {
            EvictExpired();
            if (_loginFailures.Count >= MaxTrackedLoginFailureKeys) return;
        }
        var win = _loginFailures.GetOrAdd(key, _ => new FailedAttemptWindow { WindowStartUtc = now, Count = 0 });
        lock (win)
        {
            if (now - win.WindowStartUtc > TimeSpan.FromMinutes(5))
            {
                win.WindowStartUtc = now;
                win.Count = 1;
            }
            else
            {
                win.Count++;
            }
        }
    }

    public void Dispose()
    {
        foreach (var kv in _sessions)
        {
            if (_sessions.TryRemove(kv.Key, out var s))
            {
                try { SessionRemoved?.Invoke(kv.Key); } catch { }
                s.Dispose();
            }
        }
    }
}

public sealed class SessionCleanupBackgroundService(MailSessionStore store) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(2));
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            store.EvictExpired();
        }
    }
}
