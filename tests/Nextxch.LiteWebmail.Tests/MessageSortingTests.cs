using MailKit;
using MailKit.Security;
using Nextxch.LiteWebmail.Models;
using Nextxch.LiteWebmail.Options;
using Nextxch.LiteWebmail.Services;
using Xunit;

namespace Nextxch.LiteWebmail.Tests;

public sealed class MessageSortingTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 10, 6, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ResolveMessageDateUtc_PrefersPlausibleEnvelopeDateAndRejectsBogusFutureOrEpochDates()
    {
        var realEnv = new DateTimeOffset(2026, 12, 9, 14, 30, 0, TimeSpan.FromHours(1));
        var internalDt = new DateTimeOffset(2026, 12, 9, 13, 31, 0, TimeSpan.Zero);

        // Normal mail: uses envelope Date normalized to UTC
        Assert.Equal(realEnv.ToUniversalTime(), ImapMailService.ResolveMessageDateUtc(realEnv, internalDt, FixedNow));

        // Missing Date header (e.g. draft): uses InternalDate
        Assert.Equal(internalDt, ImapMailService.ResolveMessageDateUtc(null, internalDt, FixedNow));

        // Spam with future year 2099: falls back to InternalDate
        var spamFuture = new DateTimeOffset(2099, 1, 1, 0, 0, 0, TimeSpan.Zero);
        Assert.Equal(internalDt, ImapMailService.ResolveMessageDateUtc(spamFuture, internalDt, FixedNow));

        // Corrupt epoch year 1970: falls back to InternalDate
        var epochDate = new DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero);
        Assert.Equal(internalDt, ImapMailService.ResolveMessageDateUtc(epochDate, internalDt, FixedNow));

        // Both missing: returns UnixEpoch instead of UtcNow so broken mail never jumps to top as "Today"
        Assert.Equal(DateTimeOffset.UnixEpoch, ImapMailService.ResolveMessageDateUtc(null, null, FixedNow));
    }

    [Fact]
    public void SortSummariesByDate_SortsChronologicallyEvenWhenUidsAreOutOfOrder()
    {
        // Typical migrated/appended Sent folder: older email has a HIGHER UID than newer email
        var items = new[]
        {
            MakeSummary(uid: 900, dateUtc: new DateTimeOffset(2024, 5, 1, 10, 0, 0, TimeSpan.Zero)),
            MakeSummary(uid: 120, dateUtc: new DateTimeOffset(2026, 12, 10, 5, 0, 0, TimeSpan.Zero)),
            MakeSummary(uid: 500, dateUtc: new DateTimeOffset(2026, 12, 9, 18, 0, 0, TimeSpan.Zero)),
            MakeSummary(uid: 505, dateUtc: new DateTimeOffset(2026, 12, 9, 18, 0, 0, TimeSpan.Zero)),
        };

        var desc = ImapMailService.SortSummariesByDate(items, ascending: false);
        Assert.Equal([120u, 505u, 500u, 900u], desc.Select(m => m.Uid).ToArray());

        var asc = ImapMailService.SortSummariesByDate(items, ascending: true);
        Assert.Equal([900u, 500u, 505u, 120u], asc.Select(m => m.Uid).ToArray());
    }

    [Fact]
    public void UserMailSession_CachesAndInvalidatesFolderSortOrder()
    {
        var target = new MailServerTarget("10.0.0.10", 993, SecureSocketOptions.SslOnConnect, "10.0.0.10", 587, SecureSocketOptions.StartTls, null, false);
        using var session = new UserMailSession("tok", "alice@example.com", "pw", target);

        IReadOnlyList<UniqueId> uids = [new UniqueId(120), new UniqueId(505), new UniqueId(900)];
        session.SetFolderOrder(new CachedFolderOrder("Sent", 42, 3, 901, "desc", uids, DateTimeOffset.UtcNow));

        // Exact metadata match hits cache
        Assert.Same(uids, session.TryGetFolderOrder("Sent", 42, 3, 901, "desc"));
        // Different sort direction or changed folder count misses cache
        Assert.Null(session.TryGetFolderOrder("Sent", 42, 3, 901, "asc"));
        Assert.Null(session.TryGetFolderOrder("Sent", 42, 4, 902, "desc"));

        // Explicit invalidation clears folder cache
        session.InvalidateFolderOrder("Sent");
        Assert.Null(session.TryGetFolderOrder("Sent", 42, 3, 901, "desc"));
    }

    private static MessageSummaryDto MakeSummary(uint uid, DateTimeOffset dateUtc) =>
        new(uid, "Sent", $"Subj {uid}", "Alice", "alice@example.com", "bob@example.com", dateUtc, 1024, true, false, false, false);
}
