using MailKit.Net.Imap;
using MailKit.Security;
using Microsoft.Extensions.Options;
using Nextxch.LiteWebmail.Options;
using Nextxch.LiteWebmail.Services;
using Xunit;

namespace Nextxch.LiteWebmail.Tests;

public sealed class MailSessionStoreTests
{
    private sealed class StaticOptionsMonitor(WebmailOptions value) : IOptionsMonitor<WebmailOptions>
    {
        public WebmailOptions CurrentValue => value;
        public WebmailOptions Get(string? name) => value;
        public IDisposable? OnChange(Action<WebmailOptions, string?> listener) => null;
    }

    [Fact]
    public void EnforcesLoginRateLimitingAndClearsOnSuccess()
    {
        using var store = new MailSessionStore(new StaticOptionsMonitor(new WebmailOptions()));

        for (int i = 0; i < 9; i++)
        {
            store.RecordLoginFailure("198.51.100.10", "user@example.com");
            Assert.False(store.IsLoginRateLimited("198.51.100.10", "user@example.com"));
        }

        store.RecordLoginFailure("198.51.100.10", "user@example.com");
        Assert.True(store.IsLoginRateLimited("198.51.100.10", "user@example.com"));

        store.ClearLoginFailures("198.51.100.10", "user@example.com");
        Assert.False(store.IsLoginRateLimited("198.51.100.10", "user@example.com"));
    }

    [Fact]
    public void CreatesRetrievesAndRemovesSessionCleanly()
    {
        using var store = new MailSessionStore(new StaticOptionsMonitor(new WebmailOptions { SessionIdleMinutes = 30 }));
        var target = new MailServerTarget("10.0.0.10", 993, SecureSocketOptions.SslOnConnect, "10.0.0.10", 587, SecureSocketOptions.StartTls, "mail.example.com", false);

        var created = store.Create("user@example.com", "secret-pass", target, new ImapClient());
        Assert.NotNull(store.TryGet(created.Token));
        Assert.Equal("user@example.com", store.TryGet(created.Token)!.Email);

        store.Remove(created.Token);
        Assert.Null(store.TryGet(created.Token));
        Assert.Equal(string.Empty, created.Password);
    }

    [Fact]
    public void IsolatesMultipleConcurrentAccountSessionsAcrossTabs()
    {
        using var store = new MailSessionStore(new StaticOptionsMonitor(new WebmailOptions { SessionIdleMinutes = 30 }));
        var target = new MailServerTarget("10.0.0.10", 993, SecureSocketOptions.SslOnConnect, "10.0.0.10", 587, SecureSocketOptions.StartTls, "mail.example.com", false);

        string? removedToken = null;
        store.SessionRemoved += t => removedToken = t;

        var tab1 = store.Create("alice@example.com", "pw1", target, new ImapClient());
        var tab2 = store.Create("bob@example.com", "pw2", target, new ImapClient());
        var tab3 = store.Create("ALICE@EXAMPLE.COM", "pw1", target, new ImapClient());

        Assert.NotEqual(tab1.Token, tab2.Token);
        Assert.NotEqual(tab1.Token, tab3.Token);
        Assert.Equal(tab1.AccountGroupKey, tab3.AccountGroupKey);
        Assert.NotEqual(tab1.AccountGroupKey, tab2.AccountGroupKey);

        // Logging out Tab 1 removes ONLY Tab 1 while Tab 2 and Tab 3 stay active
        store.Remove(tab1.Token);
        Assert.Equal(tab1.Token, removedToken);
        Assert.Null(store.TryGet(tab1.Token));
        Assert.NotNull(store.TryGet(tab2.Token));
        Assert.NotNull(store.TryGet(tab3.Token));
    }

    [Fact]
    public void RealtimeTicket_IsSingleUseAndCannotAuthenticateApiEndpoints()
    {
        using var store = new MailSessionStore(new StaticOptionsMonitor(new WebmailOptions { SessionIdleMinutes = 30 }));
        var target = new MailServerTarget("10.0.0.10", 993, SecureSocketOptions.SslOnConnect, "10.0.0.10", 587, SecureSocketOptions.StartTls, "mail.example.com", false);

        var session = store.Create("alice@example.com", "pw", target, new ImapClient());
        string ticket = store.CreateRealtimeTicket(session);

        Assert.StartsWith("rt_", ticket);
        Assert.NotEqual(session.Token, ticket);
        // Ticket cannot be used as a regular API Bearer session token
        Assert.Null(store.TryGet(ticket));
        // Full API session token cannot be accepted as a SignalR realtime ticket
        Assert.Null(store.ValidateRealtimeTicket(session.Token, consume: true));

        // Ticket works exactly once when consumed
        Assert.NotNull(store.ValidateRealtimeTicket(ticket, consume: true));
        Assert.Null(store.ValidateRealtimeTicket(ticket, consume: true));
    }
}
