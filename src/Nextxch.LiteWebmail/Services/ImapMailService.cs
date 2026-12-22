using System.IO.Compression;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Net.Smtp;
using MailKit.Search;
using MailKit.Security;
using MimeKit;
using Nextxch.LiteWebmail.Models;
using Nextxch.LiteWebmail.Options;

namespace Nextxch.LiteWebmail.Services;

public sealed partial class ImapMailService(EmailHtmlSanitizer sanitizer, ILogger<ImapMailService> logger)
{
    private const int MaxInlineImageBytes = 4 * 1024 * 1024;       // 4 MB cap per inline data: image
    private const int MaxTotalInlineImageBytes = 10 * 1024 * 1024; // 10 MB total inline image cap per message
    private const int MaxDownloadBytes = 50 * 1024 * 1024;         // 50 MB max single/ZIP/EML download buffer
    private const int MaxBulkUids = 500;
    private const int ImapUidBatchSize = 25;
    private const int MaxRecipientsPerMessage = 100;
    private const MessageSummaryItems FullSummaryItems =
        MessageSummaryItems.UniqueId |
        MessageSummaryItems.Envelope |
        MessageSummaryItems.Flags |
        MessageSummaryItems.InternalDate |
        MessageSummaryItems.Size |
        MessageSummaryItems.BodyStructure;

    private const MessageSummaryItems SafeSummaryItems =
        MessageSummaryItems.UniqueId |
        MessageSummaryItems.Envelope |
        MessageSummaryItems.Flags |
        MessageSummaryItems.InternalDate |
        MessageSummaryItems.Size;

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex HtmlTagRegex();

    [GeneratedRegex(@"<img\b[^>]*\bsrc\s*=\s*[""']?\s*cid:([^""'\s<>)\]]+)", RegexOptions.IgnoreCase)]
    private static partial Regex CidRefRegex();

    public async Task<ImapClient> ConnectAndAuthenticateAsync(
        string email,
        string password,
        MailServerTarget target,
        CancellationToken ct,
        int timeoutMs = 20_000)
    {
        var client = new ImapClient
        {
            Timeout = timeoutMs,
            SslProtocols = System.Security.Authentication.SslProtocols.Tls12 | System.Security.Authentication.SslProtocols.Tls13,
            ServerCertificateValidationCallback = (_, cert, chain, errors) =>
                ValidateServerCertificate(target, cert, chain, errors)
        };

        Socket? pinnedSocket = null;
        try
        {
            if (target.PinnedImapAddresses is { Count: > 0 } pinnedAddrs)
            {
                pinnedSocket = await ConnectPinnedSocketAsync(pinnedAddrs, target.ImapPort, timeoutMs, ct).ConfigureAwait(false);
                await client.ConnectAsync(pinnedSocket, target.ImapHost, target.ImapPort, target.ImapSecurity, ct).ConfigureAwait(false);
                pinnedSocket = null;
            }
            else
            {
                await client.ConnectAsync(target.ImapHost, target.ImapPort, target.ImapSecurity, ct).ConfigureAwait(false);
            }
            await client.AuthenticateAsync(email, password, ct).ConfigureAwait(false);
            return client;
        }
        catch
        {
            try { pinnedSocket?.Dispose(); } catch { }
            client.Dispose();
            throw;
        }
    }

    private static async Task<Socket> ConnectPinnedSocketAsync(
        IReadOnlyList<IPAddress> addresses,
        int port,
        int timeoutMs,
        CancellationToken ct)
    {
        Exception? lastError = null;
        var ordered = addresses
            .OrderBy(a => a.AddressFamily == AddressFamily.InterNetwork ? 0 : 1)
            .ToList();

        using var totalCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        totalCts.CancelAfter(timeoutMs);

        foreach (var ip in ordered)
        {
            var socket = new Socket(ip.AddressFamily, SocketType.Stream, ProtocolType.Tcp)
            {
                NoDelay = true
            };
            try
            {
                await socket.ConnectAsync(new IPEndPoint(ip, port), totalCts.Token).ConfigureAwait(false);
                return socket;
            }
            catch (Exception ex)
            {
                socket.Dispose();
                lastError = ex;
                if (ct.IsCancellationRequested)
                {
                    throw new OperationCanceledException(ct);
                }
                if (totalCts.IsCancellationRequested)
                {
                    throw new TimeoutException($"Connection to mail server timed out after {timeoutMs} ms.", ex);
                }
            }
        }

        throw lastError ?? new SocketException((int)SocketError.HostUnreachable);
    }

