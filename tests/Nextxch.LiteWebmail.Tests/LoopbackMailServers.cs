using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using MimeKit;

namespace Nextxch.LiteWebmail.Tests;

internal sealed class StoredImapMessage
{
    public uint Uid { get; set; }
    public byte[] RawBytes { get; set; } = [];
    public DateTimeOffset InternalDate { get; set; } = DateTimeOffset.UtcNow;
    public HashSet<string> Flags { get; } = new(StringComparer.OrdinalIgnoreCase);

    public MimeMessage Parse()
    {
        using var ms = new MemoryStream(RawBytes, writable: false);
        return MimeMessage.Load(ms);
    }
}

internal sealed class StoredImapFolder
{
    public string FullName { get; set; } = string.Empty;
    public string? SpecialUseFlag { get; set; }
    public bool Subscribed { get; set; } = true;
    public uint NextUid { get; set; } = 1;
    public List<StoredImapMessage> Messages { get; } = [];
}

/// <summary>
/// Lightweight in-memory loopback IMAP4rev1 server for deterministic MailKit integration
/// and concurrency tests (supports LOGIN, NAMESPACE, LIST, LSUB, STATUS, SELECT/EXAMINE,
/// GETQUOTAROOT, FETCH, UID FETCH, UID SEARCH, UID STORE, UID MOVE, UID COPY, EXPUNGE,
/// APPEND, CREATE/RENAME/DELETE/SUBSCRIBE/UNSUBSCRIBE, NOOP, LOGOUT, and optional TLS SNI capture).
/// </summary>
internal sealed class LoopbackImapServer : IAsyncDisposable
{
    private const string Capabilities = "IMAP4rev1 NAMESPACE UIDPLUS MOVE SPECIAL-USE QUOTA LITERAL+";

    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _acceptLoop;
    private readonly Lock _storeLock = new();
    private readonly Dictionary<string, StoredImapFolder> _folders = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _expectedUser;
    private readonly string _expectedPassword;
    private readonly X509Certificate2? _tlsCert;

    public int Port { get; }
    public string? LastTlsSniHostName { get; private set; }
    public int ConnectionCount => Volatile.Read(ref _connectionCount);
    private int _connectionCount;

    public LoopbackImapServer(
        string expectedUser = "alice@example.com",
        string expectedPassword = "correct-password",
        X509Certificate2? tlsCert = null)
    {
        _expectedUser = expectedUser;
        _expectedPassword = expectedPassword;
        _tlsCert = tlsCert;

        AddFolder("INBOX", specialUseFlag: null, subscribed: true);
        AddFolder("Sent", specialUseFlag: @"\Sent", subscribed: true);
        AddFolder("Drafts", specialUseFlag: @"\Drafts", subscribed: true);
        AddFolder("Trash", specialUseFlag: @"\Trash", subscribed: true);
        AddFolder("Archive", specialUseFlag: @"\Archive", subscribed: true);

        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _acceptLoop = Task.Run(() => AcceptLoopAsync(_cts.Token));
    }

    public StoredImapFolder AddFolder(string fullName, string? specialUseFlag = null, bool subscribed = true)
    {
        lock (_storeLock)
        {
            if (!_folders.TryGetValue(fullName, out var folder))
            {
                folder = new StoredImapFolder
                {
                    FullName = fullName,
                    SpecialUseFlag = specialUseFlag,
                    Subscribed = subscribed
                };
                _folders[fullName] = folder;
            }
            return folder;
        }
    }

    public uint SeedMessage(string folderName, MimeMessage message, DateTimeOffset? internalDate = null, params string[] flags)
    {
        using var ms = new MemoryStream();
        message.WriteTo(ms);
        byte[] raw = ms.ToArray();

        lock (_storeLock)
        {
            if (!_folders.TryGetValue(folderName, out var folder))
            {
                folder = new StoredImapFolder { FullName = folderName, Subscribed = true };
                _folders[folderName] = folder;
            }

            uint uid = folder.NextUid++;
            var stored = new StoredImapMessage
            {
                Uid = uid,
                RawBytes = raw,
                InternalDate = internalDate ?? (message.Date != DateTimeOffset.MinValue ? message.Date : DateTimeOffset.UtcNow)
            };
            foreach (string f in flags) stored.Flags.Add(f);
            folder.Messages.Add(stored);
            return uid;
        }
    }

    public int GetMessageCount(string folderName)
    {
        lock (_storeLock)
        {
            return _folders.TryGetValue(folderName, out var f) ? f.Messages.Count : 0;
        }
    }

    public bool HasFolder(string folderName)
    {
        lock (_storeLock)
        {
            return _folders.ContainsKey(folderName);
        }
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(ct).ConfigureAwait(false);
            }
            catch
            {
                break;
            }

