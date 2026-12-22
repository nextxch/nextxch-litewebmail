using System.Collections.Concurrent;
using MailKit;
using MailKit.Net.Imap;
using Microsoft.AspNetCore.SignalR;
using Nextxch.LiteWebmail.Hubs;
using Nextxch.LiteWebmail.Models;

namespace Nextxch.LiteWebmail.Services;

/// <summary>
/// Maintains one lightweight IMAP IDLE (or NOOP fallback) background connection per active SignalR session
/// and pushes real-time MailboxChanged / NewMail events to connected browser tabs over SignalR.
/// </summary>
public sealed class ImapIdleWatcherManager : IDisposable
{
    private readonly ConcurrentDictionary<string, WatcherEntry> _watchers = new(StringComparer.Ordinal);
    private readonly MailSessionStore _sessions;
    private readonly ImapMailService _mail;
    private readonly IHubContext<MailHub> _hub;
    private readonly ILogger<ImapIdleWatcherManager> _logger;

    private sealed class WatcherEntry : IDisposable
    {
        public CancellationTokenSource Cts { get; } = new();
        public int ConnectionCount;
        public CancellationTokenSource? StopGraceCts;
        public Task? LoopTask;

        public void Dispose()
        {
            try { StopGraceCts?.Cancel(); StopGraceCts?.Dispose(); } catch { }
            try { Cts.Cancel(); Cts.Dispose(); } catch { }
        }
    }

    public ImapIdleWatcherManager(
        MailSessionStore sessions,
        ImapMailService mail,
        IHubContext<MailHub> hub,
        ILogger<ImapIdleWatcherManager> logger)
    {
        _sessions = sessions;
        _mail = mail;
        _hub = hub;
        _logger = logger;
        _sessions.SessionRemoved += StopWatcher;
    }

    public void RegisterConnection(UserMailSession session)
    {
        var entry = _watchers.GetOrAdd(session.Token, _ => new WatcherEntry());
        lock (entry)
        {
            entry.ConnectionCount++;
            if (entry.StopGraceCts is not null)
            {
                try { entry.StopGraceCts.Cancel(); entry.StopGraceCts.Dispose(); } catch { }
                entry.StopGraceCts = null;
            }
            entry.LoopTask ??= Task.Run(() => RunIdleLoopAsync(session, entry.Cts.Token));
        }
    }