    public async Task<T> ExecuteImapAsync<T>(
        UserMailSession session,
        Func<ImapClient, CancellationToken, Task<T>> action,
        CancellationToken ct)
    {
        using var lease = await session.TryAcquireImapLeaseAsync(ct).ConfigureAwait(false)
            ?? throw new AuthenticationException("Session expired.");

        session.Touch();
        for (int attempt = 0; attempt < 2; attempt++)
        {
            if (session.Client is null || !session.Client.IsConnected || !session.Client.IsAuthenticated)
            {
                if (session.IsDisposed || string.IsNullOrEmpty(lease.PasswordSnapshot))
                {
                    throw new AuthenticationException("Session expired.");
                }
                DisposeClientQuietly(session);
                session.Client = await ConnectAndAuthenticateAsync(session.Email, lease.PasswordSnapshot, session.Server, ct).ConfigureAwait(false);
            }

            try
            {
                return await action(session.Client, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (attempt == 0 && !session.IsDisposed && IsTransientConnectionError(ex))
            {
                DisposeClientQuietly(session);
            }
        }

        throw new InvalidOperationException("IMAP connection failed after reconnect.");
    }

    public Task<(long? UsedBytes, long? LimitBytes)> GetQuotaAsync(UserMailSession session, CancellationToken ct)
    {
        return ExecuteImapAsync(session, async (client, token) =>
        {
            if (!client.Capabilities.Contains(ImapCapability.Quota))
            {
                return ((long?)null, (long?)null);
            }

            try
            {
                var quota = await client.Inbox.GetQuotaAsync(token).ConfigureAwait(false);
                if (quota is not null && (quota.CurrentStorageSize.HasValue || quota.StorageLimit.HasValue))
                {
                    // IMAP QUOTA storage units are KiB (1024 bytes) per RFC 2087 / RFC 9208
                    long? used = quota.CurrentStorageSize.HasValue ? quota.CurrentStorageSize.Value * 1024L : null;
                    long? limit = quota.StorageLimit.HasValue ? quota.StorageLimit.Value * 1024L : null;
                    return (used, limit);
                }
            }
            catch
            {
                // Some servers advertise QUOTA without a quota root configured
            }

            return ((long?)null, (long?)null);
        }, ct);
    }

    public Task<IReadOnlyList<FolderDto>> GetFoldersAsync(UserMailSession session, CancellationToken ct)
    {
        return ExecuteImapAsync<IReadOnlyList<FolderDto>>(session, async (client, token) =>
        {
            var ns = client.PersonalNamespaces.FirstOrDefault() ?? new FolderNamespace('/', string.Empty);
            var root = client.GetFolder(ns);
            var all = await root.GetSubfoldersAsync(StatusItems.Count | StatusItems.Unread, subscribedOnly: false, token).ConfigureAwait(false);

            // Query real IMAP LSUB subscriptions on the server (cached 60s per session to save round-trips)
            HashSet<string> subscribedSet;
            var cachedSub = session.Subscriptions;
            if (cachedSub is not null && DateTimeOffset.UtcNow - cachedSub.CachedUtc < TimeSpan.FromSeconds(60))
            {
                subscribedSet = cachedSub.SubscribedPaths;
            }
            else
            {
                subscribedSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    var lsubFolders = await client.GetFoldersAsync(ns, StatusItems.None, subscribedOnly: true, token).ConfigureAwait(false);
                    foreach (var sf in lsubFolders)
                    {
                        if (!string.IsNullOrWhiteSpace(sf.FullName))
                        {
                            subscribedSet.Add(sf.FullName);
                        }
                    }
                    session.Subscriptions = new CachedSubscriptions(subscribedSet, DateTimeOffset.UtcNow);
                }
                catch (Exception ex)
                {
                    logger.LogDebug(ex, "IMAP LSUB query failed; falling back to folder IsSubscribed flags.");
                }
            }

            var flat = new List<(IMailFolder Folder, int Depth)>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            async Task WalkAsync(IMailFolder f, int depth)
            {
                if (!seen.Add(f.FullName)) return;
                flat.Add((f, depth));
                if (f.Attributes.HasFlag(FolderAttributes.HasChildren))
                {
                    try
                    {
                        var children = await f.GetSubfoldersAsync(StatusItems.Count | StatusItems.Unread, subscribedOnly: false, token).ConfigureAwait(false);
                        foreach (var c in children.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
                        {
                            await WalkAsync(c, depth + 1).ConfigureAwait(false);
                        }
                    }
                    catch { }
                }
            }

            // Ensure INBOX is always present first (avoid duplicate STATUS round-trip if GetSubfoldersAsync already fetched it)
            var inboxInList = all.FirstOrDefault(f => f.FullName.Equals("INBOX", StringComparison.OrdinalIgnoreCase));
            if (inboxInList is not null)
            {
                await WalkAsync(inboxInList, 0).ConfigureAwait(false);
            }
            else if (client.Inbox is not null)
            {
                if (!client.Inbox.IsOpen)
                {
                    await client.Inbox.StatusAsync(StatusItems.Count | StatusItems.Unread, token).ConfigureAwait(false);
                }
                await WalkAsync(client.Inbox, 0).ConfigureAwait(false);
            }

            foreach (var f in all)
            {
                await WalkAsync(f, 0).ConfigureAwait(false);
            }

            var dtos = flat.Select(item =>
            {
                var f = item.Folder;
                string role = DetectFolderRole(f);
                bool canSelect = !f.Attributes.HasFlag(FolderAttributes.NoSelect) && !f.Attributes.HasFlag(FolderAttributes.NonExistent);
                bool isSub = role == "inbox" || f.IsSubscribed || subscribedSet.Contains(f.FullName);
                string delim = f.DirectorySeparator == '\0' ? "/" : f.DirectorySeparator.ToString();
                return new FolderDto(
                    FullName: f.FullName,
                    Name: f.Name,
                    Role: role,
                    UnreadCount: canSelect ? f.Unread : 0,
                    TotalCount: canSelect ? f.Count : 0,
                    CanSelect: canSelect,
                    Depth: item.Depth,
                    IsSubscribed: isSub,
                    Delimiter: delim);
            }).ToList();

            return dtos
                .OrderBy(d => d.Depth == 0 ? RoleSortOrder(d.Role) : 10)
                .ThenBy(d => d.FullName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }, ct);
    }

    private const int DirectDateSortMaxMessages = 5_000;
    private const int SortCommandTimeoutMs = 12_000;

    public Task<MessageListResponseDto> GetMessagesAsync(
        UserMailSession session,
        string folderName,
        int page,
        int pageSize,
        string? query,
        string? filter,
        CancellationToken ct,
        string? scope = "headers",
        string? sort = "desc")
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 10, 200);
        string cleanQuery = (query ?? string.Empty).Trim();
        string cleanFilter = (filter ?? "all").Trim().ToLowerInvariant();
        string cleanScope = string.Equals(scope, "full", StringComparison.OrdinalIgnoreCase) ? "full" : "headers";
        bool ascending = string.Equals((sort ?? "desc").Trim(), "asc", StringComparison.OrdinalIgnoreCase);
        string cleanSort = ascending ? "asc" : "desc";

        // Text search runs on a dedicated cancellable IMAP connection with an extended timeout (120s)
        // so large mailboxes (75,000+ emails on hMailServer) never block session.Gate for normal browsing/reading
        // and abort immediately when the user cancels or switches folders.
        if (!string.IsNullOrEmpty(cleanQuery))
        {
            return SearchMessagesDedicatedAsync(session, folderName, page, pageSize, cleanQuery, cleanFilter, cleanScope, cleanSort, ct);
        }

        return ExecuteImapAsync(session, async (client, token) =>
        {
            var folder = await GetFolderSafeAsync(client, folderName, token).ConfigureAwait(false);
            await EnsureFolderOpenAsync(client, folder, FolderAccess.ReadOnly, token).ConfigureAwait(false);

            if (cleanFilter == "all")
            {
                int totalCount = folder.Count;
                if (totalCount == 0)
                {
                    return new MessageListResponseDto(folder.FullName, page, pageSize, 0, cleanQuery, cleanFilter, [], cleanScope);
                }

                // Prefer true chronological sorting (IMAP SORT or lightweight cached date index) so folders
                // whose UIDs/sequence numbers do not match Date order (especially Sent, Drafts, or migrated folders)
                // always display in accurate chronological order across all pages.
                var sortedUids = await TryResolveSortedFolderUidsAsync(client, folder, session, ascending, cleanSort, token).ConfigureAwait(false);
                if (sortedUids is not null && sortedUids.Count > 0)
                {
                    return await BuildPagedSearchResponseAsync(folder, page, pageSize, cleanQuery, cleanFilter, cleanScope, sortedUids, ascending, token).ConfigureAwait(false);
                }

                // Fallback for huge folders on servers without IMAP SORT: contiguous sequence-range FETCH + page date sort
                int startIndex;
                int endIndex;
                if (ascending)
                {
                    startIndex = (page - 1) * pageSize;
                    if (startIndex >= totalCount)
                    {
                        return new MessageListResponseDto(folder.FullName, page, pageSize, totalCount, cleanQuery, cleanFilter, [], cleanScope);
                    }
                    endIndex = Math.Min(totalCount - 1, startIndex + pageSize - 1);
                }
                else
                {
                    endIndex = totalCount - 1 - (page - 1) * pageSize;
                    if (endIndex < 0)
                    {
                        return new MessageListResponseDto(folder.FullName, page, pageSize, totalCount, cleanQuery, cleanFilter, [], cleanScope);
                    }
                    startIndex = Math.Max(0, endIndex - pageSize + 1);
                }

                var rangeItems = await FetchIndexRangeSafelyAsync(folder, startIndex, endIndex, token).ConfigureAwait(false);
                var ordered = SortSummariesByDate(
                    rangeItems.Select(s => ToMessageSummary(folder.FullName, s)),
                    ascending);

                return new MessageListResponseDto(folder.FullName, page, pageSize, totalCount, cleanQuery, cleanFilter, ordered, cleanScope);
            }

            // Filter-only path (unread / flagged)
            SearchQuery sq = cleanFilter switch
            {
                "unread" => SearchQuery.NotSeen,
                "flagged" => SearchQuery.Flagged,
                _ => SearchQuery.All
            };

            IReadOnlyList<UniqueId> orderedUids = await SearchOrSortFilteredUidsAsync(client, folder, sq, ascending, token).ConfigureAwait(false);
            return await BuildPagedSearchResponseAsync(folder, page, pageSize, cleanQuery, cleanFilter, cleanScope, orderedUids, ascending, token).ConfigureAwait(false);
        }, ct);
    }

    private async Task<IReadOnlyList<UniqueId>?> TryResolveSortedFolderUidsAsync(
        ImapClient client,
        IMailFolder folder,
        UserMailSession session,
        bool ascending,
        string sortKey,
        CancellationToken ct)
    {
        int totalCount = folder.Count;
        uint uidNext = folder.UidNext?.Id ?? 0;

        var cached = session.TryGetFolderOrder(folder.FullName, folder.UidValidity, totalCount, uidNext, sortKey);
        if (cached is not null)
        {
            return cached;
        }

        IReadOnlyList<UniqueId>? resolved = null;

        if (client.Capabilities.Contains(ImapCapability.Sort))
        {
            int prevTimeout = client.Timeout;
            try
            {
                client.Timeout = SortCommandTimeoutMs;
                // On small/medium folders (<= 2,500 msgs, covering Sent/Drafts/Trash/normal folders),
                // SORT by RFC 5256 DATE gives exact header-date order even for appended/migrated mail.
                // On very large folders (> 2,500 msgs), SORT by ARRIVAL uses the server's DB timestamp index
                // without opening tens of thousands of .eml files on disk.
                var primaryOrder = totalCount <= DirectDateSortMaxMessages
                    ? (ascending ? OrderBy.Date : OrderBy.ReverseDate)
                    : (ascending ? OrderBy.Arrival : OrderBy.ReverseArrival);
                try
                {
                    var sorted = await folder.SortAsync(SearchQuery.All, [primaryOrder], ct).ConfigureAwait(false);
                    if (sorted.Count > 0)
                    {
                        resolved = sorted.ToList();
                    }
                }
                catch (Exception ex) when (!ct.IsCancellationRequested && totalCount <= DirectDateSortMaxMessages)
                {
                    logger.LogDebug(ex, "IMAP SORT ({Order}) failed for {Folder}, trying ARRIVAL sort.", primaryOrder, folder.FullName);
                    try
                    {
                        var fallbackOrder = ascending ? OrderBy.Arrival : OrderBy.ReverseArrival;
                        var sorted = await folder.SortAsync(SearchQuery.All, [fallbackOrder], ct).ConfigureAwait(false);
                        if (sorted.Count > 0)
                        {
                            resolved = sorted.ToList();
                        }
                    }
                    catch (Exception ex2) when (!ct.IsCancellationRequested)
                    {
                        logger.LogDebug(ex2, "IMAP ARRIVAL sort fallback failed for {Folder}.", folder.FullName);
                    }
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    logger.LogDebug(ex, "IMAP SORT ({Order}) failed for large folder {Folder}, using sequence range.", primaryOrder, folder.FullName);
                }
            }
            finally
            {
                try { client.Timeout = prevTimeout; } catch { }
            }
        }

        // Server does not advertise SORT (or SORT failed) on a small/medium folder:
        // build an accurate in-memory date index from a single contiguous FETCH and cache it.
        if (resolved is null && totalCount <= DirectDateSortMaxMessages)
        {
            try
            {
                IList<IMessageSummary> dateItems;
                try
                {
                    dateItems = await folder.FetchAsync(0, totalCount - 1, MessageSummaryItems.UniqueId | MessageSummaryItems.InternalDate | MessageSummaryItems.Envelope, ct).ConfigureAwait(false);
                }
                catch
                {
                    dateItems = await folder.FetchAsync(0, totalCount - 1, MessageSummaryItems.UniqueId | MessageSummaryItems.InternalDate, ct).ConfigureAwait(false);
                }

                if (dateItems.Count > 0)
                {
                    DateTimeOffset now = DateTimeOffset.UtcNow;
                    resolved = (ascending
                        ? dateItems.OrderBy(s => ResolveMessageDateUtc(s.Envelope?.Date, s.InternalDate, now)).ThenBy(s => s.UniqueId.Id)
                        : dateItems.OrderByDescending(s => ResolveMessageDateUtc(s.Envelope?.Date, s.InternalDate, now)).ThenByDescending(s => s.UniqueId.Id))
                        .Select(s => s.UniqueId)
                        .ToList();
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogDebug(ex, "Lightweight date-index FETCH failed for {Folder}, falling back to sequence range.", folder.FullName);
            }
        }

        if (resolved is not null && resolved.Count > 0)
        {
            session.SetFolderOrder(new CachedFolderOrder(
                folder.FullName,
                folder.UidValidity,
                totalCount,
                uidNext,
                sortKey,
                resolved,
                DateTimeOffset.UtcNow));
        }

        return resolved;
    }

    private async Task<IReadOnlyList<UniqueId>> SearchOrSortFilteredUidsAsync(
        ImapClient client,
        IMailFolder folder,
        SearchQuery sq,
        bool ascending,
        CancellationToken ct)
    {
        if (client.Capabilities.Contains(ImapCapability.Sort))
        {
            int prevTimeout = client.Timeout;
            try
            {
                client.Timeout = SortCommandTimeoutMs;
                var primary = folder.Count <= DirectDateSortMaxMessages
                    ? (ascending ? OrderBy.Date : OrderBy.ReverseDate)
                    : (ascending ? OrderBy.Arrival : OrderBy.ReverseArrival);
                var sorted = await folder.SortAsync(sq, [primary], ct).ConfigureAwait(false);
                return sorted.ToList();
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogDebug(ex, "Filtered IMAP SORT failed for {Folder}, falling back to SEARCH.", folder.FullName);
            }
            finally
            {
                try { client.Timeout = prevTimeout; } catch { }
            }
        }

        var found = await folder.SearchAsync(sq, ct).ConfigureAwait(false);
        return ascending
            ? found.OrderBy(u => u.Id).ToList()
            : found.OrderByDescending(u => u.Id).ToList();
    }

    private async Task<MessageListResponseDto> SearchMessagesDedicatedAsync(
        UserMailSession session,
        string folderName,
        int page,
        int pageSize,
        string cleanQuery,
        string cleanFilter,
        string cleanScope,
        string cleanSort,
        CancellationToken ct)
    {
        bool ascending = cleanSort == "asc";
        string password = session.Password;
        if (session.IsDisposed || string.IsNullOrEmpty(password))
        {
            throw new AuthenticationException("Session expired.");
        }

        session.Touch();
        using var searchClient = await ConnectAndAuthenticateAsync(
            session.Email,
            password,
            session.Server,
            ct,
            timeoutMs: 120_000).ConfigureAwait(false);

        // Immediately tear down the socket if the HTTP request is aborted by the user
        using var cancelReg = ct.Register(() =>
        {
            try { searchClient.Dispose(); } catch { }
        });

        try
        {
            var folder = await GetFolderSafeAsync(searchClient, folderName, ct).ConfigureAwait(false);
            await folder.OpenAsync(FolderAccess.ReadOnly, ct).ConfigureAwait(false);

            if (folder.Count == 0)
            {
                return new MessageListResponseDto(folder.FullName, page, pageSize, 0, cleanQuery, cleanFilter, [], cleanScope);
            }

            IReadOnlyList<UniqueId> orderedUids;
            var cached = session.LastSearch;
            if (cached is not null &&
                string.Equals(cached.Folder, folder.FullName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(cached.Query, cleanQuery, StringComparison.Ordinal) &&
                string.Equals(cached.Filter, cleanFilter, StringComparison.Ordinal) &&
                string.Equals(cached.Scope, cleanScope, StringComparison.Ordinal) &&
                string.Equals(cached.SortOrder, cleanSort, StringComparison.Ordinal) &&
                cached.FolderCount == folder.Count &&
                DateTimeOffset.UtcNow - cached.CachedUtc < TimeSpan.FromSeconds(60))
            {
                orderedUids = cached.OrderedUids;
            }
            else
            {
                var terms = ParseSearchTerms(cleanQuery);
                bool includeBody = cleanScope == "full";
                var found = await ExecuteTextSearchSafelyAsync(folder, cleanFilter, terms, includeBody, ct).ConfigureAwait(false);
                orderedUids = ascending
                    ? found.OrderBy(u => u.Id).ToList()
                    : found.OrderByDescending(u => u.Id).ToList();
                session.LastSearch = new CachedSearchResult(
                    folder.FullName, cleanQuery, cleanFilter, cleanScope, cleanSort, folder.Count, orderedUids, DateTimeOffset.UtcNow);
            }

            return await BuildPagedSearchResponseAsync(folder, page, pageSize, cleanQuery, cleanFilter, cleanScope, orderedUids, ascending, ct).ConfigureAwait(false);
        }
        catch (Exception) when (ct.IsCancellationRequested)
        {
            throw new OperationCanceledException(ct);
        }
        finally
        {
            try
            {
                if (searchClient.IsConnected)
                {
                    await searchClient.DisconnectAsync(true, CancellationToken.None).ConfigureAwait(false);
                }
            }
            catch { }
        }
    }

    private async Task<MessageListResponseDto> BuildPagedSearchResponseAsync(
        IMailFolder folder,
        int page,
        int pageSize,
        string cleanQuery,
        string cleanFilter,
        string cleanScope,
        IReadOnlyList<UniqueId> orderedUids,
        bool ascending,
        CancellationToken ct)
    {
        int total = orderedUids.Count;
        var pageUids = orderedUids.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        if (pageUids.Count == 0)
        {
            return new MessageListResponseDto(folder.FullName, page, pageSize, total, cleanQuery, cleanFilter, [], cleanScope);
        }

        var items = await FetchUidsSafelyAsync(folder, pageUids, ct).ConfigureAwait(false);
        var list = SortSummariesByDate(
            items.Select(s => ToMessageSummary(folder.FullName, s)),
            ascending);

        return new MessageListResponseDto(folder.FullName, page, pageSize, total, cleanQuery, cleanFilter, list, cleanScope);
    }

    private async Task<IList<UniqueId>> ExecuteTextSearchSafelyAsync(
        IMailFolder folder,
        string cleanFilter,
        IReadOnlyList<string> terms,
        bool includeBody,
        CancellationToken ct)
    {
        if (terms.Count == 0)
        {
            return [];
        }

        SearchQuery filterSq = cleanFilter switch
        {
            "unread" => SearchQuery.NotSeen,
            "flagged" => SearchQuery.Flagged,
            _ => SearchQuery.All
        };

        SearchQuery? combined = null;
        foreach (string term in terms)
        {
            SearchQuery termSq = BuildSingleTermQuery(term, includeBody);
            combined = combined is null ? termSq : combined.And(termSq);
        }

        SearchQuery fullSq = ReferenceEquals(filterSq, SearchQuery.All) ? combined! : filterSq.And(combined!);

        try
        {
            return await folder.SearchAsync(fullSq, ct).ConfigureAwait(false);
        }
        catch (ImapCommandException ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Combined IMAP SEARCH rejected by server for {Folder}, falling back to per-field search.", folder.FullName);
        }

        // Fallback for strict/legacy IMAP parsers that reject nested OR or UTF-8 CHARSET:
        // Execute each field query separately and combine UIDs in memory.
        HashSet<UniqueId>? intersection = null;
        if (!ReferenceEquals(filterSq, SearchQuery.All))
        {
            var baseSet = await folder.SearchAsync(filterSq, ct).ConfigureAwait(false);
            intersection = [.. baseSet];
            if (intersection.Count == 0) return [];
        }

        foreach (string term in terms)
        {
            var termHits = new HashSet<UniqueId>();
            var fieldQueries = new List<SearchQuery>
            {
                SearchQuery.SubjectContains(term),
                SearchQuery.FromContains(term),
                SearchQuery.ToContains(term)
            };
            if (includeBody)
            {
                fieldQueries.Add(SearchQuery.BodyContains(term));
            }

            foreach (var fq in fieldQueries)
            {
                try
                {
                    var hits = await folder.SearchAsync(fq, ct).ConfigureAwait(false);
                    foreach (var u in hits) termHits.Add(u);
                }
                catch (ImapCommandException) when (!ct.IsCancellationRequested)
                {
                    // Retry with ASCII-folded term if server rejected CHARSET UTF-8
                    string ascii = FoldToAscii(term);
                    if (!string.Equals(ascii, term, StringComparison.Ordinal) && ascii.Length > 0)
                    {
                        try
                        {
                            var fallbackSq = fq switch
                            {
                                TextSearchQuery tq when tq.Term == SearchTerm.SubjectContains => SearchQuery.SubjectContains(ascii),
                                TextSearchQuery tq when tq.Term == SearchTerm.FromContains => SearchQuery.FromContains(ascii),
                                TextSearchQuery tq when tq.Term == SearchTerm.ToContains => SearchQuery.ToContains(ascii),
                                _ => SearchQuery.BodyContains(ascii)
                            };
                            var hits = await folder.SearchAsync(fallbackSq, ct).ConfigureAwait(false);
                            foreach (var u in hits) termHits.Add(u);
                        }
                        catch { }
                    }
                }
            }

            if (intersection is null)
            {
                intersection = termHits;
            }
            else
            {
                intersection.IntersectWith(termHits);
            }

            if (intersection.Count == 0)
            {
                return [];
            }
        }

        return intersection is null ? [] : intersection.ToList();
    }

    private static SearchQuery BuildSingleTermQuery(string term, bool includeBody)
    {
        SearchQuery q = SearchQuery.SubjectContains(term)
            .Or(SearchQuery.FromContains(term))
            .Or(SearchQuery.ToContains(term));
        return includeBody ? q.Or(SearchQuery.BodyContains(term)) : q;
    }

    public static IReadOnlyList<string> ParseSearchTerms(string rawQuery)
    {
        var terms = new List<string>();
        if (string.IsNullOrWhiteSpace(rawQuery)) return terms;

        var current = new StringBuilder();
        bool inQuotes = false;

        foreach (char ch in rawQuery)
        {
            if (ch == '"')
            {
                inQuotes = !inQuotes;
                continue;
            }

            if (char.IsWhiteSpace(ch) && !inQuotes)
            {
                if (current.Length > 0)
                {
                    terms.Add(current.ToString());
                    current.Clear();
                }
                continue;
            }

            current.Append(ch);
        }

        if (current.Length > 0)
        {
            terms.Add(current.ToString());
        }

        // Cap at 6 distinct terms to avoid excessive IMAP SEARCH fan-out
        return terms
            .Select(t => t.Trim())
            .Where(t => t.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(6)
            .ToList();
    }

    private static string FoldToAscii(string input)
    {
        string normalized = input.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        foreach (char c in normalized)
        {
            if (c < 128 && !char.IsControl(c))
            {
                sb.Append(c);
            }
        }
        return sb.ToString();
    }

    private async Task<List<IMessageSummary>> FetchIndexRangeSafelyAsync(
        IMailFolder folder,
        int startIndex,
        int endIndex,
        CancellationToken ct)
    {
        int expected = endIndex - startIndex + 1;
        IList<IMessageSummary> items;
        try
        {
            items = await folder.FetchAsync(startIndex, endIndex, FullSummaryItems, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Sequence FETCH with BodyStructure failed for {Folder} [{Start}..{End}], retrying without BodyStructure.", folder.FullName, startIndex, endIndex);
            items = [];
        }

        if (items.Count >= expected)
        {
            return items.ToList();
        }

        // Retry without BodyStructure (hMailServer and legacy servers can abort FETCH on malformed MIME parts)
        try
        {
            var safeItems = await folder.FetchAsync(startIndex, endIndex, SafeSummaryItems, ct).ConfigureAwait(false);
            if (safeItems.Count > items.Count)
            {
                items = safeItems;
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Sequence FETCH without BodyStructure failed for {Folder} [{Start}..{End}].", folder.FullName, startIndex, endIndex);
        }

        if (items.Count >= expected)
        {
            return items.ToList();
        }

        // Fill any individual gaps (e.g. a single corrupt/missing .eml aborted the range batch mid-stream)
        var byIndex = new Dictionary<int, IMessageSummary>(expected);
        foreach (var it in items) byIndex[it.Index] = it;

        for (int idx = startIndex; idx <= endIndex; idx++)
        {
            if (byIndex.ContainsKey(idx)) continue;
            try
            {
                var single = await folder.FetchAsync(idx, idx, SafeSummaryItems, ct).ConfigureAwait(false);
                if (single.Count > 0)
                {
                    byIndex[idx] = single[0];
                    continue;
                }
            }
            catch { }

            try
            {
                var minimal = await folder.FetchAsync(idx, idx, MessageSummaryItems.UniqueId | MessageSummaryItems.Flags | MessageSummaryItems.InternalDate | MessageSummaryItems.Size, ct).ConfigureAwait(false);
                if (minimal.Count > 0)
                {
                    byIndex[idx] = minimal[0];
                }
            }
            catch { }
        }

        return byIndex.Values.ToList();
    }

    private async Task<List<IMessageSummary>> FetchUidsSafelyAsync(
        IMailFolder folder,
        IList<UniqueId> pageUids,
        CancellationToken ct)
    {
        // Always sort UIDs strictly ascending and fetch in bounded chunks (<= 50) so MailKit emits
        // compact ranges and legacy servers (such as hMailServer) never truncate long comma-separated UID sets.
        var ascendingUids = pageUids.OrderBy(u => u.Id).Distinct().ToList();
        var byUid = new Dictionary<uint, IMessageSummary>(ascendingUids.Count);

        foreach (var chunk in ascendingUids.Chunk(50))
        {
            IList<IMessageSummary> chunkItems;
            try
            {
                chunkItems = await folder.FetchAsync(chunk, FullSummaryItems, ct).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "UID FETCH with BodyStructure failed for {Folder}, retrying safely.", folder.FullName);
                chunkItems = [];
            }

            if (chunkItems.Count < chunk.Length)
            {
                try
                {
                    var safeItems = await folder.FetchAsync(chunk, SafeSummaryItems, ct).ConfigureAwait(false);
                    if (safeItems.Count > chunkItems.Count)
                    {
                        chunkItems = safeItems;
                    }
                }
                catch { }
            }

            foreach (var it in chunkItems) byUid[it.UniqueId.Id] = it;
        }

        if (byUid.Count >= ascendingUids.Count)
        {
            return byUid.Values.ToList();
        }

        // Some IMAP servers (notably hMailServer) truncate multi-range comma-separated UID FETCH sets:
        // fetch remaining missing UIDs in contiguous UniqueIdRange batches (single range, no commas).
        var missing = ascendingUids.Where(u => !byUid.ContainsKey(u.Id)).ToList();
        int i = 0;
        while (i < missing.Count)
        {
            uint start = missing[i].Id;
            uint end = start;
            while (i + 1 < missing.Count && missing[i + 1].Id == end + 1)
            {
                i++;
                end = missing[i].Id;
            }
            i++;

            var range = new UniqueIdRange(new UniqueId(start), new UniqueId(end));
            try
            {
                var batch = await folder.FetchAsync(range, SafeSummaryItems, ct).ConfigureAwait(false);
                foreach (var it in batch) byUid[it.UniqueId.Id] = it;
            }
            catch
            {
                for (uint u = start; u <= end; u++)
                {
                    if (byUid.ContainsKey(u)) continue;
                    try
                    {
                        var single = await folder.FetchAsync([new UniqueId(u)], MessageSummaryItems.UniqueId | MessageSummaryItems.Flags | MessageSummaryItems.InternalDate | MessageSummaryItems.Size, ct).ConfigureAwait(false);
                        if (single.Count > 0) byUid[u] = single[0];
                    }
                    catch { }
                }
            }
        }

        return byUid.Values.ToList();
    }

    internal static DateTimeOffset ResolveMessageDateUtc(
        DateTimeOffset? envelopeDate,
        DateTimeOffset? internalDate,
        DateTimeOffset? utcNow = null)
    {
        DateTimeOffset now = utcNow ?? DateTimeOffset.UtcNow;
        DateTimeOffset maxPlausible = now.AddDays(2);
        static bool IsPlausible(DateTimeOffset? d, DateTimeOffset max)
            => d.HasValue && d.Value.Year >= 1980 && d.Value <= max;

        if (IsPlausible(envelopeDate, maxPlausible)) return envelopeDate!.Value.ToUniversalTime();
        if (IsPlausible(internalDate, maxPlausible)) return internalDate!.Value.ToUniversalTime();
        if (internalDate.HasValue) return internalDate.Value.ToUniversalTime();
        if (envelopeDate.HasValue) return envelopeDate.Value.ToUniversalTime();
        return DateTimeOffset.UnixEpoch;
    }

    internal static List<MessageSummaryDto> SortSummariesByDate(
        IEnumerable<MessageSummaryDto> items,
        bool ascending)
    {
        return ascending
            ? items.OrderBy(m => m.DateUtc).ThenBy(m => m.Uid).ToList()
            : items.OrderByDescending(m => m.DateUtc).ThenByDescending(m => m.Uid).ToList();
    }

    private static MessageSummaryDto ToMessageSummary(string folderFullName, IMessageSummary s)
    {
        var from = s.Envelope?.From?.Mailboxes.FirstOrDefault();
        var toNames = s.Envelope?.To?.Mailboxes.Select(m => string.IsNullOrWhiteSpace(m.Name) ? m.Address : m.Name).Take(3) ?? [];
        var flags = s.Flags ?? MessageFlags.None;
        DateTimeOffset date = ResolveMessageDateUtc(s.Envelope?.Date, s.InternalDate);

        return new MessageSummaryDto(
            Uid: s.UniqueId.Id,
            Folder: folderFullName,
            Subject: s.Envelope?.Subject ?? string.Empty,
            FromName: from?.Name ?? string.Empty,
            FromAddress: from?.Address ?? string.Empty,
            ToSummary: string.Join(", ", toNames),
            DateUtc: date,
            SizeBytes: s.Size ?? 0,
            IsSeen: flags.HasFlag(MessageFlags.Seen),
            IsFlagged: flags.HasFlag(MessageFlags.Flagged),
            IsAnswered: flags.HasFlag(MessageFlags.Answered),
            HasAttachments: HasAttachments(s.Body));
    }

    public Task<MessageDetailDto?> GetMessageDetailAsync(
        UserMailSession session,
        string folderName,
        uint uidValue,
        bool allowRemoteImages,
        bool markSeen,
        CancellationToken ct)
    {
        return ExecuteImapAsync<MessageDetailDto?>(session, async (client, token) =>
        {
            var folder = await GetFolderSafeAsync(client, folderName, token).ConfigureAwait(false);
            await EnsureFolderOpenAsync(client, folder, markSeen ? FolderAccess.ReadWrite : FolderAccess.ReadOnly, token).ConfigureAwait(false);

            var uid = new UniqueId(uidValue);
            var summaries = await folder.FetchAsync([uid], MessageSummaryItems.UniqueId | MessageSummaryItems.Flags | MessageSummaryItems.Size, token).ConfigureAwait(false);
            if (summaries.Count == 0) return null;

            var summary = summaries[0];
            var flags = summary.Flags ?? MessageFlags.None;

            using var msg = await folder.GetMessageAsync(uid, token).ConfigureAwait(false);

            if (markSeen && !flags.HasFlag(MessageFlags.Seen))
            {
                await folder.AddFlagsAsync(uid, MessageFlags.Seen, silent: true, token).ConfigureAwait(false);
                flags |= MessageFlags.Seen;
            }

            var (safeHtml, plainText, hasRemoteImages, attachments) = ExtractMessageContent(msg, sanitizer, allowRemoteImages);

            var from = msg.From.Mailboxes.FirstOrDefault();
            var to = msg.To.Mailboxes.Select(m => new AddressDto(m.Name ?? string.Empty, m.Address ?? string.Empty)).ToList();
            var cc = msg.Cc.Mailboxes.Select(m => new AddressDto(m.Name ?? string.Empty, m.Address ?? string.Empty)).ToList();
            var replyTo = msg.ReplyTo.Mailboxes.Select(m => new AddressDto(m.Name ?? string.Empty, m.Address ?? string.Empty)).ToList();

            var keyHeaders = BuildKeyHeaders(msg);

            return new MessageDetailDto(
                Uid: uidValue,
                Folder: folder.FullName,
                MessageId: msg.MessageId ?? string.Empty,
                Subject: msg.Subject ?? string.Empty,
                FromName: from?.Name ?? string.Empty,
                FromAddress: from?.Address ?? string.Empty,
                To: to,
                Cc: cc,
                ReplyTo: replyTo,
                DateUtc: msg.Date.ToUniversalTime(),
                SizeBytes: summary.Size ?? 0,
                IsSeen: flags.HasFlag(MessageFlags.Seen),
                IsFlagged: flags.HasFlag(MessageFlags.Flagged),
                IsAnswered: flags.HasFlag(MessageFlags.Answered),
                HtmlBody: safeHtml,
                TextBody: plainText,
                HasRemoteImages: hasRemoteImages,
                RemoteImagesLoaded: allowRemoteImages,
                Attachments: attachments,
                KeyHeaders: keyHeaders);
        }, ct);
    }

    public Task<(byte[] Data, string FileName, string ContentType)?> DownloadAttachmentAsync(
        UserMailSession session,
        string folderName,
        uint uidValue,
        int index,
        CancellationToken ct)
    {
        return ExecuteImapAsync<(byte[] Data, string FileName, string ContentType)?>(session, async (client, token) =>
        {
            var folder = await GetFolderSafeAsync(client, folderName, token).ConfigureAwait(false);
            await EnsureFolderOpenAsync(client, folder, FolderAccess.ReadOnly, token).ConfigureAwait(false);

            using var msg = await folder.GetMessageAsync(new UniqueId(uidValue), token).ConfigureAwait(false);
            var list = GetDownloadableAttachments(msg);
            if (index < 0 || index >= list.Count) return null;

            var entity = list[index];
            string fileName = SafeAttachmentFileName(entity, index);
            string contentType = SafeDownloadContentType(entity.ContentType.MimeType, fileName);

            using var bounded = new BoundedMemoryStream(MaxDownloadBytes);
            try
            {
                if (entity is MimePart part && part.Content is not null)
                {
                    await part.Content.DecodeToAsync(bounded, token).ConfigureAwait(false);
                }
                else if (entity is MessagePart rfc822 && rfc822.Message is not null)
                {
                    await rfc822.Message.WriteToAsync(bounded, token).ConfigureAwait(false);
                }
            }
            catch (InvalidOperationException)
            {
                throw new InvalidOperationException("Attachment exceeds maximum download size limit (50 MB).");
            }

            return (bounded.ToArray(), fileName, contentType);
        }, ct);
    }

    public Task<(byte[] ZipBytes, string ZipFileName)?> DownloadAllAttachmentsZipAsync(
        UserMailSession session,
        string folderName,
        uint uidValue,
        CancellationToken ct)
    {
        return ExecuteImapAsync<(byte[] ZipBytes, string ZipFileName)?>(session, async (client, token) =>
        {
            var folder = await GetFolderSafeAsync(client, folderName, token).ConfigureAwait(false);
            await EnsureFolderOpenAsync(client, folder, FolderAccess.ReadOnly, token).ConfigureAwait(false);

            using var msg = await folder.GetMessageAsync(new UniqueId(uidValue), token).ConfigureAwait(false);
            byte[]? zipBytes = await BuildAttachmentsZipAsync(msg, token).ConfigureAwait(false);
            return zipBytes is null ? null : (zipBytes, $"attachments-{uidValue}.zip");
        }, ct);
    }

    internal static async Task<byte[]?> BuildAttachmentsZipAsync(
        MimeMessage msg,
        CancellationToken ct,
        long maxBytes = MaxDownloadBytes)
    {
        var list = GetDownloadableAttachments(msg);
        if (list.Count == 0) return null;

        using var zipMs = new BoundedMemoryStream(maxBytes);
        try
        {
            using var zip = new ZipArchive(zipMs, ZipArchiveMode.Create, leaveOpen: true);
            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < list.Count; i++)
            {
                var entity = list[i];
                string baseName = SafeAttachmentFileName(entity, i);
                string entryName = baseName;
                int suffix = 1;
                while (!usedNames.Add(entryName))
                {
                    string stem = Path.GetFileNameWithoutExtension(baseName);
                    string ext = Path.GetExtension(baseName);
                    entryName = $"{stem}_{suffix++}{ext}";
                }

                var entry = zip.CreateEntry(entryName, CompressionLevel.Fastest);
                await using var es = entry.Open();
                if (entity is MimePart part && part.Content is not null)
                {
                    await part.Content.DecodeToAsync(es, ct).ConfigureAwait(false);
                }
                else if (entity is MessagePart rfc822 && rfc822.Message is not null)
                {
                    await rfc822.Message.WriteToAsync(es, ct).ConfigureAwait(false);
                }
            }
        }
        catch (InvalidOperationException)
        {
            throw new InvalidOperationException("ZIP archive exceeds maximum download size limit (50 MB).");
        }

        return zipMs.ToArray();
    }

    public Task<(byte[] EmlBytes, string FileName)?> DownloadRawEmlAsync(
        UserMailSession session,
        string folderName,
        uint uidValue,
        CancellationToken ct)
    {
        return ExecuteImapAsync<(byte[] EmlBytes, string FileName)?>(session, async (client, token) =>
        {
            var folder = await GetFolderSafeAsync(client, folderName, token).ConfigureAwait(false);
            await EnsureFolderOpenAsync(client, folder, FolderAccess.ReadOnly, token).ConfigureAwait(false);

            using var msg = await folder.GetMessageAsync(new UniqueId(uidValue), token).ConfigureAwait(false);
            byte[] emlBytes = await SerializeRawEmlAsync(msg, token).ConfigureAwait(false);
            return (emlBytes, $"message-{uidValue}.eml");
        }, ct);
    }

    internal static async Task<byte[]> SerializeRawEmlAsync(
        MimeMessage msg,
        CancellationToken ct,
        long maxBytes = MaxDownloadBytes)
    {
        using var bounded = new BoundedMemoryStream(maxBytes);
        try
        {
            await msg.WriteToAsync(bounded, ct).ConfigureAwait(false);
        }
        catch (InvalidOperationException)
        {
            throw new InvalidOperationException("Message exceeds maximum .eml download size limit (50 MB).");
        }
        return bounded.ToArray();
    }

    public Task SetFlagsAsync(UserMailSession session, BulkFlagsDto req, CancellationToken ct)
    {
        session.LastSearch = null;
        return ExecuteImapAsync(session, async (client, token) =>
        {
            var ranges = GroupContiguousUidRanges(req.Uids);
            if (ranges.Count == 0) return true;
            var folder = await GetFolderSafeAsync(client, req.Folder, token).ConfigureAwait(false);
            await folder.OpenAsync(FolderAccess.ReadWrite, token).ConfigureAwait(false);

            foreach (var r in ranges)
            {
                if (req.Seen.HasValue)
                {
                    await ApplyFlagRangeAsync(folder, r, MessageFlags.Seen, add: req.Seen.Value, silent: true, token).ConfigureAwait(false);
                }

                if (req.Flagged.HasValue)
                {
                    await ApplyFlagRangeAsync(folder, r, MessageFlags.Flagged, add: req.Flagged.Value, silent: true, token).ConfigureAwait(false);
                }
            }

            return true;
        }, ct);
    }

    public Task MoveMessagesAsync(UserMailSession session, MoveMessagesDto req, CancellationToken ct)
    {
        session.LastSearch = null;
        session.InvalidateFolderOrder(req.Folder);
        session.InvalidateFolderOrder(req.TargetFolder);
        return ExecuteImapAsync(session, async (client, token) =>
        {
            var sortedUids = NormalizeSortedUids(req.Uids);
            if (sortedUids.Count == 0) return true;
            var src = await GetFolderSafeAsync(client, req.Folder, token).ConfigureAwait(false);
            var dst = await GetFolderSafeAsync(client, req.TargetFolder, token).ConfigureAwait(false);
            if (src.FullName.Equals(dst.FullName, StringComparison.OrdinalIgnoreCase)) return true;

            await src.OpenAsync(FolderAccess.ReadWrite, token).ConfigureAwait(false);
            await MoveOrCopyDeleteAsync(client, src, dst, sortedUids, token).ConfigureAwait(false);
            return true;
        }, ct);
    }

    public Task DeleteMessagesAsync(UserMailSession session, BulkDeleteDto req, CancellationToken ct)
    {
        session.LastSearch = null;
        session.InvalidateFolderOrder();
        return ExecuteImapAsync(session, async (client, token) =>
        {
            var sortedUids = NormalizeSortedUids(req.Uids);
            if (sortedUids.Count == 0) return true;
            var src = await GetFolderSafeAsync(client, req.Folder, token).ConfigureAwait(false);

            bool alreadyTrash = DetectFolderRole(src) == "trash" ||
                (!string.IsNullOrWhiteSpace(req.TrashFolder) && src.FullName.Equals(req.TrashFolder.Trim(), StringComparison.OrdinalIgnoreCase));

            IMailFolder? trash = null;
            if (!req.Permanent && !alreadyTrash)
            {
                if (!string.IsNullOrWhiteSpace(req.TrashFolder))
                {
                    try { trash = await GetFolderSafeAsync(client, req.TrashFolder.Trim(), token).ConfigureAwait(false); } catch { }
                }
                trash ??= await FindOrCreateSpecialFolderAsync(client, "trash", "Trash", token).ConfigureAwait(false);
                if (src.FullName.Equals(trash.FullName, StringComparison.OrdinalIgnoreCase))
                {
                    alreadyTrash = true;
                }
            }

            // Always SELECT source folder ReadWrite AFTER resolving target folder so no LIST/CREATE
            // can interfere with the selected folder state before COPY/STORE/EXPUNGE.
            await src.OpenAsync(FolderAccess.ReadWrite, token).ConfigureAwait(false);

            if (req.Permanent || alreadyTrash)
            {
                await PermanentDeleteAsync(client, src, sortedUids, token).ConfigureAwait(false);
            }
            else
            {
                await MoveOrCopyDeleteAsync(client, src, trash!, sortedUids, token).ConfigureAwait(false);
            }

            return true;
        }, ct);
    }

    public Task SetFolderSubscriptionAsync(UserMailSession session, FolderSubscriptionDto req, CancellationToken ct)
    {
        session.Subscriptions = null;
        return ExecuteImapAsync(session, async (client, token) =>
        {
            var folder = await GetFolderSafeAsync(client, req.FullName, token).ConfigureAwait(false);
            if (!req.Subscribed && DetectFolderRole(folder) == "inbox")
            {
                throw new InvalidOperationException("INBOX cannot be unsubscribed.");
            }
            if (req.Subscribed)
            {
                await folder.SubscribeAsync(token).ConfigureAwait(false);
            }
            else
            {
                await folder.UnsubscribeAsync(token).ConfigureAwait(false);
            }
            return true;
        }, ct);
    }

    public Task CreateFolderAsync(UserMailSession session, FolderCreateDto req, CancellationToken ct)
    {
        session.Subscriptions = null;
        string name = (req.Name ?? string.Empty).Trim();
        if (name.Length == 0 || name.Length > 100 || name.Contains('/') || name.Contains('\\'))
        {
            throw new ArgumentException("Invalid folder name.");
        }

        return ExecuteImapAsync(session, async (client, token) =>
        {
            IMailFolder parent;
            if (!string.IsNullOrWhiteSpace(req.ParentFolder))
            {
                parent = await GetFolderSafeAsync(client, req.ParentFolder, token).ConfigureAwait(false);
            }
            else
            {
                var ns = client.PersonalNamespaces.FirstOrDefault() ?? new FolderNamespace('/', string.Empty);
                parent = client.GetFolder(ns);
            }

            var created = await parent.CreateAsync(name, isMessageFolder: true, token).ConfigureAwait(false);
            if (created is not null)
            {
                try { await created.SubscribeAsync(token).ConfigureAwait(false); } catch { }
            }
            return true;
        }, ct);
    }

    public Task RenameFolderAsync(UserMailSession session, FolderRenameDto req, CancellationToken ct)
    {
        session.Subscriptions = null;
        string newName = (req.NewName ?? string.Empty).Trim();
        if (newName.Length == 0 || newName.Length > 100 || newName.Contains('/') || newName.Contains('\\'))
        {
            throw new ArgumentException("Invalid new folder name.");
        }

        return ExecuteImapAsync(session, async (client, token) =>
        {
            var folder = await GetFolderSafeAsync(client, req.FullName, token).ConfigureAwait(false);
            if (DetectFolderRole(folder) == "inbox")
            {
                throw new InvalidOperationException("INBOX cannot be renamed.");
            }
            var parent = folder.ParentFolder ?? client.GetFolder(client.PersonalNamespaces.FirstOrDefault() ?? new FolderNamespace('/', string.Empty));
            await folder.RenameAsync(parent, newName, token).ConfigureAwait(false);
            return true;
        }, ct);
    }

    public Task DeleteFolderAsync(UserMailSession session, string fullName, CancellationToken ct)
    {
        session.Subscriptions = null;
        return ExecuteImapAsync(session, async (client, token) =>
        {
            var folder = await GetFolderSafeAsync(client, fullName, token).ConfigureAwait(false);
            if (DetectFolderRole(folder) is "inbox" or "sent" or "drafts" or "trash")
            {
                throw new InvalidOperationException("System folders cannot be deleted.");
            }
            await folder.DeleteAsync(token).ConfigureAwait(false);
            return true;
        }, ct);
    }

    public Task EmptyFolderAsync(UserMailSession session, string fullName, CancellationToken ct)
    {
        session.LastSearch = null;
        session.InvalidateFolderOrder(fullName);
        return ExecuteImapAsync(session, async (client, token) =>
        {
            var folder = await GetFolderSafeAsync(client, fullName, token).ConfigureAwait(false);
            string role = DetectFolderRole(folder);
            if (role is not ("trash" or "junk"))
            {
                throw new InvalidOperationException("Only Trash or Junk folders can be emptied in one click.");
            }

            await folder.OpenAsync(FolderAccess.ReadWrite, token).ConfigureAwait(false);
            var allUids = await folder.SearchAsync(SearchQuery.All, token).ConfigureAwait(false);
            if (allUids.Count > 0)
            {
                await folder.AddFlagsAsync(allUids, MessageFlags.Deleted, silent: true, token).ConfigureAwait(false);
                await folder.ExpungeAsync(token).ConfigureAwait(false);
            }
            return true;
        }, ct);
    }

    public static IReadOnlyList<int> ParseAttachmentIndices(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return [];
        var result = new List<int>();
        var seen = new HashSet<int>();
        foreach (string part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (int.TryParse(part, out int idx) && idx >= 0 && idx < 1000 && seen.Add(idx))
            {
                result.Add(idx);
                if (result.Count >= 100) break;
            }
        }
        return result;
    }

    public async Task<List<(string FileName, string ContentType, byte[] Content)>> ExtractSourceAttachmentsAsync(
        UserMailSession session,
        string folderName,
        uint uid,
        IReadOnlyList<int> indices,
        long maxRemainingBytes,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(folderName) || indices.Count == 0)
        {
            return [];
        }

        return await ExecuteImapAsync(session, async (client, token) =>
        {
            var folder = await GetFolderSafeAsync(client, folderName.Trim(), token).ConfigureAwait(false);
            await EnsureFolderOpenAsync(client, folder, FolderAccess.ReadOnly, token).ConfigureAwait(false);
            var msg = await folder.GetMessageAsync(new UniqueId(uid), token).ConfigureAwait(false);
            if (msg is null) return [];

            var downloadable = GetDownloadableAttachments(msg);
            var extracted = new List<(string FileName, string ContentType, byte[] Content)>(indices.Count);
            long usedBytes = 0;

            foreach (int idx in indices)
            {
                if (idx < 0 || idx >= downloadable.Count) continue;

                var entity = downloadable[idx];
                long remaining = maxRemainingBytes - usedBytes;
                if (remaining <= 0)
                {
                    throw new InvalidOperationException("Total attachments exceed the configured size limit.");
                }

                using var ms = new BoundedMemoryStream(remaining);
                string fileName = SafeAttachmentFileName(entity, idx);
                string contentType;

                if (entity is MimePart part && part.Content is not null)
                {
                    await part.Content.DecodeToAsync(ms, token).ConfigureAwait(false);
                    contentType = string.IsNullOrWhiteSpace(part.ContentType?.MimeType)
                        ? "application/octet-stream"
                        : part.ContentType.MimeType;
                }
                else if (entity is MessagePart rfc822 && rfc822.Message is not null)
                {
                    await rfc822.Message.WriteToAsync(ms, token).ConfigureAwait(false);
                    contentType = "message/rfc822";
                }
                else
                {
                    continue;
                }

                usedBytes += ms.Length;
                extracted.Add((fileName, contentType, ms.ToArray()));
            }

            return extracted;
        }, ct).ConfigureAwait(false);
    }

    public async Task<SendResultDto> SendOrSaveDraftAsync(
        UserMailSession session,
        string toRaw,
        string? ccRaw,
        string? bccRaw,
        string subject,
        string htmlBody,
        string? textBody,
        string? displayName,
        string? inReplyTo,
        string? replyFolder,
        uint? replyUid,
        uint? draftUid,
        bool isDraft,
        IReadOnlyList<(string FileName, string ContentType, byte[] Content)> attachments,
        CancellationToken ct,
        string? preferredSentFolder = null,
        string? preferredDraftsFolder = null)
    {
        var message = new MimeMessage();
        string safeDisplayName = SanitizeHeaderScalar(displayName, 128);
        message.From.Add(new MailboxAddress(safeDisplayName, session.Email));

        if (!string.IsNullOrWhiteSpace(toRaw))
        {
            if (!InternetAddressList.TryParse(toRaw, out var toList) || toList.Count == 0)
            {
                if (!isDraft) throw new ArgumentException("Please enter at least one valid recipient in 'To'.");
            }
            else
            {
                message.To.AddRange(toList);
            }
        }
        else if (!isDraft)
        {
            throw new ArgumentException("Please enter at least one recipient in 'To'.");
        }

        if (!string.IsNullOrWhiteSpace(ccRaw) && InternetAddressList.TryParse(ccRaw, out var ccList))
        {
            message.Cc.AddRange(ccList);
        }

        if (!string.IsNullOrWhiteSpace(bccRaw) && InternetAddressList.TryParse(bccRaw, out var bccList))
        {
            message.Bcc.AddRange(bccList);
        }

        int totalRecipients = message.To.Mailboxes.Count() + message.Cc.Mailboxes.Count() + message.Bcc.Mailboxes.Count();
        if (totalRecipients > MaxRecipientsPerMessage)
        {
            throw new ArgumentException($"Maximum {MaxRecipientsPerMessage} recipients per message allowed.");
        }

        message.Subject = SanitizeHeaderScalar(subject, 998);
        message.Date = DateTimeOffset.UtcNow;
        if (!string.IsNullOrWhiteSpace(inReplyTo))
        {
            string safeReplyToId = SanitizeHeaderScalar(inReplyTo, 512);
            if (safeReplyToId.Length > 0)
            {
                message.InReplyTo = safeReplyToId;
                message.References.Add(safeReplyToId);
            }
        }

        string? safeOutboundHtml = null;
        if (!string.IsNullOrWhiteSpace(htmlBody))
        {
            var (cleaned, _) = sanitizer.Sanitize(htmlBody, cidDataUris: null, allowRemoteImages: true);
            safeOutboundHtml = string.IsNullOrWhiteSpace(cleaned) ? null : cleaned;
        }

        var builder = new BodyBuilder
        {
            HtmlBody = safeOutboundHtml,
            TextBody = !string.IsNullOrWhiteSpace(textBody) ? textBody : StripHtmlToPlainText(safeOutboundHtml)
        };

        foreach (var (fileName, contentType, content) in attachments)
        {
            ContentType ctObj = ContentType.TryParse(contentType, out var parsed) ? parsed : new ContentType("application", "octet-stream");
            builder.Attachments.Add(fileName, content, ctObj);
        }

        message.Body = builder.ToMessageBody();

        if (isDraft)
        {
            (uint? savedUid, string savedFolder) = await ExecuteImapAsync(session, async (client, token) =>
            {
                IMailFolder? drafts = null;
                if (!string.IsNullOrWhiteSpace(preferredDraftsFolder))
                {
                    try { drafts = await GetFolderSafeAsync(client, preferredDraftsFolder.Trim(), token).ConfigureAwait(false); } catch { }
                }
                drafts ??= await FindOrCreateSpecialFolderAsync(client, "drafts", "Drafts", token).ConfigureAwait(false);
                await drafts.OpenAsync(FolderAccess.ReadWrite, token).ConfigureAwait(false);
                var appended = await drafts.AppendAsync(message, MessageFlags.Draft | MessageFlags.Seen, token).ConfigureAwait(false);

                uint? newUid = appended?.Id;
                if (!newUid.HasValue && !string.IsNullOrWhiteSpace(message.MessageId))
                {
                    try
                    {
                        var found = await drafts.SearchAsync(SearchQuery.HeaderContains("Message-Id", message.MessageId), token).ConfigureAwait(false);
                        if (found.Count > 0) newUid = found[^1].Id;
                    }
                    catch { }
                }

                if (draftUid.HasValue && (!newUid.HasValue || draftUid.Value != newUid.Value))
                {
                    try
                    {
                        var oldUid = new UniqueId(draftUid.Value);
                        await drafts.AddFlagsAsync(oldUid, MessageFlags.Deleted, silent: true, token).ConfigureAwait(false);
                        await ExpungeUidsAsync(client, drafts, [oldUid], token).ConfigureAwait(false);
                    }
                    catch { }
                }

                return (newUid, drafts.FullName);
            }, ct).ConfigureAwait(false);

            session.InvalidateFolderOrder(savedFolder);
            return new SendResultDto(true, SavedAsDraft: true, SavedUid: savedUid, SavedFolder: savedFolder);
        }

        // Send via SMTP (TLS 1.2 / 1.3 only; pinned validated IP for custom hosts)
        string smtpPassword = session.Password;
        if (session.IsDisposed || string.IsNullOrEmpty(smtpPassword))
        {
            throw new AuthenticationException("Session expired.");
        }

        using (var smtp = new SmtpClient
        {
            Timeout = 30_000,
            SslProtocols = System.Security.Authentication.SslProtocols.Tls12 | System.Security.Authentication.SslProtocols.Tls13,
            ServerCertificateValidationCallback = (_, cert, chain, errors) =>
                ValidateServerCertificate(session.Server, cert, chain, errors)
        })
        {
            Socket? pinnedSmtpSocket = null;
            try
            {
                if (session.Server.PinnedSmtpAddresses is { Count: > 0 } pinnedSmtpAddrs)
                {
                    pinnedSmtpSocket = await ConnectPinnedSocketAsync(pinnedSmtpAddrs, session.Server.SmtpPort, 30_000, ct).ConfigureAwait(false);
                    await smtp.ConnectAsync(pinnedSmtpSocket, session.Server.SmtpHost, session.Server.SmtpPort, session.Server.SmtpSecurity, ct).ConfigureAwait(false);
                    pinnedSmtpSocket = null;
                }
                else
                {
                    await smtp.ConnectAsync(session.Server.SmtpHost, session.Server.SmtpPort, session.Server.SmtpSecurity, ct).ConfigureAwait(false);
                }
            }
            catch
            {
                try { pinnedSmtpSocket?.Dispose(); } catch { }
                throw;
            }

            if (smtp.Capabilities.Contains(SmtpCapability.Authentication))
            {
                await smtp.AuthenticateAsync(session.Email, smtpPassword, ct).ConfigureAwait(false);
            }
            await smtp.SendAsync(message, ct).ConfigureAwait(false);
            await smtp.DisconnectAsync(true, ct).ConfigureAwait(false);
        }

        // Append copy to Sent, mark replied message Answered, and remove draft if sent from Drafts
        string? warning = null;
        try
        {
            await ExecuteImapAsync(session, async (client, token) =>
            {
                IMailFolder? sent = null;
                if (!string.IsNullOrWhiteSpace(preferredSentFolder))
                {
                    try { sent = await GetFolderSafeAsync(client, preferredSentFolder.Trim(), token).ConfigureAwait(false); } catch { }
                }
                sent ??= await FindOrCreateSpecialFolderAsync(client, "sent", "Sent", token).ConfigureAwait(false);
                await sent.AppendAsync(message, MessageFlags.Seen, token).ConfigureAwait(false);

                if (!string.IsNullOrWhiteSpace(replyFolder) && replyUid.HasValue)
                {
                    try
                    {
                        var rf = await GetFolderSafeAsync(client, replyFolder, token).ConfigureAwait(false);
                        await rf.OpenAsync(FolderAccess.ReadWrite, token).ConfigureAwait(false);
                        await rf.AddFlagsAsync(new UniqueId(replyUid.Value), MessageFlags.Answered, silent: true, token).ConfigureAwait(false);
                    }
                    catch { }
                }

                if (draftUid.HasValue)
                {
                    try
                    {
                        IMailFolder? drafts = null;
                        if (!string.IsNullOrWhiteSpace(preferredDraftsFolder))
                        {
                            try { drafts = await GetFolderSafeAsync(client, preferredDraftsFolder.Trim(), token).ConfigureAwait(false); } catch { }
                        }
                        drafts ??= await FindOrCreateSpecialFolderAsync(client, "drafts", "Drafts", token).ConfigureAwait(false);
                        await drafts.OpenAsync(FolderAccess.ReadWrite, token).ConfigureAwait(false);
                        var oldUid = new UniqueId(draftUid.Value);
                        await drafts.AddFlagsAsync(oldUid, MessageFlags.Deleted, silent: true, token).ConfigureAwait(false);
                        await ExpungeUidsAsync(client, drafts, [oldUid], token).ConfigureAwait(false);
                    }
                    catch { }
                }

                return true;
            }, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Appending sent copy failed for {Email}.", session.Email);
            warning = "Message sent, but saving a copy to the Sent folder failed.";
        }

        session.InvalidateFolderOrder();
        return new SendResultDto(true, SavedAsDraft: false, SavedUid: null, Warning: warning);
    }

    internal static bool ValidateServerCertificate(
        MailServerTarget target,
        X509Certificate? cert,
        X509Chain? chain,
        SslPolicyErrors errors)
    {
        if (target.AllowUntrustedTlsCert) return true;
        if (errors == SslPolicyErrors.None) return true;

        // When connecting via LAN IP (e.g. 10.0.0.10) to a server with a valid CA cert for a domain name
        // (e.g. TlsServerName = "mail.example.com"), accept ONLY if the chain itself is valid and hostname matches TlsServerName.
        if (errors == SslPolicyErrors.RemoteCertificateNameMismatch &&
            !string.IsNullOrWhiteSpace(target.TlsServerName) &&
            cert is not null)
        {
            X509Certificate2? owned = null;
            try
            {
                var x509 = cert as X509Certificate2;
                if (x509 is null)
                {
                    owned = X509CertificateLoader.LoadCertificate(cert.GetRawCertData());
                    x509 = owned;
                }
                return x509.MatchesHostname(target.TlsServerName, allowWildcards: true, allowCommonName: true);
            }
            finally
            {
                owned?.Dispose();
            }
        }

        return false;
    }

    private static async Task EnsureFolderOpenAsync(ImapClient client, IMailFolder folder, FolderAccess requiredAccess, CancellationToken ct)
    {
        if (folder.IsOpen && (requiredAccess == FolderAccess.ReadOnly || folder.Access == FolderAccess.ReadWrite))
        {
            // Lightweight NOOP refreshes EXISTS/EXPUNGE counts in ~1 ms without re-EXAMINE on 75k-message folders
            await client.NoOpAsync(ct).ConfigureAwait(false);
            return;
        }
        await folder.OpenAsync(requiredAccess, ct).ConfigureAwait(false);
    }

    private static async Task<IMailFolder> GetFolderSafeAsync(ImapClient client, string folderName, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(folderName) || folderName.Equals("INBOX", StringComparison.OrdinalIgnoreCase))
        {
            return client.Inbox;
        }
        return await client.GetFolderAsync(folderName, ct).ConfigureAwait(false);
    }

    private static async Task<IMailFolder> FindOrCreateSpecialFolderAsync(
        ImapClient client,
        string role,
        string defaultName,
        CancellationToken ct)
    {
        SpecialFolder? sf = role switch
        {
            "sent" => SpecialFolder.Sent,
            "drafts" => SpecialFolder.Drafts,
            "trash" => SpecialFolder.Trash,
            "junk" => SpecialFolder.Junk,
            _ => null
        };

        if (sf.HasValue)
        {
            try
            {
                var special = client.GetFolder(sf.Value);
                if (special is not null) return special;
            }
            catch { }
        }

        var ns = client.PersonalNamespaces.FirstOrDefault() ?? new FolderNamespace('/', string.Empty);
        var root = client.GetFolder(ns);
        var subs = await root.GetSubfoldersAsync(subscribedOnly: false, ct).ConfigureAwait(false);
        var match = subs.FirstOrDefault(f => DetectFolderRole(f) == role);
        if (match is not null) return match;

        var created = await root.CreateAsync(defaultName, isMessageFolder: true, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Could not create folder '{defaultName}'.");
        try { await created.SubscribeAsync(ct).ConfigureAwait(false); } catch { }
        return created;
    }

    internal static List<UniqueId> NormalizeSortedUids(IEnumerable<uint> rawUids, int maxTotal = MaxBulkUids)
        => rawUids
            .Where(u => u > 0)
            .Distinct()
            .Take(maxTotal)
            .OrderBy(u => u)
            .Select(u => new UniqueId(u))
            .ToList();

    internal static List<UniqueIdRange> GroupContiguousUidRanges(IEnumerable<uint> rawUids, int maxTotal = MaxBulkUids, int maxBatch = ImapUidBatchSize)
    {
        var sorted = NormalizeSortedUids(rawUids, maxTotal);
        return GroupContiguousUidRanges(sorted, maxBatch);
    }

    internal static List<UniqueIdRange> GroupContiguousUidRanges(IReadOnlyList<UniqueId> sortedUids, int maxBatch = ImapUidBatchSize)
    {
        var ranges = new List<UniqueIdRange>();
        int i = 0;
        while (i < sortedUids.Count)
        {
            uint start = sortedUids[i].Id;
            uint end = start;
            while (i + 1 < sortedUids.Count && sortedUids[i + 1].Id == end + 1 && (end - start + 1) < (uint)maxBatch)
            {
                i++;
                end = sortedUids[i].Id;
            }
            i++;
            ranges.Add(new UniqueIdRange(new UniqueId(start), new UniqueId(end)));
        }
        return ranges;
    }

    private static Task ApplyFlagRangeAsync(IMailFolder folder, UniqueIdRange range, MessageFlags flags, bool add, bool silent, CancellationToken ct)
    {
        if (range.Start == range.End)
        {
            return add
                ? folder.AddFlagsAsync(range.Start, flags, silent, ct)
                : folder.RemoveFlagsAsync(range.Start, flags, silent, ct);
        }
        return add
            ? folder.AddFlagsAsync(range, flags, silent, ct)
            : folder.RemoveFlagsAsync(range, flags, silent, ct);
    }

    private async Task PermanentDeleteAsync(
        ImapClient client,
        IMailFolder src,
        IReadOnlyList<UniqueId> sortedUids,
        CancellationToken ct)
    {
        if (sortedUids.Count == 0) return;
        int prevTimeout = client.Timeout;
        if (sortedUids.Count > 10 && prevTimeout < 120_000) client.Timeout = 120_000;

        try
        {
            int countBefore = src.Count;
            var ranges = GroupContiguousUidRanges(sortedUids);
            foreach (var r in ranges)
            {
                await ApplyFlagRangeAsync(src, r, MessageFlags.Deleted, add: true, silent: true, ct).ConfigureAwait(false);
            }
            await ExpungeRangesAsync(client, src, ranges, ct).ConfigureAwait(false);

            // Verify the server actually expunged; legacy IMAP servers (e.g. hMailServer) can silently
            // ignore multi-UID STORE ranges while returning OK. Fall back to strict single-UID commands.
            if (countBefore > 0 && src.Count >= countBefore)
            {
                logger.LogWarning("Range permanent delete in {Folder} left count unchanged ({Count}); retrying per-UID.", src.FullName, src.Count);
                foreach (var uid in sortedUids)
                {
                    await src.AddFlagsAsync(uid, MessageFlags.Deleted, silent: false, ct).ConfigureAwait(false);
                }
                await ExpungeRangesAsync(client, src, sortedUids.Select(u => new UniqueIdRange(u, u)).ToList(), ct).ConfigureAwait(false);
            }
        }
        finally
        {
            if (client.Timeout != prevTimeout)
            {
                try { client.Timeout = prevTimeout; } catch { }
            }
        }
    }

    private async Task MoveOrCopyDeleteAsync(
        ImapClient client,
        IMailFolder src,
        IMailFolder dst,
        IReadOnlyList<UniqueId> sortedUids,
        CancellationToken ct)
    {
        if (sortedUids.Count == 0) return;
        int prevTimeout = client.Timeout;
        if (sortedUids.Count > 10 && prevTimeout < 120_000)
        {
            client.Timeout = 120_000;
        }

        try
        {
            int countBefore = src.Count;
            var ranges = GroupContiguousUidRanges(sortedUids);

            if (client.Capabilities.Contains(ImapCapability.Move))
            {
                foreach (var r in ranges)
                {
                    if (r.Start == r.End)
                    {
                        await src.MoveToAsync(r.Start, dst, ct).ConfigureAwait(false);
                    }
                    else
                    {
                        await src.MoveToAsync(r, dst, ct).ConfigureAwait(false);
                    }
                }
                return;
            }

            // Servers without MOVE (e.g. hMailServer): send strictly ascending contiguous single-range
            // UID COPY + UID STORE (zero commas, zero backwards ranges), then EXPUNGE.
            int dstCountBefore = -1;
            try
            {
                await dst.StatusAsync(StatusItems.Count, ct).ConfigureAwait(false);
                dstCountBefore = dst.Count;
            }
            catch { }

            foreach (var r in ranges)
            {
                if (r.Start == r.End)
                {
                    await src.CopyToAsync(r.Start, dst, ct).ConfigureAwait(false);
                    await src.AddFlagsAsync(r.Start, MessageFlags.Deleted, silent: false, ct).ConfigureAwait(false);
                }
                else
                {
                    await src.CopyToAsync(r, dst, ct).ConfigureAwait(false);
                    await src.AddFlagsAsync(r, MessageFlags.Deleted, silent: false, ct).ConfigureAwait(false);
                }
            }
            await ExpungeRangesAsync(client, src, ranges, ct).ConfigureAwait(false);

            // Self-verify: if src.Count did not drop on a legacy IMAP server, check whether dst already
            // received the copies (avoiding duplicates) and retry strictly one UID at a time.
            if (countBefore > 0 && src.Count >= countBefore)
            {
                bool alreadyCopied = false;
                if (dstCountBefore >= 0)
                {
                    try
                    {
                        await dst.StatusAsync(StatusItems.Count, ct).ConfigureAwait(false);
                        alreadyCopied = dst.Count >= dstCountBefore + sortedUids.Count;
                    }
                    catch { }
                }

                logger.LogWarning("Range copy/delete from {Src} to {Dst} left count unchanged ({Count}, alreadyCopied={Copied}); retrying per-UID.", src.FullName, dst.FullName, src.Count, alreadyCopied);
                foreach (var uid in sortedUids)
                {
                    if (!alreadyCopied)
                    {
                        await src.CopyToAsync(uid, dst, ct).ConfigureAwait(false);
                    }
                    await src.AddFlagsAsync(uid, MessageFlags.Deleted, silent: false, ct).ConfigureAwait(false);
                }
                await ExpungeRangesAsync(client, src, sortedUids.Select(u => new UniqueIdRange(u, u)).ToList(), ct).ConfigureAwait(false);
            }
        }
        finally
        {
            if (client.Timeout != prevTimeout)
            {
                try { client.Timeout = prevTimeout; } catch { }
            }
        }
    }

    private static async Task ExpungeRangesAsync(ImapClient client, IMailFolder folder, IReadOnlyList<UniqueIdRange> ranges, CancellationToken ct)
    {
        if (client.Capabilities.Contains(ImapCapability.UidPlus))
        {
            foreach (var r in ranges)
            {
                await folder.ExpungeAsync(r, ct).ConfigureAwait(false);
            }
        }
        else
        {
            await folder.ExpungeAsync(ct).ConfigureAwait(false);
        }
    }

    private static async Task ExpungeUidsAsync(ImapClient client, IMailFolder folder, IList<UniqueId> uids, CancellationToken ct)
    {
        if (client.Capabilities.Contains(ImapCapability.UidPlus))
        {
            var sorted = uids.OrderBy(u => u.Id).ToList();
            foreach (var r in GroupContiguousUidRanges(sorted))
            {
                await folder.ExpungeAsync(r, ct).ConfigureAwait(false);
            }
        }
        else
        {
            await folder.ExpungeAsync(ct).ConfigureAwait(false);
        }
    }

    private static string DetectFolderRole(IMailFolder f)
    {
        if (f.FullName.Equals("INBOX", StringComparison.OrdinalIgnoreCase)) return "inbox";
        if (f.Attributes.HasFlag(FolderAttributes.Sent)) return "sent";
        if (f.Attributes.HasFlag(FolderAttributes.Drafts)) return "drafts";
        if (f.Attributes.HasFlag(FolderAttributes.Trash)) return "trash";
        if (f.Attributes.HasFlag(FolderAttributes.Junk)) return "junk";
        if (f.Attributes.HasFlag(FolderAttributes.Archive)) return "archive";

        return f.Name.Trim().ToLowerInvariant() switch
        {
            "inbox" or "posteingang" => "inbox",
            "sent" or "sent items" or "sent messages" or "gesendet" or "gesendete objekte" or "gesendete elemente" => "sent",
            "drafts" or "draft" or "entwürfe" or "entwuerfe" => "drafts",
            "trash" or "deleted" or "deleted items" or "deleted messages" or "papierkorb" or "gelöschte objekte" or "gelöschte elemente" => "trash",
            "junk" or "spam" or "junk e-mail" or "junk email" or "bulk mail" => "junk",
            "archive" or "archiv" => "archive",
            _ => "custom"
        };
    }

    private static int RoleSortOrder(string role) => role switch
    {
        "inbox" => 0,
        "drafts" => 1,
        "sent" => 2,
        "junk" => 3,
        "trash" => 4,
        "archive" => 5,
        _ => 6
    };

    internal static bool HasAttachments(BodyPart? body, bool insideRelated = false)
    {
        if (body is null) return false;
        if (body is BodyPartMultipart mp)
        {
            if (mp.ContentType.MediaSubtype.Equals("appledouble", StringComparison.OrdinalIgnoreCase))
            {
                return mp.BodyParts.Any(p => !IsAppleFileBodyPart(p));
            }
            bool isRelated = insideRelated || mp.ContentType.MediaSubtype.Equals("related", StringComparison.OrdinalIgnoreCase);
            return mp.BodyParts.Any(child => HasAttachments(child, isRelated));
        }
        if (body is BodyPartMessage)
        {
            return true;
        }
        if (body is BodyPartBasic basic)
        {
            if (IsAppleFileBodyPart(basic)) return false;
            if (basic.IsAttachment) return true;

            string mediaType = basic.ContentType.MediaType ?? string.Empty;
            string mediaSub = basic.ContentType.MediaSubtype ?? string.Empty;
            bool isInline = string.Equals(basic.ContentDisposition?.Disposition, "inline", StringComparison.OrdinalIgnoreCase);

            if (mediaType.Equals("text", StringComparison.OrdinalIgnoreCase))
            {
                if (!string.IsNullOrWhiteSpace(basic.FileName)) return true;
                return !mediaSub.Equals("plain", StringComparison.OrdinalIgnoreCase) &&
                       !mediaSub.Equals("html", StringComparison.OrdinalIgnoreCase);
            }

            if (mediaType.Equals("image", StringComparison.OrdinalIgnoreCase))
            {
                // Skip pure inline CID images nested inside multipart/related (embedded HTML graphics)
                if ((insideRelated || !string.IsNullOrWhiteSpace(basic.ContentId)) &&
                    (isInline || basic.ContentDisposition is null))
                {
                    return false;
                }
                return true;
            }

            // Any non-text, non-image leaf (application/pdf, office docs, archives, audio, video, etc.) is an attachment
            // even when Apple Mail / iCloud sends it with Content-Disposition: inline
            return !mediaType.Equals("multipart", StringComparison.OrdinalIgnoreCase);
        }
        return false;
    }

    private static bool IsAppleFileBodyPart(BodyPart bp)
        => bp.ContentType.MediaType.Equals("application", StringComparison.OrdinalIgnoreCase) &&
           bp.ContentType.MediaSubtype.Equals("applefile", StringComparison.OrdinalIgnoreCase);

    private static bool IsWebRenderableImageMime(string? mimeType)
    {
        string m = (mimeType ?? string.Empty).Trim().ToLowerInvariant();
        return m is "image/png" or "image/jpeg" or "image/jpg" or "image/gif" or "image/webp";
    }

    private static string NormalizeCid(string rawCid)
        => rawCid.Trim().Trim('<', '>');

    private static bool IsBodyTextPart(TextPart tp)
    {
        if (tp.IsAttachment || !string.IsNullOrWhiteSpace(tp.FileName)) return false;
        return tp.ContentType.MediaSubtype.Equals("plain", StringComparison.OrdinalIgnoreCase) ||
               tp.ContentType.MediaSubtype.Equals("html", StringComparison.OrdinalIgnoreCase);
    }

    private static bool ContainsNonEmptyHtmlBranch(MimeEntity? entity)
    {
        if (entity is null) return false;
        if (entity is TextPart tp)
        {
            return IsBodyTextPart(tp) &&
                   tp.ContentType.MediaSubtype.Equals("html", StringComparison.OrdinalIgnoreCase) &&
                   !string.IsNullOrWhiteSpace(tp.Text);
        }
        if (entity is Multipart mp)
        {
            return mp.Any(ContainsNonEmptyHtmlBranch);
        }
        return false;
    }

    private static void MarkAlternativeBodyParts(MimeEntity? entity, HashSet<MimeEntity> bodyEntities)
    {
        if (entity is TextPart tp && IsBodyTextPart(tp))
        {
            bodyEntities.Add(tp);
        }
        else if (entity is Multipart mp)
        {
            foreach (var child in mp) MarkAlternativeBodyParts(child, bodyEntities);
        }
    }

    private static void CollectBodySegments(
        MimeEntity? entity,
        List<(bool IsHtml, string Content)> bodyChunks,
        List<string> plainChunks,
        HashSet<MimeEntity> bodyEntities)
    {
        if (entity is null) return;

        if (entity is Multipart mp)
        {
            string sub = mp.ContentType.MediaSubtype ?? string.Empty;
            if (sub.Equals("appledouble", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (sub.Equals("alternative", StringComparison.OrdinalIgnoreCase))
            {
                MimeEntity? bestHtml = null;
                MimeEntity? bestPlain = null;
                foreach (var child in mp)
                {
                    if (ContainsNonEmptyHtmlBranch(child))
                    {
                        bestHtml = child;
                    }
                    else if (child is TextPart ptp && IsBodyTextPart(ptp) && ptp.ContentType.MediaSubtype.Equals("plain", StringComparison.OrdinalIgnoreCase))
                    {
                        bestPlain = child;
                        if (!string.IsNullOrWhiteSpace(ptp.Text)) plainChunks.Add(ptp.Text);
                    }
                }

                // Mark all body text/html alternatives so unused text/plain sibling is never listed as an attachment
                foreach (var child in mp) MarkAlternativeBodyParts(child, bodyEntities);

                if (bestHtml is not null)
                {
                    CollectBodySegments(bestHtml, bodyChunks, [], bodyEntities);
                }
                else if (bestPlain is TextPart pt && !string.IsNullOrWhiteSpace(pt.Text))
                {
                    bodyChunks.Add((false, pt.Text));
                }
                return;
            }

            if (sub.Equals("related", StringComparison.OrdinalIgnoreCase))
            {
                string? start = mp.ContentType.Parameters["start"];
                MimeEntity? root = null;
                if (!string.IsNullOrWhiteSpace(start))
                {
                    string normStart = NormalizeCid(start);
                    root = mp.FirstOrDefault(c => !string.IsNullOrWhiteSpace(c.ContentId) &&
                                                  NormalizeCid(c.ContentId).Equals(normStart, StringComparison.OrdinalIgnoreCase));
                }
                root ??= mp.FirstOrDefault(c => c is Multipart || (c is TextPart tp && IsBodyTextPart(tp))) ?? mp.FirstOrDefault();
                CollectBodySegments(root, bodyChunks, plainChunks, bodyEntities);
                return;
            }

            // multipart/mixed, multipart/signed, multipart/report, etc.: preserve ALL text/HTML segments in order
            // (Apple Mail splits HTML/text around inline PDFs and photos!)
            foreach (var child in mp)
            {
                CollectBodySegments(child, bodyChunks, plainChunks, bodyEntities);
            }
            return;
        }

        if (entity is TextPart textPart && IsBodyTextPart(textPart))
        {
            bodyEntities.Add(textPart);
            bool isHtml = textPart.ContentType.MediaSubtype.Equals("html", StringComparison.OrdinalIgnoreCase);
            string txt = textPart.Text ?? string.Empty;
            if (!isHtml && !string.IsNullOrWhiteSpace(txt))
            {
                plainChunks.Add(txt);
            }
            if (!string.IsNullOrWhiteSpace(txt))
            {
                bodyChunks.Add((isHtml, txt));
            }
        }
    }

    private static HashSet<string> CollectReferencedCids(IReadOnlyList<(bool IsHtml, string Content)> bodyChunks)
    {
        var referenced = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (isHtml, content) in bodyChunks)
        {
            if (!isHtml || string.IsNullOrEmpty(content)) continue;
            foreach (Match m in CidRefRegex().Matches(content))
            {
                string raw = NormalizeCid(m.Groups[1].Value);
                if (raw.Length > 0)
                {
                    referenced.Add(raw);
                    string unescaped = NormalizeCid(Uri.UnescapeDataString(raw));
                    if (unescaped.Length > 0) referenced.Add(unescaped);
                }
            }
        }
        return referenced;
    }

    private static long EstimateDecodedSize(MimeEntity entity)
    {
        if (entity is MimePart mp)
        {
            if (mp.ContentDisposition?.Size is long dispSize && dispSize > 0) return dispSize;
            if (mp.Content is not null)
            {
                try
                {
                    // mp.Content.Stream is the raw seekable BoundStream (unlike Open() which wraps a non-seekable decoder FilteredStream)
                    var raw = mp.Content.Stream;
                    if (raw is not null && raw.CanSeek && raw.Length > 0)
                    {
                        return mp.ContentTransferEncoding == ContentEncoding.Base64
                            ? (long)(raw.Length * 0.75)
                            : raw.Length;
                    }
                }
                catch { }
            }
        }
        return 0;
    }

    private static bool TryDecodeImageDataUri(MimePart part, ref long totalInlineBytes, out string dataUri)
    {
        dataUri = string.Empty;
        if (part.Content is null || !IsWebRenderableImageMime(part.ContentType.MimeType)) return false;
        if (totalInlineBytes >= MaxTotalInlineImageBytes) return false;

        int budget = (int)Math.Min(MaxInlineImageBytes, MaxTotalInlineImageBytes - totalInlineBytes);
        if (budget <= 0) return false;

        using var bounded = new BoundedMemoryStream(budget);
        try
        {
            part.Content.DecodeTo(bounded);
            if (bounded.Length <= 0) return false;
            totalInlineBytes += bounded.Length;
            string mime = part.ContentType.MimeType.ToLowerInvariant();
            dataUri = $"data:{mime};base64,{Convert.ToBase64String(bounded.GetBuffer(), 0, (int)bounded.Length)}";
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    internal static (string SafeHtml, string PlainText, bool HasRemoteImages, List<AttachmentDto> Attachments) ExtractMessageContent(
        MimeMessage msg,
        EmailHtmlSanitizer htmlSanitizer,
        bool allowRemoteImages)
    {
        var bodyChunks = new List<(bool IsHtml, string Content)>();
        var plainChunks = new List<string>();
        var bodyEntities = new HashSet<MimeEntity>();
        CollectBodySegments(msg.Body, bodyChunks, plainChunks, bodyEntities);

        var referencedCids = CollectReferencedCids(bodyChunks);
        var cidMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        long totalInlineBytes = 0;

        foreach (var entity in msg.BodyParts)
        {
            if (entity is MimePart part &&
                !string.IsNullOrWhiteSpace(part.ContentId) &&
                IsWebRenderableImageMime(part.ContentType.MimeType))
            {
                string cid = NormalizeCid(part.ContentId);
                if (referencedCids.Contains(cid) && TryDecodeImageDataUri(part, ref totalInlineBytes, out string dataUri))
                {
                    cidMap[cid] = dataUri;
                }
            }
        }

        bool hasRemoteImages = false;
        var renderedParts = new List<string>(bodyChunks.Count);
        foreach (var (isHtml, content) in bodyChunks)
        {
            if (isHtml)
            {
                var (cleaned, remote) = htmlSanitizer.Sanitize(content, cidMap, allowRemoteImages);
                if (remote) hasRemoteImages = true;
                if (!string.IsNullOrWhiteSpace(cleaned)) renderedParts.Add(cleaned);
            }
            else
            {
                string safeText = EmailHtmlSanitizer.PlainTextToSafeHtml(content);
                if (!string.IsNullOrWhiteSpace(safeText)) renderedParts.Add(safeText);
            }
        }

        var downloadable = GetDownloadableAttachments(msg, bodyEntities, referencedCids, cidMap);
        var attDtos = new List<AttachmentDto>(downloadable.Count);
        for (int i = 0; i < downloadable.Count; i++)
        {
            var e = downloadable[i];
            string fileName = SafeAttachmentFileName(e, i);
            attDtos.Add(new AttachmentDto(i, fileName, e.ContentType.MimeType, EstimateDecodedSize(e)));

            // If an Apple Mail / mobile message attached a standalone inline web image (not referenced by cid: in HTML),
            // render an inline preview in the body while STILL keeping it downloadable in the attachments bar.
            if (e is MimePart imgPart &&
                IsWebRenderableImageMime(imgPart.ContentType.MimeType) &&
                (string.Equals(imgPart.ContentDisposition?.Disposition, ContentDisposition.Inline, StringComparison.OrdinalIgnoreCase) || renderedParts.Count == 0) &&
                TryDecodeImageDataUri(imgPart, ref totalInlineBytes, out string previewUri))
            {
                string safeAlt = System.Net.WebUtility.HtmlEncode(fileName);
                renderedParts.Add($"<div style=\"margin-top:12px;\"><img src=\"{previewUri}\" alt=\"{safeAlt}\" /></div>");
            }
        }

        string safeHtml = string.Join("<br>", renderedParts);
        string plainText = plainChunks.Count > 0 ? string.Join("\n\n", plainChunks) : StripHtmlToPlainText(safeHtml);

        // If the HTML part sanitized to visibly empty (no text and no images) while a plain-text alternative exists,
        // fall back to safe plain text so the reader never shows an empty white pane.
        bool hasVisibleHtml = !string.IsNullOrWhiteSpace(StripHtmlToPlainText(safeHtml)) ||
                              safeHtml.Contains("<img", StringComparison.OrdinalIgnoreCase);
        if (!hasVisibleHtml && !string.IsNullOrWhiteSpace(plainText))
        {
            safeHtml = EmailHtmlSanitizer.PlainTextToSafeHtml(plainText);
        }

        return (safeHtml, plainText, hasRemoteImages, attDtos);
    }

    internal static List<MimeEntity> GetDownloadableAttachments(MimeMessage msg)
    {
        var bodyChunks = new List<(bool IsHtml, string Content)>();
        var plainChunks = new List<string>();
        var bodyEntities = new HashSet<MimeEntity>();
        CollectBodySegments(msg.Body, bodyChunks, plainChunks, bodyEntities);
        var referencedCids = CollectReferencedCids(bodyChunks);
        return GetDownloadableAttachments(msg, bodyEntities, referencedCids, cidMap: null);
    }

    private static List<MimeEntity> GetDownloadableAttachments(
        MimeMessage msg,
        HashSet<MimeEntity> bodyEntities,
        HashSet<string> referencedCids,
        Dictionary<string, string>? cidMap)
    {
        var list = new List<MimeEntity>();
        long estimatedCidTotal = 0;

        foreach (var entity in msg.BodyParts)
        {
            if (bodyEntities.Contains(entity)) continue;

            // Ignore macOS AppleDouble resource fork noise
            if (entity is MimePart af &&
                af.ContentType.MediaType.Equals("application", StringComparison.OrdinalIgnoreCase) &&
                af.ContentType.MediaSubtype.Equals("applefile", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            // Ignore unnamed inline plain/html body fragments
            if (entity is TextPart tp && IsBodyTextPart(tp))
            {
                continue;
            }

            // Skip pure inline web images ONLY when actually rendered via <img src="cid:..."> inside the HTML body
            // (Apple Mail inline PDFs, <object> attachments, HEICs, oversized CID images, or unreferenced inline photos stay downloadable!)
            if (entity is MimePart mp &&
                !mp.IsAttachment &&
                !string.IsNullOrWhiteSpace(mp.ContentId) &&
                IsWebRenderableImageMime(mp.ContentType.MimeType))
            {
                string cid = NormalizeCid(mp.ContentId);
                bool renderedInHtml;
                if (cidMap is not null)
                {
                    renderedInHtml = cidMap.ContainsKey(cid);
                }
                else
                {
                    long est = EstimateDecodedSize(mp);
                    renderedInHtml = referencedCids.Contains(cid) &&
                                     est <= MaxInlineImageBytes &&
                                     estimatedCidTotal + est <= MaxTotalInlineImageBytes;
                    if (renderedInHtml) estimatedCidTotal += est;
                }
                if (renderedInHtml)
                {
                    continue;
                }
            }

            list.Add(entity);
        }
        return list;
    }

    private static string SanitizeHeaderScalar(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        string cleaned = value.Replace("\r", string.Empty).Replace("\n", string.Empty).Replace("\0", string.Empty).Trim();
        return cleaned.Length > maxLength ? cleaned[..maxLength] : cleaned;
    }

    private static string SafeAttachmentFileName(MimeEntity entity, int index)
    {
        string? raw = entity is MimePart mp ? mp.FileName : entity.ContentDisposition?.FileName;
        if (string.IsNullOrWhiteSpace(raw))
        {
            raw = entity is MessagePart ? $"forwarded-{index + 1}.eml" : $"attachment-{index + 1}";
        }
        string clean = Path.GetFileName(raw).Replace("\r", "").Replace("\n", "").Replace("\"", "");
        return string.IsNullOrWhiteSpace(clean) ? $"attachment-{index + 1}" : clean;
    }

    internal static string SafeDownloadContentType(string mimeType, string fileName)
    {
        string m = (mimeType ?? string.Empty).Trim().ToLowerInvariant();
        string ext = Path.GetExtension(fileName).ToLowerInvariant();
        if (m.Contains("html") || m.Contains("svg") || m.Contains("javascript") || ext is ".html" or ".htm" or ".svg" or ".js" or ".xhtml")
        {
            return "application/octet-stream";
        }
        return string.IsNullOrWhiteSpace(m) ? "application/octet-stream" : m;
    }

    private static string BuildKeyHeaders(MimeMessage msg)
    {
        var sb = new StringBuilder();
        string[] keep = ["From", "To", "Cc", "Date", "Subject", "Message-ID", "Return-Path", "Authentication-Results", "Received-SPF", "DKIM-Signature"];
        foreach (string h in keep)
        {
            foreach (var hdr in msg.Headers.Where(x => x.Field.Equals(h, StringComparison.OrdinalIgnoreCase)))
            {
                sb.Append(hdr.Field).Append(": ").AppendLine(hdr.Value);
            }
        }
        return sb.ToString().TrimEnd();
    }

    private static string StripHtmlToPlainText(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return string.Empty;
        string withBreaks = html
            .Replace("<br>", "\n", StringComparison.OrdinalIgnoreCase)
            .Replace("<br/>", "\n", StringComparison.OrdinalIgnoreCase)
            .Replace("<br />", "\n", StringComparison.OrdinalIgnoreCase)
            .Replace("</p>", "\n\n", StringComparison.OrdinalIgnoreCase)
            .Replace("</div>", "\n", StringComparison.OrdinalIgnoreCase);
        return System.Net.WebUtility.HtmlDecode(HtmlTagRegex().Replace(withBreaks, string.Empty)).Trim();
    }

    private static bool IsTransientConnectionError(Exception ex)
    {
        if (ex is TimeoutException) return false;
        if (ex is IOException ioEx && ioEx.InnerException is SocketException { SocketErrorCode: SocketError.TimedOut })
        {
            return false;
        }
        return ex is ImapProtocolException or IOException or ServiceNotConnectedException or ServiceNotAuthenticatedException;
    }

    private static void DisposeClientQuietly(UserMailSession session)
    {
        if (session.Client is null) return;
        try { session.Client.Dispose(); } catch { }
        session.Client = null;
    }

    /// <summary>
    /// MemoryStream that aborts immediately if writes exceed maxBytes, preventing large MIME parts
    /// from allocating unbounded RAM before size validation.
    /// </summary>
    internal sealed class BoundedMemoryStream(long maxBytes) : MemoryStream
    {
        public override void SetLength(long value)
        {
            if (value > maxBytes)
            {
                throw new InvalidOperationException($"Stream exceeded {maxBytes} byte limit.");
            }
            base.SetLength(value);
        }

        public override void WriteByte(byte value)
        {
            if (Position + 1 > maxBytes)
            {
                throw new InvalidOperationException($"Stream exceeded {maxBytes} byte limit.");
            }
            base.WriteByte(value);
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (Position + count > maxBytes)
            {
                throw new InvalidOperationException($"Stream exceeded {maxBytes} byte limit.");
            }
            base.Write(buffer, offset, count);
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            if (Position + buffer.Length > maxBytes)
            {
                throw new InvalidOperationException($"Stream exceeded {maxBytes} byte limit.");
            }
            base.Write(buffer);
        }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (Position + buffer.Length > maxBytes)
            {
                throw new InvalidOperationException($"Stream exceeded {maxBytes} byte limit.");
            }
            return base.WriteAsync(buffer, cancellationToken);
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            if (Position + count > maxBytes)
            {
                throw new InvalidOperationException($"Stream exceeded {maxBytes} byte limit.");
            }
            return base.WriteAsync(buffer, offset, count, cancellationToken);
        }
    }
}