            Interlocked.Increment(ref _connectionCount);
            _ = Task.Run(() => HandleClientAsync(client, ct), ct);
        }
    }

    private async Task HandleClientAsync(TcpClient tcp, CancellationToken ct)
    {
        using (tcp)
        {
            tcp.NoDelay = true;
            Stream stream = tcp.GetStream();
            SslStream? sslStream = null;
            try
            {
                if (_tlsCert is not null)
                {
                    sslStream = new SslStream(stream, leaveInnerStreamOpen: false);
                    await sslStream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
                    {
                        ServerCertificateSelectionCallback = (_, hostName) =>
                        {
                            LastTlsSniHostName = hostName;
                            return _tlsCert;
                        },
                        ClientCertificateRequired = false
                    }, ct).ConfigureAwait(false);
                    stream = sslStream;
                }

                await WriteLineAsync(stream, $"* OK [CAPABILITY {Capabilities}] Loopback IMAP ready", ct).ConfigureAwait(false);

                bool authenticated = false;
                string? selectedFolder = null;

                while (!ct.IsCancellationRequested)
                {
                    var command = await ReadCommandAsync(stream, ct).ConfigureAwait(false);
                    if (command is null) break;

                    string tag = command.Tag;
                    string cmd = command.Verb.ToUpperInvariant();
                    var args = command.Args;

                    if (cmd == "CAPABILITY")
                    {
                        await WriteLineAsync(stream, $"* CAPABILITY {Capabilities}", ct).ConfigureAwait(false);
                        await WriteLineAsync(stream, $"{tag} OK CAPABILITY completed", ct).ConfigureAwait(false);
                        continue;
                    }

                    if (cmd == "NOOP" || cmd == "CHECK")
                    {
                        await WriteLineAsync(stream, $"{tag} OK {cmd} completed", ct).ConfigureAwait(false);
                        continue;
                    }

                    if (cmd == "LOGOUT")
                    {
                        await WriteLineAsync(stream, "* BYE Logging out", ct).ConfigureAwait(false);
                        await WriteLineAsync(stream, $"{tag} OK LOGOUT completed", ct).ConfigureAwait(false);
                        break;
                    }

                    if (cmd == "LOGIN")
                    {
                        string user = args.Count > 0 ? args[0] : string.Empty;
                        string pass = args.Count > 1 ? args[1] : string.Empty;
                        if (string.Equals(user, _expectedUser, StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(pass, _expectedPassword, StringComparison.Ordinal))
                        {
                            authenticated = true;
                            await WriteLineAsync(stream, $"{tag} OK [CAPABILITY {Capabilities}] LOGIN completed", ct).ConfigureAwait(false);
                        }
                        else
                        {
                            await WriteLineAsync(stream, $"{tag} NO [AUTHENTICATIONFAILED] Invalid credentials", ct).ConfigureAwait(false);
                        }
                        continue;
                    }

                    if (!authenticated)
                    {
                        await WriteLineAsync(stream, $"{tag} BAD Not authenticated", ct).ConfigureAwait(false);
                        continue;
                    }

                    switch (cmd)
                    {
                        case "NAMESPACE":
                            await WriteLineAsync(stream, "* NAMESPACE ((\"\" \"/\")) NIL NIL", ct).ConfigureAwait(false);
                            await WriteLineAsync(stream, $"{tag} OK NAMESPACE completed", ct).ConfigureAwait(false);
                            break;

                        case "LIST":
                            await HandleListAsync(stream, tag, args, lsub: false, ct).ConfigureAwait(false);
                            break;

                        case "LSUB":
                            await HandleListAsync(stream, tag, args, lsub: true, ct).ConfigureAwait(false);
                            break;

                        case "STATUS":
                            await HandleStatusAsync(stream, tag, args, ct).ConfigureAwait(false);
                            break;

                        case "GETQUOTAROOT":
                            await WriteLineAsync(stream, "* QUOTAROOT \"INBOX\" \"\"", ct).ConfigureAwait(false);
                            await WriteLineAsync(stream, "* QUOTA \"\" (STORAGE 1024 102400)", ct).ConfigureAwait(false);
                            await WriteLineAsync(stream, $"{tag} OK GETQUOTAROOT completed", ct).ConfigureAwait(false);
                            break;

                        case "SELECT":
                        case "EXAMINE":
                            selectedFolder = await HandleSelectAsync(stream, tag, args, readOnly: cmd == "EXAMINE", ct).ConfigureAwait(false);
                            break;

                        case "CLOSE":
                        case "UNSELECT":
                            selectedFolder = null;
                            await WriteLineAsync(stream, $"{tag} OK {cmd} completed", ct).ConfigureAwait(false);
                            break;

                        case "CREATE":
                            if (args.Count > 0)
                            {
                                AddFolder(args[0], specialUseFlag: null, subscribed: false);
                                await WriteLineAsync(stream, $"{tag} OK CREATE completed", ct).ConfigureAwait(false);
                            }
                            else
                            {
                                await WriteLineAsync(stream, $"{tag} BAD Missing folder name", ct).ConfigureAwait(false);
                            }
                            break;

                        case "RENAME":
                            await HandleRenameAsync(stream, tag, args, ct).ConfigureAwait(false);
                            break;

                        case "DELETE":
                            await HandleDeleteFolderAsync(stream, tag, args, ct).ConfigureAwait(false);
                            break;

                        case "SUBSCRIBE":
                        case "UNSUBSCRIBE":
                            await HandleSubscribeAsync(stream, tag, args, subscribe: cmd == "SUBSCRIBE", ct).ConfigureAwait(false);
                            break;

                        case "APPEND":
                            await HandleAppendAsync(stream, tag, command, ct).ConfigureAwait(false);
                            break;

                        case "FETCH":
                            await HandleFetchAsync(stream, tag, selectedFolder, args, byUid: false, ct).ConfigureAwait(false);
                            break;

                        case "SEARCH":
                            await HandleSearchAsync(stream, tag, selectedFolder, args, byUid: false, ct).ConfigureAwait(false);
                            break;

                        case "STORE":
                            await HandleStoreAsync(stream, tag, selectedFolder, args, byUid: false, ct).ConfigureAwait(false);
                            break;

                        case "EXPUNGE":
                            await HandleExpungeAsync(stream, tag, selectedFolder, uidSet: null, ct).ConfigureAwait(false);
                            break;

                        case "UID":
                            if (args.Count == 0)
                            {
                                await WriteLineAsync(stream, $"{tag} BAD Missing UID subcommand", ct).ConfigureAwait(false);
                                break;
                            }
                            string sub = args[0].ToUpperInvariant();
                            var subArgs = args.Skip(1).ToList();
                            switch (sub)
                            {
                                case "FETCH":
                                    await HandleFetchAsync(stream, tag, selectedFolder, subArgs, byUid: true, ct).ConfigureAwait(false);
                                    break;
                                case "SEARCH":
                                    await HandleSearchAsync(stream, tag, selectedFolder, subArgs, byUid: true, ct).ConfigureAwait(false);
                                    break;
                                case "STORE":
                                    await HandleStoreAsync(stream, tag, selectedFolder, subArgs, byUid: true, ct).ConfigureAwait(false);
                                    break;
                                case "MOVE":
                                    await HandleMoveOrCopyAsync(stream, tag, selectedFolder, subArgs, move: true, ct).ConfigureAwait(false);
                                    break;
                                case "COPY":
                                    await HandleMoveOrCopyAsync(stream, tag, selectedFolder, subArgs, move: false, ct).ConfigureAwait(false);
                                    break;
                                case "EXPUNGE":
                                    await HandleExpungeAsync(stream, tag, selectedFolder, subArgs.FirstOrDefault(), ct).ConfigureAwait(false);
                                    break;
                                default:
                                    await WriteLineAsync(stream, $"{tag} BAD Unsupported UID {sub}", ct).ConfigureAwait(false);
                                    break;
                            }
                            break;

                        default:
                            await WriteLineAsync(stream, $"{tag} BAD Unsupported command {cmd}", ct).ConfigureAwait(false);
                            break;
                    }
                }
            }
            catch
            {
                // Client disconnected or server shutting down
            }
            finally
            {
                if (sslStream is not null) await sslStream.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    private async Task HandleListAsync(Stream stream, string tag, List<string> args, bool lsub, CancellationToken ct)
    {
        // Support optional selection option "(SPECIAL-USE)" before reference & pattern
        bool specialUseOnly = false;
        int idx = 0;
        if (idx < args.Count && args[idx].StartsWith('('))
        {
            if (args[idx].Contains("SPECIAL-USE", StringComparison.OrdinalIgnoreCase))
            {
                specialUseOnly = true;
            }
            idx++;
        }

        string pattern = idx + 1 < args.Count ? args[idx + 1] : "*";

        if (!lsub && pattern.Length == 0)
        {
            await WriteLineAsync(stream, "* LIST (\\Noselect) \"/\" \"\"", ct).ConfigureAwait(false);
            await WriteLineAsync(stream, $"{tag} OK LIST completed", ct).ConfigureAwait(false);
            return;
        }

        List<StoredImapFolder> snapshot;
        lock (_storeLock)
        {
            snapshot = _folders.Values.ToList();
        }

        string verb = lsub ? "LSUB" : "LIST";
        foreach (var f in snapshot)
        {
            if (lsub && !f.Subscribed) continue;
            if (specialUseOnly && string.IsNullOrEmpty(f.SpecialUseFlag)) continue;
            if (!MatchesPattern(f.FullName, pattern)) continue;

            var attrs = new List<string> { @"\HasNoChildren" };
            if (!string.IsNullOrEmpty(f.SpecialUseFlag)) attrs.Add(f.SpecialUseFlag);
            if (f.Subscribed && !lsub) attrs.Add(@"\Subscribed");
            await WriteLineAsync(stream, $"* {verb} ({string.Join(' ', attrs)}) \"/\" {Quote(f.FullName)}", ct).ConfigureAwait(false);
        }

        await WriteLineAsync(stream, $"{tag} OK {verb} completed", ct).ConfigureAwait(false);
    }

    private static bool MatchesPattern(string folderName, string pattern)
    {
        if (pattern is "*" or "%") return !folderName.Contains('/') || pattern == "*";
        if (pattern.EndsWith("/*", StringComparison.Ordinal))
        {
            string prefix = pattern[..^1];
            return folderName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }
        if (pattern.EndsWith("/%", StringComparison.Ordinal))
        {
            string prefix = pattern[..^1];
            if (!folderName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return false;
            string rest = folderName[prefix.Length..];
            return !rest.Contains('/');
        }
        return folderName.Equals(pattern, StringComparison.OrdinalIgnoreCase);
    }

    private async Task HandleStatusAsync(Stream stream, string tag, List<string> args, CancellationToken ct)
    {
        if (args.Count < 2)
        {
            await WriteLineAsync(stream, $"{tag} BAD Invalid STATUS", ct).ConfigureAwait(false);
            return;
        }

        string folderName = args[0];
        string itemList = args[1].Trim('(', ')');
        int count;
        int unseen;
        uint nextUid;

        lock (_storeLock)
        {
            if (!_folders.TryGetValue(folderName, out var folder))
            {
                count = -1;
                unseen = 0;
                nextUid = 1;
            }
            else
            {
                count = folder.Messages.Count;
                unseen = folder.Messages.Count(m => !m.Flags.Contains(@"\Seen"));
                nextUid = folder.NextUid;
            }
        }

        if (count < 0)
        {
            await WriteLineAsync(stream, $"{tag} NO Folder not found", ct).ConfigureAwait(false);
            return;
        }

        var parts = new List<string>();
        foreach (string item in itemList.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            switch (item.ToUpperInvariant())
            {
                case "MESSAGES": parts.Add($"MESSAGES {count}"); break;
                case "UNSEEN": parts.Add($"UNSEEN {unseen}"); break;
                case "RECENT": parts.Add("RECENT 0"); break;
                case "UIDNEXT": parts.Add($"UIDNEXT {nextUid}"); break;
                case "UIDVALIDITY": parts.Add("UIDVALIDITY 1"); break;
            }
        }

        await WriteLineAsync(stream, $"* STATUS {Quote(folderName)} ({string.Join(' ', parts)})", ct).ConfigureAwait(false);
        await WriteLineAsync(stream, $"{tag} OK STATUS completed", ct).ConfigureAwait(false);
    }

    private async Task<string?> HandleSelectAsync(Stream stream, string tag, List<string> args, bool readOnly, CancellationToken ct)
    {
        if (args.Count == 0)
        {
            await WriteLineAsync(stream, $"{tag} BAD Missing mailbox", ct).ConfigureAwait(false);
            return null;
        }

        string folderName = args[0];
        int count;
        uint nextUid;
        lock (_storeLock)
        {
            if (!_folders.TryGetValue(folderName, out var folder))
            {
                count = -1;
                nextUid = 1;
            }
            else
            {
                folderName = folder.FullName;
                count = folder.Messages.Count;
                nextUid = folder.NextUid;
            }
        }

        if (count < 0)
        {
            await WriteLineAsync(stream, $"{tag} NO [NONEXISTENT] Mailbox does not exist", ct).ConfigureAwait(false);
            return null;
        }

        await WriteLineAsync(stream, $"* {count} EXISTS", ct).ConfigureAwait(false);
        await WriteLineAsync(stream, "* 0 RECENT", ct).ConfigureAwait(false);
        await WriteLineAsync(stream, "* FLAGS (\\Seen \\Answered \\Flagged \\Deleted \\Draft)", ct).ConfigureAwait(false);
        await WriteLineAsync(stream, "* OK [PERMANENTFLAGS (\\Seen \\Answered \\Flagged \\Deleted \\Draft \\*)] Flags permitted", ct).ConfigureAwait(false);
        await WriteLineAsync(stream, "* OK [UIDVALIDITY 1] UIDs valid", ct).ConfigureAwait(false);
        await WriteLineAsync(stream, $"* OK [UIDNEXT {nextUid}] Predicted next UID", ct).ConfigureAwait(false);
        await WriteLineAsync(stream, $"{tag} OK [{(readOnly ? "READ-ONLY" : "READ-WRITE")}] {(readOnly ? "EXAMINE" : "SELECT")} completed", ct).ConfigureAwait(false);
        return folderName;
    }

    private async Task HandleRenameAsync(Stream stream, string tag, List<string> args, CancellationToken ct)
    {
        if (args.Count < 2)
        {
            await WriteLineAsync(stream, $"{tag} BAD Invalid RENAME", ct).ConfigureAwait(false);
            return;
        }

        bool ok;
        lock (_storeLock)
        {
            if (_folders.Remove(args[0], out var folder))
            {
                folder.FullName = args[1];
                _folders[args[1]] = folder;
                ok = true;
            }
            else
            {
                ok = false;
            }
        }

        await WriteLineAsync(stream, ok ? $"{tag} OK RENAME completed" : $"{tag} NO Folder not found", ct).ConfigureAwait(false);
    }

    private async Task HandleDeleteFolderAsync(Stream stream, string tag, List<string> args, CancellationToken ct)
    {
        if (args.Count < 1)
        {
            await WriteLineAsync(stream, $"{tag} BAD Invalid DELETE", ct).ConfigureAwait(false);
            return;
        }

        bool ok;
        lock (_storeLock)
        {
            ok = _folders.Remove(args[0]);
        }

        await WriteLineAsync(stream, ok ? $"{tag} OK DELETE completed" : $"{tag} NO Folder not found", ct).ConfigureAwait(false);
    }

    private async Task HandleSubscribeAsync(Stream stream, string tag, List<string> args, bool subscribe, CancellationToken ct)
    {
        if (args.Count < 1)
        {
            await WriteLineAsync(stream, $"{tag} BAD Missing folder", ct).ConfigureAwait(false);
            return;
        }

        lock (_storeLock)
        {
            if (_folders.TryGetValue(args[0], out var folder))
            {
                folder.Subscribed = subscribe;
            }
        }

        await WriteLineAsync(stream, $"{tag} OK {(subscribe ? "SUBSCRIBE" : "UNSUBSCRIBE")} completed", ct).ConfigureAwait(false);
    }

    private async Task HandleAppendAsync(Stream stream, string tag, ImapCommand command, CancellationToken ct)
    {
        if (command.Args.Count == 0 || command.LiteralBytes is null)
        {
            await WriteLineAsync(stream, $"{tag} BAD Invalid APPEND", ct).ConfigureAwait(false);
            return;
        }

        string folderName = command.Args[0];
        var flags = new List<string>();
        foreach (string a in command.Args.Skip(1))
        {
            if (a.StartsWith('(') && a.EndsWith(')'))
            {
                flags.AddRange(a.Trim('(', ')').Split(' ', StringSplitOptions.RemoveEmptyEntries));
            }
        }

        uint newUid;
        lock (_storeLock)
        {
            if (!_folders.TryGetValue(folderName, out var folder))
            {
                folder = new StoredImapFolder { FullName = folderName, Subscribed = true };
                _folders[folderName] = folder;
            }

            newUid = folder.NextUid++;
            var msg = new StoredImapMessage
            {
                Uid = newUid,
                RawBytes = command.LiteralBytes,
                InternalDate = DateTimeOffset.UtcNow
            };
            foreach (string f in flags) msg.Flags.Add(f);
            folder.Messages.Add(msg);
        }

        await WriteLineAsync(stream, $"{tag} OK [APPENDUID 1 {newUid}] APPEND completed", ct).ConfigureAwait(false);
    }

    private async Task HandleFetchAsync(Stream stream, string tag, string? selectedFolder, List<string> args, bool byUid, CancellationToken ct)
    {
        if (selectedFolder is null || args.Count < 2)
        {
            await WriteLineAsync(stream, $"{tag} BAD Invalid FETCH", ct).ConfigureAwait(false);
            return;
        }

        string setSpec = args[0];
        string rawItems = args[1].Trim();
        if (rawItems.StartsWith('(') && rawItems.EndsWith(')'))
        {
            rawItems = rawItems[1..^1];
        }
        var items = rawItems.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(x => x.ToUpperInvariant())
            .ToList();

        List<(int Seq, StoredImapMessage Msg, string[] Flags)> selected;
        lock (_storeLock)
        {
            if (!_folders.TryGetValue(selectedFolder, out var folder))
            {
                selected = [];
            }
            else
            {
                selected = ResolveMessageSet(folder, setSpec, byUid)
                    .Select(x => (x.Seq, x.Msg, x.Msg.Flags.ToArray()))
                    .ToList();
            }
        }

        bool wantUid = byUid || items.Contains("UID");
        bool wantFlags = items.Contains("FLAGS");
        bool wantInternalDate = items.Contains("INTERNALDATE");
        bool wantSize = items.Contains("RFC822.SIZE");
        bool wantEnvelope = items.Contains("ENVELOPE");
        bool wantBodyStructure = items.Contains("BODYSTRUCTURE");
        bool wantBodyFull = items.Any(i => i is "BODY.PEEK[]" or "BODY[]" or "RFC822");

        foreach (var (seq, msg, flags) in selected)
        {
            var sb = new StringBuilder();
            sb.Append("* ").Append(seq).Append(" FETCH (");
            bool first = true;
            void AppendField(string field)
            {
                if (!first) sb.Append(' ');
                first = false;
                sb.Append(field);
            }

            if (wantUid) AppendField($"UID {msg.Uid}");
            if (wantFlags) AppendField($"FLAGS ({string.Join(' ', flags)})");
            if (wantInternalDate)
            {
                string dt = msg.InternalDate.ToUniversalTime().ToString("dd-MMM-yyyy HH:mm:ss +0000", CultureInfo.InvariantCulture);
                AppendField($"INTERNALDATE \"{dt}\"");
            }
            if (wantSize) AppendField($"RFC822.SIZE {msg.RawBytes.Length}");

            MimeMessage? parsed = null;
            if (wantEnvelope || wantBodyStructure) parsed = msg.Parse();

            if (wantEnvelope && parsed is not null)
            {
                AppendField($"ENVELOPE {FormatEnvelope(parsed)}");
            }
            if (wantBodyStructure && parsed is not null)
            {
                AppendField($"BODYSTRUCTURE {FormatBodyStructure(parsed.Body)}");
            }

            if (wantBodyFull)
            {
                if (!first) sb.Append(' ');
                sb.Append("BODY[] {").Append(msg.RawBytes.Length).Append("}\r\n");
                byte[] headerBytes = Encoding.ASCII.GetBytes(sb.ToString());
                await stream.WriteAsync(headerBytes, ct).ConfigureAwait(false);
                await stream.WriteAsync(msg.RawBytes, ct).ConfigureAwait(false);
                await stream.WriteAsync(Encoding.ASCII.GetBytes(")\r\n"), ct).ConfigureAwait(false);
            }
            else
            {
                sb.Append(")\r\n");
                await stream.WriteAsync(Encoding.ASCII.GetBytes(sb.ToString()), ct).ConfigureAwait(false);
            }
        }

        await stream.FlushAsync(ct).ConfigureAwait(false);
        await WriteLineAsync(stream, $"{tag} OK FETCH completed", ct).ConfigureAwait(false);
    }

    private async Task HandleSearchAsync(Stream stream, string tag, string? selectedFolder, List<string> args, bool byUid, CancellationToken ct)
    {
        if (selectedFolder is null)
        {
            await WriteLineAsync(stream, $"{tag} BAD No folder selected", ct).ConfigureAwait(false);
            return;
        }

        // Flatten parenthesized sub-expressions and skip CHARSET <cs>
        var tokens = TokenizeSearchArgs(args);
        int pos = 0;
        if (pos + 1 < tokens.Count && tokens[pos].Equals("CHARSET", StringComparison.OrdinalIgnoreCase))
        {
            pos += 2;
        }

        Func<StoredImapMessage, MimeMessage, bool> predicate = ParseSearchConjunction(tokens, ref pos);

        List<uint> results = [];
        lock (_storeLock)
        {
            if (_folders.TryGetValue(selectedFolder, out var folder))
            {
                for (int i = 0; i < folder.Messages.Count; i++)
                {
                    var m = folder.Messages[i];
                    using var parsed = m.Parse();
                    if (predicate(m, parsed))
                    {
                        results.Add(byUid ? m.Uid : (uint)(i + 1));
                    }
                }
            }
        }

        string line = results.Count > 0 ? $"* SEARCH {string.Join(' ', results)}" : "* SEARCH";
        await WriteLineAsync(stream, line, ct).ConfigureAwait(false);
        await WriteLineAsync(stream, $"{tag} OK SEARCH completed", ct).ConfigureAwait(false);
    }

    private static List<string> TokenizeSearchArgs(List<string> args)
    {
        var result = new List<string>();
        foreach (string a in args)
        {
            if (a.StartsWith('(') && a.EndsWith(')') && a.Length >= 2)
            {
                result.Add("(");
                result.AddRange(ParseSimpleArgTokens(a[1..^1]));
                result.Add(")");
            }
            else
            {
                result.Add(a);
            }
        }
        return result;
    }

    private static Func<StoredImapMessage, MimeMessage, bool> ParseSearchConjunction(List<string> tokens, ref int pos)
    {
        var preds = new List<Func<StoredImapMessage, MimeMessage, bool>>();
        while (pos < tokens.Count && tokens[pos] != ")")
        {
            preds.Add(ParseSearchTerm(tokens, ref pos));
        }
        return preds.Count switch
        {
            0 => (_, _) => true,
            1 => preds[0],
            _ => (m, parsed) => preds.All(p => p(m, parsed))
        };
    }

    private static Func<StoredImapMessage, MimeMessage, bool> ParseSearchTerm(List<string> tokens, ref int pos)
    {
        string tok = tokens[pos++];
        if (tok == "(")
        {
            var inner = ParseSearchConjunction(tokens, ref pos);
            if (pos < tokens.Count && tokens[pos] == ")") pos++;
            return inner;
        }

        string upper = tok.ToUpperInvariant();
        switch (upper)
        {
            case "ALL":
                return (_, _) => true;
            case "SEEN":
                return (m, _) => m.Flags.Contains(@"\Seen");
            case "UNSEEN":
                return (m, _) => !m.Flags.Contains(@"\Seen");
            case "FLAGGED":
                return (m, _) => m.Flags.Contains(@"\Flagged");
            case "UNFLAGGED":
                return (m, _) => !m.Flags.Contains(@"\Flagged");
            case "DELETED":
                return (m, _) => m.Flags.Contains(@"\Deleted");
            case "NOT":
                var neg = ParseSearchTerm(tokens, ref pos);
                return (m, p) => !neg(m, p);
            case "OR":
                var left = ParseSearchTerm(tokens, ref pos);
                var right = ParseSearchTerm(tokens, ref pos);
                return (m, p) => left(m, p) || right(m, p);
            case "SUBJECT":
                string subj = pos < tokens.Count ? tokens[pos++] : string.Empty;
                return (_, p) => (p.Subject ?? string.Empty).Contains(subj, StringComparison.OrdinalIgnoreCase);
            case "FROM":
                string from = pos < tokens.Count ? tokens[pos++] : string.Empty;
                return (_, p) => p.From.ToString().Contains(from, StringComparison.OrdinalIgnoreCase);
            case "TO":
                string to = pos < tokens.Count ? tokens[pos++] : string.Empty;
                return (_, p) => p.To.ToString().Contains(to, StringComparison.OrdinalIgnoreCase);
            case "BODY":
            case "TEXT":
                string body = pos < tokens.Count ? tokens[pos++] : string.Empty;
                return (m, p) =>
                    (p.TextBody ?? string.Empty).Contains(body, StringComparison.OrdinalIgnoreCase) ||
                    (p.HtmlBody ?? string.Empty).Contains(body, StringComparison.OrdinalIgnoreCase) ||
                    Encoding.UTF8.GetString(m.RawBytes).Contains(body, StringComparison.OrdinalIgnoreCase);
            case "HEADER":
                string hdrName = pos < tokens.Count ? tokens[pos++] : string.Empty;
                string hdrVal = pos < tokens.Count ? tokens[pos++] : string.Empty;
                return (_, p) => (p.Headers[hdrName] ?? string.Empty).Contains(hdrVal, StringComparison.OrdinalIgnoreCase);
            default:
                return (_, _) => true;
        }
    }

    private async Task HandleStoreAsync(Stream stream, string tag, string? selectedFolder, List<string> args, bool byUid, CancellationToken ct)
    {
        if (selectedFolder is null || args.Count < 3)
        {
            await WriteLineAsync(stream, $"{tag} BAD Invalid STORE", ct).ConfigureAwait(false);
            return;
        }

        string setSpec = args[0];
        string op = args[1].ToUpperInvariant();
        bool silent = op.EndsWith(".SILENT", StringComparison.Ordinal);
        var flagList = args[2].Trim('(', ')').Split(' ', StringSplitOptions.RemoveEmptyEntries);

        var updates = new List<(int Seq, uint Uid, string Flags)>();
        lock (_storeLock)
        {
            if (_folders.TryGetValue(selectedFolder, out var folder))
            {
                foreach (var (seq, msg) in ResolveMessageSet(folder, setSpec, byUid))
                {
                    if (op.StartsWith("+FLAGS", StringComparison.Ordinal))
                    {
                        foreach (string f in flagList) msg.Flags.Add(f);
                    }
                    else if (op.StartsWith("-FLAGS", StringComparison.Ordinal))
                    {
                        foreach (string f in flagList) msg.Flags.Remove(f);
                    }
                    else
                    {
                        msg.Flags.Clear();
                        foreach (string f in flagList) msg.Flags.Add(f);
                    }
                    updates.Add((seq, msg.Uid, string.Join(' ', msg.Flags)));
                }
            }
        }

        if (!silent)
        {
            foreach (var (seq, uid, flags) in updates)
            {
                await WriteLineAsync(stream, $"* {seq} FETCH (UID {uid} FLAGS ({flags}))", ct).ConfigureAwait(false);
            }
        }

        await WriteLineAsync(stream, $"{tag} OK STORE completed", ct).ConfigureAwait(false);
    }

    private async Task HandleMoveOrCopyAsync(Stream stream, string tag, string? selectedFolder, List<string> args, bool move, CancellationToken ct)
    {
        if (selectedFolder is null || args.Count < 2)
        {
            await WriteLineAsync(stream, $"{tag} BAD Invalid {(move ? "MOVE" : "COPY")}", ct).ConfigureAwait(false);
            return;
        }

        string setSpec = args[0];
        string targetName = args[1];
        var expungedSeqs = new List<int>();
        var srcUids = new List<uint>();
        var dstUids = new List<uint>();

        lock (_storeLock)
        {
            if (!_folders.TryGetValue(selectedFolder, out var src) || !_folders.TryGetValue(targetName, out var dst))
            {
                expungedSeqs = null!;
            }
            else
            {
                var matches = ResolveMessageSet(src, setSpec, byUid: true);
                foreach (var (seq, msg) in matches)
                {
                    uint newUid = dst.NextUid++;
                    var copy = new StoredImapMessage
                    {
                        Uid = newUid,
                        RawBytes = msg.RawBytes,
                        InternalDate = msg.InternalDate
                    };
                    foreach (string fl in msg.Flags) copy.Flags.Add(fl);
                    dst.Messages.Add(copy);
                    srcUids.Add(msg.Uid);
                    dstUids.Add(newUid);
                    if (move) expungedSeqs.Add(seq);
                }

                if (move)
                {
                    foreach (int seq in expungedSeqs.OrderByDescending(x => x))
                    {
                        src.Messages.RemoveAt(seq - 1);
                    }
                }
            }
        }

        if (expungedSeqs is null)
        {
            await WriteLineAsync(stream, $"{tag} NO Folder not found", ct).ConfigureAwait(false);
            return;
        }

        foreach (int seq in expungedSeqs.OrderByDescending(x => x))
        {
            await WriteLineAsync(stream, $"* {seq} EXPUNGE", ct).ConfigureAwait(false);
        }

        string copyUid = srcUids.Count > 0 ? $" [COPYUID 1 {string.Join(',', srcUids)} {string.Join(',', dstUids)}]" : string.Empty;
        await WriteLineAsync(stream, $"{tag} OK{copyUid} {(move ? "MOVE" : "COPY")} completed", ct).ConfigureAwait(false);
    }

    private async Task HandleExpungeAsync(Stream stream, string tag, string? selectedFolder, string? uidSet, CancellationToken ct)
    {
        if (selectedFolder is null)
        {
            await WriteLineAsync(stream, $"{tag} BAD No folder selected", ct).ConfigureAwait(false);
            return;
        }

        var expungedSeqs = new List<int>();
        lock (_storeLock)
        {
            if (_folders.TryGetValue(selectedFolder, out var folder))
            {
                HashSet<uint>? allowedUids = uidSet is null
                    ? null
                    : ResolveMessageSet(folder, uidSet, byUid: true).Select(x => x.Msg.Uid).ToHashSet();

                for (int i = folder.Messages.Count - 1; i >= 0; i--)
                {
                    var m = folder.Messages[i];
                    if (m.Flags.Contains(@"\Deleted") && (allowedUids is null || allowedUids.Contains(m.Uid)))
                    {
                        folder.Messages.RemoveAt(i);
                        expungedSeqs.Add(i + 1);
                    }
                }
            }
        }

        foreach (int seq in expungedSeqs)
        {
            await WriteLineAsync(stream, $"* {seq} EXPUNGE", ct).ConfigureAwait(false);
        }

        await WriteLineAsync(stream, $"{tag} OK EXPUNGE completed", ct).ConfigureAwait(false);
    }

    private static List<(int Seq, StoredImapMessage Msg)> ResolveMessageSet(StoredImapFolder folder, string spec, bool byUid)
    {
        var result = new List<(int Seq, StoredImapMessage Msg)>();
        if (folder.Messages.Count == 0) return result;

        uint maxVal = byUid ? folder.Messages.Max(m => m.Uid) : (uint)folder.Messages.Count;
        var ranges = new List<(uint Start, uint End)>();
        foreach (string part in spec.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            int colon = part.IndexOf(':');
            if (colon < 0)
            {
                uint v = part == "*" ? maxVal : uint.TryParse(part, out uint parsed) ? parsed : 0;
                if (v > 0) ranges.Add((v, v));
            }
            else
            {
                string a = part[..colon];
                string b = part[(colon + 1)..];
                uint start = a == "*" ? maxVal : uint.TryParse(a, out uint ps) ? ps : 0;
                uint end = b == "*" ? maxVal : uint.TryParse(b, out uint pe) ? pe : 0;
                if (start > end) (start, end) = (end, start);
                if (end > 0) ranges.Add((start, end));
            }
        }

        for (int i = 0; i < folder.Messages.Count; i++)
        {
            uint key = byUid ? folder.Messages[i].Uid : (uint)(i + 1);
            if (ranges.Any(r => key >= r.Start && key <= r.End))
            {
                result.Add((i + 1, folder.Messages[i]));
            }
        }
        return result;
    }

    private static string FormatEnvelope(MimeMessage msg)
    {
        string date = msg.Date != DateTimeOffset.MinValue
            ? Quote(msg.Date.ToUniversalTime().ToString("ddd, dd MMM yyyy HH:mm:ss +0000", CultureInfo.InvariantCulture))
            : "NIL";
        string subject = string.IsNullOrEmpty(msg.Subject) ? "NIL" : Quote(msg.Subject);
        string from = FormatAddressList(msg.From);
        string sender = msg.Sender is not null ? FormatAddressList([msg.Sender]) : from;
        string replyTo = msg.ReplyTo.Count > 0 ? FormatAddressList(msg.ReplyTo) : from;
        string to = FormatAddressList(msg.To);
        string cc = FormatAddressList(msg.Cc);
        string bcc = FormatAddressList(msg.Bcc);
        string inReplyTo = string.IsNullOrEmpty(msg.InReplyTo) ? "NIL" : Quote(msg.InReplyTo);
        string messageId = string.IsNullOrEmpty(msg.MessageId) ? "NIL" : Quote($"<{msg.MessageId.Trim('<', '>')}>");
        return $"({date} {subject} {from} {sender} {replyTo} {to} {cc} {bcc} {inReplyTo} {messageId})";
    }

    private static string FormatAddressList(IEnumerable<InternetAddress> addrs)
    {
        var mailboxes = addrs.OfType<MailboxAddress>().ToList();
        if (mailboxes.Count == 0) return "NIL";
        var parts = new List<string>(mailboxes.Count);
        foreach (var mb in mailboxes)
        {
            string name = string.IsNullOrEmpty(mb.Name) ? "NIL" : Quote(mb.Name);
            int at = mb.Address.IndexOf('@');
            string user = at > 0 ? mb.Address[..at] : mb.Address;
            string host = at > 0 && at + 1 < mb.Address.Length ? mb.Address[(at + 1)..] : "localhost";
            parts.Add($"({name} NIL {Quote(user)} {Quote(host)})");
        }
        return $"({string.Join(string.Empty, parts)})";
    }

    private static string FormatBodyStructure(MimeEntity? entity)
    {
        if (entity is Multipart mp)
        {
            var sb = new StringBuilder("(");
            foreach (var child in mp)
            {
                sb.Append(FormatBodyStructure(child));
            }
            string sub = (mp.ContentType.MediaSubtype ?? "mixed").ToUpperInvariant();
            string boundary = mp.Boundary ?? "boundary";
            sb.Append(' ').Append(Quote(sub)).Append(" (\"BOUNDARY\" ").Append(Quote(boundary)).Append(") NIL NIL NIL)");
            return sb.ToString();
        }

        if (entity is MimePart part)
        {
            string mediaType = (part.ContentType.MediaType ?? "application").ToUpperInvariant();
            string mediaSub = (part.ContentType.MediaSubtype ?? "octet-stream").ToUpperInvariant();
            var paramPairs = new List<string>();
            if (!string.IsNullOrWhiteSpace(part.ContentType.Charset))
            {
                paramPairs.Add($"\"CHARSET\" {Quote(part.ContentType.Charset)}");
            }
            if (!string.IsNullOrWhiteSpace(part.FileName))
            {
                paramPairs.Add($"\"NAME\" {Quote(part.FileName)}");
            }
            string paramsToken = paramPairs.Count > 0 ? $"({string.Join(' ', paramPairs)})" : "NIL";
            string cid = string.IsNullOrWhiteSpace(part.ContentId) ? "NIL" : Quote($"<{part.ContentId.Trim('<', '>')}>");
            string enc = part.ContentTransferEncoding == ContentEncoding.Base64 ? "BASE64" : "7BIT";

            long octets = 0;
            int lines = 1;
            if (part.Content is not null)
            {
                using var ms = new MemoryStream();
                part.Content.WriteTo(ms);
                octets = ms.Length;
                if (mediaType == "TEXT")
                {
                    lines = Math.Max(1, Encoding.UTF8.GetString(ms.ToArray()).Count(c => c == '\n') + 1);
                }
            }

            string disp = "NIL";
            if (part.ContentDisposition is not null)
            {
                string dType = (part.ContentDisposition.Disposition ?? "attachment").ToUpperInvariant();
                string dParams = !string.IsNullOrWhiteSpace(part.ContentDisposition.FileName)
                    ? $"(\"FILENAME\" {Quote(part.ContentDisposition.FileName)})"
                    : "NIL";
                disp = $"({Quote(dType)} {dParams})";
            }

            if (mediaType == "TEXT")
            {
                return $"({Quote(mediaType)} {Quote(mediaSub)} {paramsToken} {cid} NIL {Quote(enc)} {octets} {lines} NIL {disp} NIL NIL)";
            }

            return $"({Quote(mediaType)} {Quote(mediaSub)} {paramsToken} {cid} NIL {Quote(enc)} {octets} NIL {disp} NIL NIL)";
        }

        return "(\"TEXT\" \"PLAIN\" (\"CHARSET\" \"UTF-8\") NIL NIL \"7BIT\" 0 0 NIL NIL NIL NIL)";
    }

    private static string Quote(string s)
    {
        string escaped = s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", " ").Replace("\n", " ");
        return $"\"{escaped}\"";
    }

    private sealed record ImapCommand(string Tag, string Verb, List<string> Args, byte[]? LiteralBytes);

    private static async Task<ImapCommand?> ReadCommandAsync(Stream stream, CancellationToken ct)
    {
        string? firstLine = await ReadLineAsync(stream, ct).ConfigureAwait(false);
        if (firstLine is null) return null;

        var fullTokens = new List<string>();
        byte[]? appendLiteral = null;

        string currentLine = firstLine;
        while (true)
        {
            // Check if current line ends with a literal specifier {N} or {N+}
            if (TryExtractTrailingLiteral(currentLine, out string beforeLiteral, out int literalLen, out bool nonSync))
            {
                fullTokens.AddRange(ParseSimpleArgTokens(beforeLiteral));
                if (!nonSync)
                {
                    await WriteLineAsync(stream, "+ Ready for literal data", ct).ConfigureAwait(false);
                }

                byte[] buf = new byte[literalLen];
                int read = 0;
                while (read < literalLen)
                {
                    int n = await stream.ReadAsync(buf.AsMemory(read, literalLen - read), ct).ConfigureAwait(false);
                    if (n == 0) return null;
                    read += n;
                }

                if (fullTokens.Count >= 2 && fullTokens[1].Equals("APPEND", StringComparison.OrdinalIgnoreCase))
                {
                    appendLiteral = buf;
                    // Consume trailing CRLF after APPEND literal
                    await ReadLineAsync(stream, ct).ConfigureAwait(false);
                    break;
                }
                else
                {
                    fullTokens.Add(Encoding.UTF8.GetString(buf));
                    string? nextLine = await ReadLineAsync(stream, ct).ConfigureAwait(false);
                    if (nextLine is null) break;
                    currentLine = nextLine;
                    continue;
                }
            }
            else
            {
                fullTokens.AddRange(ParseSimpleArgTokens(currentLine));
                break;
            }
        }

        if (fullTokens.Count < 2) return null;
        return new ImapCommand(fullTokens[0], fullTokens[1], fullTokens.Skip(2).ToList(), appendLiteral);
    }

    private static bool TryExtractTrailingLiteral(string line, out string before, out int len, out bool nonSync)
    {
        before = line;
        len = 0;
        nonSync = false;

        string trimmed = line.TrimEnd();
        if (!trimmed.EndsWith('}')) return false;
        int open = trimmed.LastIndexOf('{');
        if (open < 0) return false;

        string inner = trimmed[(open + 1)..^1];
        if (inner.EndsWith('+'))
        {
            nonSync = true;
            inner = inner[..^1];
        }
        if (!int.TryParse(inner, out len) || len < 0) return false;
        before = trimmed[..open];
        return true;
    }

    private static List<string> ParseSimpleArgTokens(string line)
    {
        var tokens = new List<string>();
        int i = 0;
        while (i < line.Length)
        {
            while (i < line.Length && line[i] == ' ') i++;
            if (i >= line.Length) break;

            if (line[i] == '"')
            {
                i++;
                var sb = new StringBuilder();
                while (i < line.Length && line[i] != '"')
                {
                    if (line[i] == '\\' && i + 1 < line.Length) i++;
                    sb.Append(line[i++]);
                }
                if (i < line.Length && line[i] == '"') i++;
                tokens.Add(sb.ToString());
            }
            else if (line[i] == '(')
            {
                int depth = 0;
                int start = i;
                while (i < line.Length)
                {
                    if (line[i] == '(') depth++;
                    else if (line[i] == ')')
                    {
                        depth--;
                        if (depth == 0)
                        {
                            i++;
                            break;
                        }
                    }
                    i++;
                }
                tokens.Add(line[start..i]);
            }
            else
            {
                int start = i;
                while (i < line.Length && line[i] != ' ') i++;
                tokens.Add(line[start..i]);
            }
        }
        return tokens;
    }

    private static async Task<string?> ReadLineAsync(Stream stream, CancellationToken ct)
    {
        var bytes = new List<byte>(128);
        byte[] one = new byte[1];
        while (true)
        {
            int n = await stream.ReadAsync(one, ct).ConfigureAwait(false);
            if (n == 0)
            {
                return bytes.Count == 0 ? null : Encoding.UTF8.GetString(bytes.ToArray()).TrimEnd('\r');
            }
            if (one[0] == (byte)'\n')
            {
                return Encoding.UTF8.GetString(bytes.ToArray()).TrimEnd('\r');
            }
            bytes.Add(one[0]);
        }
    }

    private static async Task WriteLineAsync(Stream stream, string line, CancellationToken ct)
    {
        byte[] data = Encoding.ASCII.GetBytes(line + "\r\n");
        await stream.WriteAsync(data, ct).ConfigureAwait(false);
        await stream.FlushAsync(ct).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        await _cts.CancelAsync().ConfigureAwait(false);
        _listener.Stop();
        try { await _acceptLoop.ConfigureAwait(false); } catch { }
        _cts.Dispose();
    }
}

internal sealed record ReceivedSmtpMessage(string MailFrom, IReadOnlyList<string> RcptTo, byte[] RawMime);

/// <summary>
/// Lightweight in-memory loopback ESMTP server for deterministic MailKit send tests.
/// </summary>
internal sealed class LoopbackSmtpServer : IAsyncDisposable
{
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _acceptLoop;
    private readonly string _expectedUser;
    private readonly string _expectedPassword;

    public int Port { get; }
    public ConcurrentQueue<ReceivedSmtpMessage> ReceivedMessages { get; } = new();

    public LoopbackSmtpServer(string expectedUser = "alice@example.com", string expectedPassword = "correct-password")
    {
        _expectedUser = expectedUser;
        _expectedPassword = expectedPassword;

        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _acceptLoop = Task.Run(() => AcceptLoopAsync(_cts.Token));
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(ct).ConfigureAwait(false);
            }
            catch
            {
                break;
            }
            _ = Task.Run(() => HandleClientAsync(client, ct), ct);
        }
    }

    private async Task HandleClientAsync(TcpClient tcp, CancellationToken ct)
    {
        using (tcp)
        {
            tcp.NoDelay = true;
            using var stream = tcp.GetStream();
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
            using var writer = new StreamWriter(stream, new ASCIIEncoding(), leaveOpen: true) { NewLine = "\r\n", AutoFlush = true };

            try
            {
                await writer.WriteLineAsync("220 loopback.smtp ESMTP ready").ConfigureAwait(false);

                string mailFrom = string.Empty;
                var rcptTo = new List<string>();

                while (!ct.IsCancellationRequested)
                {
                    string? line = await reader.ReadLineAsync(ct).ConfigureAwait(false);
                    if (line is null) break;

                    if (line.StartsWith("EHLO", StringComparison.OrdinalIgnoreCase) ||
                        line.StartsWith("HELO", StringComparison.OrdinalIgnoreCase))
                    {
                        await writer.WriteLineAsync("250-loopback.smtp").ConfigureAwait(false);
                        await writer.WriteLineAsync("250-AUTH PLAIN").ConfigureAwait(false);
                        await writer.WriteLineAsync("250-SIZE 52428800").ConfigureAwait(false);
                        await writer.WriteLineAsync("250 8BITMIME").ConfigureAwait(false);
                    }
                    else if (line.StartsWith("AUTH PLAIN", StringComparison.OrdinalIgnoreCase))
                    {
                        string b64 = line.Length > 10 ? line[10..].Trim() : string.Empty;
                        if (string.IsNullOrEmpty(b64))
                        {
                            await writer.WriteLineAsync("334 ").ConfigureAwait(false);
                            b64 = (await reader.ReadLineAsync(ct).ConfigureAwait(false) ?? string.Empty).Trim();
                        }

                        string decoded = Encoding.UTF8.GetString(Convert.FromBase64String(b64));
                        string[] parts = decoded.Split('\0');
                        string user = parts.Length >= 2 ? parts[^2] : string.Empty;
                        string pass = parts.Length >= 1 ? parts[^1] : string.Empty;

                        if (string.Equals(user, _expectedUser, StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(pass, _expectedPassword, StringComparison.Ordinal))
                        {
                            await writer.WriteLineAsync("235 2.7.0 Authentication successful").ConfigureAwait(false);
                        }
                        else
                        {
                            await writer.WriteLineAsync("535 5.7.8 Authentication failed").ConfigureAwait(false);
                        }
                    }
                    else if (line.StartsWith("MAIL FROM:", StringComparison.OrdinalIgnoreCase))
                    {
                        mailFrom = line[10..].Trim();
                        rcptTo.Clear();
                        await writer.WriteLineAsync("250 2.1.0 OK").ConfigureAwait(false);
                    }
                    else if (line.StartsWith("RCPT TO:", StringComparison.OrdinalIgnoreCase))
                    {
                        rcptTo.Add(line[8..].Trim());
                        await writer.WriteLineAsync("250 2.1.5 OK").ConfigureAwait(false);
                    }
                    else if (line.Equals("DATA", StringComparison.OrdinalIgnoreCase))
                    {
                        await writer.WriteLineAsync("354 End data with <CR><LF>.<CR><LF>").ConfigureAwait(false);
                        var sb = new StringBuilder();
                        while (true)
                        {
                            string? dataLine = await reader.ReadLineAsync(ct).ConfigureAwait(false);
                            if (dataLine is null || dataLine == ".") break;
                            if (dataLine.StartsWith("..", StringComparison.Ordinal)) dataLine = dataLine[1..];
                            sb.Append(dataLine).Append("\r\n");
                        }

                        ReceivedMessages.Enqueue(new ReceivedSmtpMessage(mailFrom, rcptTo.ToList(), Encoding.UTF8.GetBytes(sb.ToString())));
                        await writer.WriteLineAsync("250 2.0.0 OK queued").ConfigureAwait(false);
                    }
                    else if (line.Equals("RSET", StringComparison.OrdinalIgnoreCase))
                    {
                        mailFrom = string.Empty;
                        rcptTo.Clear();
                        await writer.WriteLineAsync("250 2.0.0 OK").ConfigureAwait(false);
                    }
                    else if (line.Equals("QUIT", StringComparison.OrdinalIgnoreCase))
                    {
                        await writer.WriteLineAsync("221 2.0.0 Bye").ConfigureAwait(false);
                        break;
                    }
                    else
                    {
                        await writer.WriteLineAsync("250 OK").ConfigureAwait(false);
                    }
                }
            }
            catch
            {
                // Client disconnected
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _cts.CancelAsync().ConfigureAwait(false);
        _listener.Stop();
        try { await _acceptLoop.ConfigureAwait(false); } catch { }
        _cts.Dispose();
    }
}
