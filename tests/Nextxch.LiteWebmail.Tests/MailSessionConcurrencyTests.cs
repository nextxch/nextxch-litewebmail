using System.Collections.Concurrent;
using MailKit.Security;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Nextxch.LiteWebmail.Options;
using Nextxch.LiteWebmail.Services;
using Xunit;

namespace Nextxch.LiteWebmail.Tests;

public sealed class MailSessionConcurrencyTests
{
    private sealed class StaticOptionsMonitor(WebmailOptions value) : IOptionsMonitor<WebmailOptions>
    {
        public WebmailOptions CurrentValue => value;
        public WebmailOptions Get(string? name) => value;
        public IDisposable? OnChange(Action<WebmailOptions, string?> listener) => null;
    }

    private static MailServerTarget CreateLoopbackTarget(int imapPort) =>
        new("127.0.0.1", imapPort, SecureSocketOptions.None, "127.0.0.1", 25, SecureSocketOptions.None, null, false);

    [Fact]
    public async Task ConcurrentDispose_DuringActiveExecuteImapAsync_DefersCleanupWithZeroObjectDisposedException()
    {
        await using var imap = new LoopbackImapServer("alice@example.com", "pw123");
        var service = new ImapMailService(new EmailHtmlSanitizer(), NullLogger<ImapMailService>.Instance);
        var target = CreateLoopbackTarget(imap.Port);

        var connectedClient = await service.ConnectAndAuthenticateAsync("alice@example.com", "pw123", target, CancellationToken.None);
        var session = new UserMailSession("tok-active", "alice@example.com", "pw123", target)
        {
            Client = connectedClient
        };

        var enteredGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var allowFinish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var inFlightTask = service.ExecuteImapAsync(session, async (client, ct) =>
        {
            enteredGate.SetResult();
            await allowFinish.Task.WaitAsync(ct);

            // Even though Dispose() was already invoked concurrently, client must remain usable until action completes
            Assert.True(client.IsConnected);
            await client.NoOpAsync(ct);
            return "ok";
        }, CancellationToken.None);

        await enteredGate.Task.WaitAsync(TimeSpan.FromSeconds(5));

        // Concurrently dispose the session while ExecuteImapAsync is mid-command
        session.Dispose();

        Assert.True(session.IsDisposed);
        Assert.Equal(string.Empty, session.Password);
        // Underlying resources must NOT be torn down mid-command
        Assert.False(session.IsResourcesDisposed);

        // Let the in-flight IMAP command finish; Gate.Release() must NOT throw ObjectDisposedException
        allowFinish.SetResult();
        string result = await inFlightTask.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal("ok", result);

        // Once the in-flight operation finishes, deferred disposal must immediately clean up Client & Gate
        Assert.True(session.IsResourcesDisposed);
        Assert.Null(session.Client);
    }

