using Microsoft.AspNetCore.SignalR;
using Nextxch.LiteWebmail.Services;

namespace Nextxch.LiteWebmail.Hubs;

/// <summary>
/// Real-time SignalR hub scoped to each tab's Bearer session token.
/// Supports multiple different mail accounts simultaneously across browser tabs.
/// </summary>
public sealed class MailHub(
    MailSessionStore sessions,
    ImapIdleWatcherManager idleWatchers) : Hub
{
    private const string TokenItemKey = "nx_lite_token";

    public override async Task OnConnectedAsync()
    {
        string? ticket = ExtractToken(Context);
        // Only accept short-lived single-use realtime tickets (never full API session Bearer tokens)
        var session = sessions.ValidateRealtimeTicket(ticket, consume: true);
        if (session is null)
        {
            Context.Abort();
            return;
        }

        Context.Items[TokenItemKey] = session.Token;
        await Groups.AddToGroupAsync(Context.ConnectionId, $"session:{session.Token}");
        await Groups.AddToGroupAsync(Context.ConnectionId, session.AccountGroupKey);
        idleWatchers.RegisterConnection(session);

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (Context.Items.TryGetValue(TokenItemKey, out object? raw) && raw is string token)
        {
            idleWatchers.UnregisterConnection(token);
        }
        await base.OnDisconnectedAsync(exception);
    }

    private static string? ExtractToken(HubCallerContext context)
    {
        var http = context.GetHttpContext();
        if (http is null) return null;

        string auth = http.Request.Headers.Authorization.ToString();
        if (auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return auth[7..].Trim();
        }

        // Standard SignalR WebSockets transport passes accessTokenFactory via ?access_token=...
        string qToken = http.Request.Query["access_token"].ToString().Trim();
        return string.IsNullOrEmpty(qToken) ? null : qToken;
    }
}