    public void UnregisterConnection(string token)
    {
        if (!_watchers.TryGetValue(token, out var entry)) return;

        CancellationTokenSource? grace = null;
        lock (entry)
        {
            entry.ConnectionCount = Math.Max(0, entry.ConnectionCount - 1);
            if (entry.ConnectionCount == 0)
            {
                try { entry.StopGraceCts?.Cancel(); entry.StopGraceCts?.Dispose(); } catch { }
                grace = new CancellationTokenSource();
                entry.StopGraceCts = grace;
            }
        }

        if (grace is not null)
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(10), grace.Token).ConfigureAwait(false);
                    if (_watchers.TryGetValue(token, out var current))
                    {
                        bool shouldStop;
                        lock (current) shouldStop = current.ConnectionCount == 0;
                        if (shouldStop) StopWatcher(token);
                    }
                }
                catch (OperationCanceledException) { }
            });
        }
    }

    public void StopWatcher(string token)
    {
        if (_watchers.TryRemove(token, out var entry))
        {
            entry.Dispose();
        }
    }

    private async Task RunIdleLoopAsync(UserMailSession session, CancellationToken ct)
    {
        int backoffSec = 5;
        while (!ct.IsCancellationRequested && !session.IsDisposed)
        {
            ImapClient? idleClient = null;
            try
            {
                string password = session.Password;
                if (session.IsDisposed || string.IsNullOrEmpty(password)) break;

                idleClient = await _mail.ConnectAndAuthenticateAsync(session.Email, password, session.Server, ct).ConfigureAwait(false);
                var inbox = idleClient.Inbox;
                await inbox.OpenAsync(FolderAccess.ReadOnly, ct).ConfigureAwait(false);

                int lastCount = inbox.Count;
                backoffSec = 5;

                bool supportsIdle = idleClient.Capabilities.Contains(ImapCapability.Idle);
                if (supportsIdle)
                {
                    while (!ct.IsCancellationRequested && !session.IsDisposed && idleClient.IsConnected)
                    {
                        using var doneCts = new CancellationTokenSource(TimeSpan.FromMinutes(9));
                        bool changed = false;

                        void OnChanged(object? _, EventArgs __)
                        {
                            changed = true;
                            try { doneCts.Cancel(); } catch { }
                        }

                        inbox.CountChanged += OnChanged;
                        inbox.MessageExpunged += OnChanged;
                        try
                        {
                            await idleClient.IdleAsync(doneCts.Token, ct).ConfigureAwait(false);
                        }
                        finally
                        {
                            inbox.CountChanged -= OnChanged;
                            inbox.MessageExpunged -= OnChanged;
                        }

                        if (ct.IsCancellationRequested || session.IsDisposed) break;

                        // Refresh counts after IDLE wakes
                        await idleClient.NoOpAsync(ct).ConfigureAwait(false);
                        int currentCount = inbox.Count;

                        if (currentCount > lastCount)
                        {
                            int delta = currentCount - lastCount;
                            lastCount = currentCount;
                            await _hub.Clients.Group(session.AccountGroupKey).SendAsync(
                                "NewMail",
                                new MailboxEventDto("idle_new_mail", inbox.FullName, delta, currentCount),
                                ct).ConfigureAwait(false);
                        }
                        else if (changed || currentCount != lastCount)
                        {
                            lastCount = currentCount;
                            await _hub.Clients.Group(session.AccountGroupKey).SendAsync(
                                "MailboxChanged",
                                new MailboxEventDto("idle_changed", inbox.FullName, null, currentCount),
                                ct).ConfigureAwait(false);
                        }
                    }
                }
                else
                {
                    // Fallback for IMAP servers without RFC 2177 IDLE: lightweight NOOP every 20s
                    while (!ct.IsCancellationRequested && !session.IsDisposed && idleClient.IsConnected)
                    {
                        await Task.Delay(TimeSpan.FromSeconds(20), ct).ConfigureAwait(false);
                        await idleClient.NoOpAsync(ct).ConfigureAwait(false);
                        int currentCount = inbox.Count;
                        if (currentCount > lastCount)
                        {
                            int delta = currentCount - lastCount;
                            lastCount = currentCount;
                            await _hub.Clients.Group(session.AccountGroupKey).SendAsync(
                                "NewMail",
                                new MailboxEventDto("poll_new_mail", inbox.FullName, delta, currentCount),
                                ct).ConfigureAwait(false);
                        }
                        else if (currentCount != lastCount)
                        {
                            lastCount = currentCount;
                            await _hub.Clients.Group(session.AccountGroupKey).SendAsync(
                                "MailboxChanged",
                                new MailboxEventDto("poll_changed", inbox.FullName, null, currentCount),
                                ct).ConfigureAwait(false);
                        }
                    }
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested || session.IsDisposed)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "IMAP IDLE watcher reconnecting for {Email} in {Sec}s.", session.Email, backoffSec);
                try { await Task.Delay(TimeSpan.FromSeconds(backoffSec), ct).ConfigureAwait(false); } catch { break; }
                backoffSec = Math.Min(30, backoffSec * 2);
            }
            finally
            {
                if (idleClient is not null)
                {
                    try
                    {
                        if (idleClient.IsConnected) idleClient.Disconnect(true);
                    }
                    catch { }
                    idleClient.Dispose();
                }
            }
        }
    }

    public void Dispose()
    {
        _sessions.SessionRemoved -= StopWatcher;
        foreach (var kv in _watchers)
        {
            if (_watchers.TryRemove(kv.Key, out var entry))
            {
                entry.Dispose();
            }
        }
    }
}