    [Fact]
    public async Task ConcurrentDispose_WithQueuedWaiterOnGate_ThrowsAuthenticationExceptionNeverObjectDisposed()
    {
        await using var imap = new LoopbackImapServer("alice@example.com", "pw123");
        var service = new ImapMailService(new EmailHtmlSanitizer(), NullLogger<ImapMailService>.Instance);
        var target = CreateLoopbackTarget(imap.Port);

        var connectedClient = await service.ConnectAndAuthenticateAsync("alice@example.com", "pw123", target, CancellationToken.None);
        var session = new UserMailSession("tok-queued", "alice@example.com", "pw123", target)
        {
            Client = connectedClient
        };

        var firstEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var firstTask = service.ExecuteImapAsync(session, async (client, ct) =>
        {
            firstEntered.SetResult();
            await releaseFirst.Task.WaitAsync(ct);
            await client.NoOpAsync(ct);
            return 1;
        }, CancellationToken.None);

        await firstEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));

        // Second caller queues on Gate while first caller holds it
        var secondTask = Task.Run(() => service.ExecuteImapAsync(session, async (client, ct) =>
        {
            await client.NoOpAsync(ct);
            return 2;
        }, CancellationToken.None));

        // Give second caller a moment to enter Gate.WaitAsync
        await Task.Delay(50);

        // Dispose concurrently while caller 1 is executing and caller 2 is queued on Gate
        session.Dispose();

        // Release caller 1
        releaseFirst.SetResult();

        Assert.Equal(1, await firstTask.WaitAsync(TimeSpan.FromSeconds(5)));

        // Caller 2 must cleanly receive AuthenticationException (never ObjectDisposedException!)
        var ex = await Assert.ThrowsAsync<AuthenticationException>(() => secondTask.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Contains("expired", ex.Message, StringComparison.OrdinalIgnoreCase);

        Assert.True(session.IsResourcesDisposed);
        Assert.Null(session.Client);
    }

    [Fact]
    public async Task ExecuteImapAsync_OnAlreadyDisposedSession_ThrowsAuthenticationExceptionNotObjectDisposed()
    {
        var service = new ImapMailService(new EmailHtmlSanitizer(), NullLogger<ImapMailService>.Instance);
        var target = CreateLoopbackTarget(143);
        var session = new UserMailSession("tok-dead", "alice@example.com", "pw123", target);
        session.Dispose();

        await Assert.ThrowsAsync<AuthenticationException>(() =>
            service.ExecuteImapAsync(session, (_, _) => Task.FromResult(true), CancellationToken.None));
    }

    [Fact]
    public async Task CancelledWaiterAndConcurrentDispose_StillRunsDeferredCleanupCleanly()
    {
        await using var imap = new LoopbackImapServer("alice@example.com", "pw123");
        var service = new ImapMailService(new EmailHtmlSanitizer(), NullLogger<ImapMailService>.Instance);
        var target = CreateLoopbackTarget(imap.Port);

        var connectedClient = await service.ConnectAndAuthenticateAsync("alice@example.com", "pw123", target, CancellationToken.None);
        var session = new UserMailSession("tok-cancel", "alice@example.com", "pw123", target)
        {
            Client = connectedClient
        };

        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var holder = service.ExecuteImapAsync(session, async (client, ct) =>
        {
            entered.SetResult();
            await release.Task.WaitAsync(ct);
            await client.NoOpAsync(ct);
            return true;
        }, CancellationToken.None);

        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));

        using var cancelCts = new CancellationTokenSource();
        var waiter = Task.Run(() => service.ExecuteImapAsync(session, (_, _) => Task.FromResult(true), cancelCts.Token));
        await Task.Delay(40);

        await cancelCts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiter.WaitAsync(TimeSpan.FromSeconds(5)));

        session.Dispose();
        release.SetResult();

        Assert.True(await holder.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.True(session.IsResourcesDisposed);
    }

    [Fact]
    public async Task StressTest_ParallelExecuteImapAndStoreRemove_ZeroObjectDisposedExceptions()
    {
        await using var imap = new LoopbackImapServer("alice@example.com", "pw123");
        var service = new ImapMailService(new EmailHtmlSanitizer(), NullLogger<ImapMailService>.Instance);
        using var store = new MailSessionStore(new StaticOptionsMonitor(new WebmailOptions { SessionIdleMinutes = 30 }));
        var target = CreateLoopbackTarget(imap.Port);

        var unexpectedExceptions = new ConcurrentBag<Exception>();

        for (int iter = 0; iter < 15; iter++)
        {
            var client = await service.ConnectAndAuthenticateAsync("alice@example.com", "pw123", target, CancellationToken.None);
            var session = store.Create("alice@example.com", "pw123", target, client);

            var tasks = new List<Task>();
            for (int w = 0; w < 6; w++)
            {
                tasks.Add(Task.Run(async () =>
                {
                    try
                    {
                        await service.ExecuteImapAsync(session, async (c, ct) =>
                        {
                            await c.NoOpAsync(ct);
                            await Task.Delay(5, ct);
                            return true;
                        }, CancellationToken.None);
                    }
                    catch (AuthenticationException)
                    {
                        // Expected once session is removed/disposed
                    }
                    catch (Exception ex)
                    {
                        unexpectedExceptions.Add(ex);
                    }
                }));
            }

            tasks.Add(Task.Run(async () =>
            {
                await Task.Delay(iter % 10);
                store.Remove(session.Token);
            }));

            await Task.WhenAll(tasks).WaitAsync(TimeSpan.FromSeconds(10));
            Assert.True(session.IsResourcesDisposed);
        }

        Assert.Empty(unexpectedExceptions);
    }
}
