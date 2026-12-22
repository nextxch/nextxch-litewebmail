using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Text.Json.Serialization;
using MailKit.Security;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using Nextxch.LiteWebmail.Hubs;
using Nextxch.LiteWebmail.Models;
using Nextxch.LiteWebmail.Options;
using Nextxch.LiteWebmail.Services;

const string CsrfHeaderName = "X-Requested-With";
const string CsrfHeaderValue = "nextxch-litewebmail";

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(k =>
{
    k.AddServerHeader = false;
    k.Limits.MaxRequestBodySize = 55L * 1024 * 1024;
});

builder.Services.Configure<WebmailOptions>(builder.Configuration.GetSection(WebmailOptions.SectionName));
builder.Services.Configure<FormOptions>(o =>
{
    o.MultipartBodyLengthLimit = 55L * 1024 * 1024;
});
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.ForwardLimit = 2;
    // Trust X-Forwarded-* ONLY from loopback and private RFC1918/ULA reverse proxies (nginx/Caddy/Traefik/IIS),
    // preventing internet attackers from spoofing X-Forwarded-For to bypass login brute-force rate limiting.
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
    o.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Loopback, 8));
    o.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.IPv6Loopback, 128));
    o.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("10.0.0.0"), 8));
    o.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("172.16.0.0"), 12));
    o.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("192.168.0.0"), 16));
    o.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("fc00::"), 7));
});

builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
});
builder.Services.AddResponseCompression(o =>
{
    o.EnableForHttps = true;
    o.Providers.Add<BrotliCompressionProvider>();
    o.Providers.Add<GzipCompressionProvider>();
    o.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(["image/svg+xml", "application/manifest+json"]);
});
builder.Services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);

builder.Services.AddSignalR();
builder.Services.AddSingleton<MailServerResolver>();
builder.Services.AddSingleton<EmailHtmlSanitizer>();
builder.Services.AddSingleton<MailSessionStore>();
builder.Services.AddSingleton<ImapMailService>();
builder.Services.AddSingleton<ImapIdleWatcherManager>();
builder.Services.AddHostedService<SessionCleanupBackgroundService>();

var app = builder.Build();
string appVersion = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";

app.UseForwardedHeaders();
app.UseResponseCompression();

// Strict security headers + CSRF protection on all state-changing API routes
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["X-Download-Options"] = "noopen";
    ctx.Response.Headers["X-Frame-Options"] = "SAMEORIGIN";
    ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
    ctx.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";
    ctx.Response.Headers["Content-Security-Policy"] =
        "default-src 'self'; script-src 'self'; worker-src 'self'; manifest-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob: https: http:; connect-src 'self' ws: wss:; frame-src 'self' about: blob: data:; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'self'";

    if (ctx.Request.IsHttps)
    {
        ctx.Response.Headers["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains";
    }

    if (ctx.Request.Path.StartsWithSegments("/hubs", StringComparison.OrdinalIgnoreCase))
    {
        ctx.Response.Headers["Cache-Control"] = "no-store";
        ctx.Response.Headers["Cross-Origin-Resource-Policy"] = "same-origin";
        // Prevent Cross-Site WebSocket Hijacking (CSWSH): enforce exact scheme, host, and port match on hub upgrades/negotiate
        string origin = ctx.Request.Headers.Origin.ToString();
        if (!string.IsNullOrWhiteSpace(origin))
        {
            int requestPort = ctx.Request.Host.Port
                ?? (string.Equals(ctx.Request.Scheme, "https", StringComparison.OrdinalIgnoreCase) ? 443 : 80);
            bool validOrigin = Uri.TryCreate(origin, UriKind.Absolute, out var originUri)
                && (string.Equals(originUri.Scheme, "http", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(originUri.Scheme, "https", StringComparison.OrdinalIgnoreCase))
                && string.IsNullOrEmpty(originUri.UserInfo)
                && string.Equals(originUri.Scheme, ctx.Request.Scheme, StringComparison.OrdinalIgnoreCase)
                && string.Equals(originUri.Host, ctx.Request.Host.Host, StringComparison.OrdinalIgnoreCase)
                && originUri.Port == requestPort;
            if (!validOrigin)
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                await ctx.Response.WriteAsJsonAsync(new { error = "CROSS_ORIGIN_BLOCKED" });
                return;
            }
        }

        // Validate single-use realtime ticket on /negotiate before issuing connection token
        if (ctx.Request.Path.Value?.EndsWith("/negotiate", StringComparison.OrdinalIgnoreCase) == true)
        {
            var store = ctx.RequestServices.GetRequiredService<MailSessionStore>();
            string? ticket = ExtractBearerToken(ctx);
            if (store.ValidateRealtimeTicket(ticket, consume: true) is null)
            {
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }
        }
    }

    if (ctx.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase))
    {
        ctx.Response.Headers["Cache-Control"] = "no-store";
        ctx.Response.Headers["Pragma"] = "no-cache";
        ctx.Response.Headers["Cross-Origin-Resource-Policy"] = "same-origin";

        if (!HttpMethods.IsGet(ctx.Request.Method) && !HttpMethods.IsHead(ctx.Request.Method))
        {
            string hdr = ctx.Request.Headers[CsrfHeaderName].ToString();
            if (!string.Equals(hdr, CsrfHeaderValue, StringComparison.Ordinal))
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                await ctx.Response.WriteAsJsonAsync(new { error = "CSRF_HEADER_REQUIRED" });
                return;
            }
        }
    }

    await next();
});

app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        string p = ctx.Context.Request.Path.Value ?? string.Empty;
        if (p.EndsWith(".html", StringComparison.OrdinalIgnoreCase) ||
            p.Equals("/sw.js", StringComparison.OrdinalIgnoreCase))
        {
            ctx.Context.Response.Headers["Cache-Control"] = "no-cache";
        }
        else if (ctx.Context.Request.Query.ContainsKey("v"))
        {
            ctx.Context.Response.Headers["Cache-Control"] = "public, max-age=31536000, immutable";
        }
        else
        {
            ctx.Context.Response.Headers["Cache-Control"] = "public, max-age=3600";
        }
    }
});

static string? ExtractBearerToken(HttpContext http)
{
    string auth = http.Request.Headers.Authorization.ToString();
    if (auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
    {
        string token = auth[7..].Trim();
        return token.Length > 0 ? token : null;
    }
    return null;
}

static UserMailSession? ResolveSession(HttpContext http, MailSessionStore store)
    => store.TryGet(ExtractBearerToken(http));

static Task NotifyAccountAsync(IHubContext<MailHub> hub, UserMailSession session, string reason, string folder, CancellationToken ct)
    => hub.Clients.Group(session.AccountGroupKey).SendAsync("MailboxChanged", new MailboxEventDto(reason, folder), ct);

static IResult MapMailException(Exception ex, ILogger? logger = null)
{
    if (ex is OperationCanceledException)
    {
        return Results.StatusCode(499);
    }
    if (ex is TimeoutException || ex is IOException { InnerException: System.Net.Sockets.SocketException { SocketErrorCode: System.Net.Sockets.SocketError.TimedOut } })
    {
        return Results.Json(new { error = "MAIL_TIMEOUT", message = "Mail server timed out. Try a more specific search term." }, statusCode: 504);
    }
    if (ex is AuthenticationException)
    {
        return Results.Json(new { error = "AUTH_FAILED", message = "Invalid email or password." }, statusCode: 401);
    }
    if (ex is ArgumentException aex)
    {
        return Results.BadRequest(new { error = "INVALID_INPUT", message = aex.Message });
    }
    if (ex is InvalidOperationException iex)
    {
        return Results.BadRequest(new { error = "INVALID_OPERATION", message = iex.Message });
    }
    if (ex is MailKit.FolderNotFoundException)
    {
        return Results.NotFound(new { error = "FOLDER_NOT_FOUND", message = "Folder not found." });
    }

    // Never leak internal LAN IPs, ports, or raw socket exception details to clients
    logger?.LogWarning(ex, "Mail server operation failed.");
    return Results.Json(new { error = "MAIL_ERROR", message = "Mail server error. Please try again." }, statusCode: 502);
}

app.MapPost("/api/realtime/ticket", (HttpContext http, MailSessionStore sessions) =>
{
    var session = ResolveSession(http, sessions);
    if (session is null) return Results.Unauthorized();
    string ticket = sessions.CreateRealtimeTicket(session);
    return Results.Ok(new { ticket, expiresInSeconds = 30 });
});

// SignalR real-time hub
app.MapHub<MailHub>("/hubs/mail");

// Health check
app.MapGet("/health", () => Results.Ok(new
{
    status = "ok",
    product = "nextxch-litewebmail",
    version = appVersion,
    license = "AGPL-3.0",
    realtime = "signalr+imap-idle"
}));

// Dynamic PWA Web App Manifest (inherits configured BrandTitle)
app.MapGet("/manifest.webmanifest", (HttpContext http, IOptionsMonitor<WebmailOptions> opts) =>
{
    var o = opts.CurrentValue;
    string brand = string.IsNullOrWhiteSpace(o.BrandTitle) ? "nextxch-litewebmail" : o.BrandTitle.Trim();
    string shortName = brand.Length <= 14
        ? brand
        : (brand.Equals("nextxch-litewebmail", StringComparison.OrdinalIgnoreCase) ? "LiteWebmail" : brand[..14].Trim());

    http.Response.Headers["Cache-Control"] = "no-cache";
    return Results.Json(new
    {
        id = "/",
        name = brand,
        short_name = shortName,
        description = "Fast, lightweight IMAP/SMTP webmail",
        start_url = "/",
        scope = "/",
        display = "standalone",
        orientation = "any",
        background_color = "#f4f6f9",
        theme_color = "#ffffff",
        icons = new object[]
        {
            new { src = "/icons/icon-192.png", sizes = "192x192", type = "image/png", purpose = "any" },
            new { src = "/icons/icon-512.png", sizes = "512x512", type = "image/png", purpose = "any" },
            new { src = "/icons/icon-maskable-512.png", sizes = "512x512", type = "image/png", purpose = "maskable" }
        }
    }, contentType: "application/manifest+json; charset=utf-8");
});

// Public UI configuration
app.MapGet("/api/config", (IOptionsMonitor<WebmailOptions> opts) =>
{
    var o = opts.CurrentValue;
    return Results.Ok(new PublicConfigDto(
        BrandTitle: o.BrandTitle,
        DefaultLanguage: o.DefaultLanguage,
        EnableCustomServerInput: o.EnableCustomServerInput,
        MaxAttachmentMb: Math.Clamp(o.MaxAttachmentMb, 1, 50),
        ShowPoweredBy: o.ShowPoweredBy,
        Version: appVersion));
});

// Authentication (per-tab isolated Bearer token; multiple accounts in parallel tabs)
app.MapPost("/api/auth/login", async (
    LoginRequestDto req,
    HttpContext http,
    IOptionsMonitor<WebmailOptions> opts,
    MailServerResolver resolver,
    MailSessionStore sessions,
    ImapMailService mail,
    CancellationToken ct) =>
{
    string email = (req.Email ?? string.Empty).Trim();
    string password = req.Password ?? string.Empty;
    if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
    {
        return Results.BadRequest(new { error = "MISSING_CREDENTIALS", message = "Email and password are required." });
    }

    string clientIp = http.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    if (sessions.IsLoginRateLimited(clientIp, email))
    {
        return Results.Json(
            new { error = "RATE_LIMITED", message = "Too many failed login attempts. Please wait a few minutes." },
            statusCode: StatusCodes.Status429TooManyRequests);
    }

    var o = opts.CurrentValue;
    var (target, resolveError) = await resolver.ResolveAsync(
        email, o, req.CustomImapHost, req.CustomImapPort, req.CustomSmtpHost, req.CustomSmtpPort, ct);
    if (target is null)
    {
        return Results.BadRequest(new { error = "INVALID_SERVER", message = resolveError });
    }

    try
    {
        var imapClient = await mail.ConnectAndAuthenticateAsync(email, password, target, ct);
        sessions.ClearLoginFailures(clientIp, email);

        // Close only any previous session token explicitly passed by this same tab
        string? prevToken = ExtractBearerToken(http);
        if (!string.IsNullOrEmpty(prevToken))
        {
            sessions.Remove(prevToken);
        }

        var session = sessions.Create(email, password, target, imapClient);
        var (used, limit) = await mail.GetQuotaAsync(session, ct);
        return Results.Ok(new LoginResponseDto(session.Token, session.Email, o.BrandTitle, Math.Clamp(o.MaxAttachmentMb, 1, 50), used, limit));
    }
    catch (AuthenticationException)
    {
        sessions.RecordLoginFailure(clientIp, email);
        return Results.Json(new { error = "AUTH_FAILED", message = "Invalid email or password." }, statusCode: 401);
    }
    catch (Exception ex)
    {
        sessions.RecordLoginFailure(clientIp, email);
        app.Logger.LogWarning(ex, "IMAP login connection failed for {Email}.", email);
        return Results.Json(new { error = "CONNECT_FAILED", message = "Unable to connect to the mail server. Please check server settings or try again." }, statusCode: 502);
    }
});

app.MapPost("/api/auth/logout", (HttpContext http, MailSessionStore sessions) =>
{
    string? token = ExtractBearerToken(http);
    if (!string.IsNullOrEmpty(token))
    {
        sessions.Remove(token);
    }
    return Results.Ok(new { ok = true });
});

app.MapGet("/api/auth/ping", (HttpContext http, MailSessionStore sessions) =>
{
    var session = ResolveSession(http, sessions);
    if (session is null) return Results.Unauthorized();
    return Results.Ok(new { ok = true, email = session.Email });
});

app.MapGet("/api/auth/me", async (
    HttpContext http,
    IOptionsMonitor<WebmailOptions> opts,
    MailSessionStore sessions,
    ImapMailService mail,
    CancellationToken ct) =>
{
    var session = ResolveSession(http, sessions);
    if (session is null) return Results.Unauthorized();
    var o = opts.CurrentValue;
    var (used, limit) = await mail.GetQuotaAsync(session, ct);
    return Results.Ok(new SessionInfoDto(session.Email, o.BrandTitle, Math.Clamp(o.MaxAttachmentMb, 1, 50), used, limit));
});

// Folders
app.MapGet("/api/folders", async (HttpContext http, MailSessionStore sessions, ImapMailService mail, CancellationToken ct) =>
{
    var session = ResolveSession(http, sessions);
    if (session is null) return Results.Unauthorized();
    try { return Results.Ok(await mail.GetFoldersAsync(session, ct)); }
    catch (Exception ex) { return MapMailException(ex, app.Logger); }
});

app.MapPost("/api/folders", async (FolderCreateDto req, HttpContext http, MailSessionStore sessions, ImapMailService mail, IHubContext<MailHub> hub, CancellationToken ct) =>
{
    var session = ResolveSession(http, sessions);
    if (session is null) return Results.Unauthorized();
    try
    {
        await mail.CreateFolderAsync(session, req, ct);
        await NotifyAccountAsync(hub, session, "folder_created", req.Name, ct);
        return Results.Ok(new { ok = true });
    }
    catch (Exception ex) { return MapMailException(ex, app.Logger); }
});

app.MapPut("/api/folders/rename", async (FolderRenameDto req, HttpContext http, MailSessionStore sessions, ImapMailService mail, IHubContext<MailHub> hub, CancellationToken ct) =>
{
    var session = ResolveSession(http, sessions);
    if (session is null) return Results.Unauthorized();
    try
    {
        await mail.RenameFolderAsync(session, req, ct);
        await NotifyAccountAsync(hub, session, "folder_renamed", req.NewName, ct);
        return Results.Ok(new { ok = true });
    }
    catch (Exception ex) { return MapMailException(ex, app.Logger); }
});

app.MapPost("/api/folders/delete", async (FolderActionDto req, HttpContext http, MailSessionStore sessions, ImapMailService mail, IHubContext<MailHub> hub, CancellationToken ct) =>
{
    var session = ResolveSession(http, sessions);
    if (session is null) return Results.Unauthorized();
    try
    {
        await mail.DeleteFolderAsync(session, req.FullName, ct);
        await NotifyAccountAsync(hub, session, "folder_deleted", req.FullName, ct);
        return Results.Ok(new { ok = true });
    }
    catch (Exception ex) { return MapMailException(ex, app.Logger); }
});

app.MapPost("/api/folders/subscription", async (FolderSubscriptionDto req, HttpContext http, MailSessionStore sessions, ImapMailService mail, IHubContext<MailHub> hub, CancellationToken ct) =>
{
    var session = ResolveSession(http, sessions);
    if (session is null) return Results.Unauthorized();
    try
    {
        await mail.SetFolderSubscriptionAsync(session, req, ct);
        await NotifyAccountAsync(hub, session, "folder_subscription_changed", req.FullName, ct);
        return Results.Ok(new { ok = true, req.FullName, req.Subscribed });
    }
    catch (Exception ex) { return MapMailException(ex, app.Logger); }
});

app.MapPost("/api/folders/empty", async (FolderActionDto req, HttpContext http, MailSessionStore sessions, ImapMailService mail, IHubContext<MailHub> hub, CancellationToken ct) =>
{
    var session = ResolveSession(http, sessions);
    if (session is null) return Results.Unauthorized();
    try
    {
        await mail.EmptyFolderAsync(session, req.FullName, ct);
        await NotifyAccountAsync(hub, session, "folder_emptied", req.FullName, ct);
        return Results.Ok(new { ok = true });
    }
    catch (Exception ex) { return MapMailException(ex, app.Logger); }
});

// Messages
app.MapGet("/api/messages", async (
    string? folder,
    int? page,
    int? pageSize,
    string? q,
    string? filter,
    string? scope,
    string? sort,
    HttpContext http,
    MailSessionStore sessions,
    ImapMailService mail,
    CancellationToken ct) =>
{
    var session = ResolveSession(http, sessions);
    if (session is null) return Results.Unauthorized();
    try
    {
        return Results.Ok(await mail.GetMessagesAsync(session, folder ?? "INBOX", page ?? 1, pageSize ?? 50, q, filter, ct, scope, sort));
    }
    catch (Exception ex) { return MapMailException(ex, app.Logger); }
});

app.MapGet("/api/messages/detail", async (
    string folder,
    uint uid,
    bool? remoteImages,
    bool? markSeen,
    HttpContext http,
    MailSessionStore sessions,
    ImapMailService mail,
    IHubContext<MailHub> hub,
    CancellationToken ct) =>
{
    var session = ResolveSession(http, sessions);
    if (session is null) return Results.Unauthorized();
    try
    {
        var detail = await mail.GetMessageDetailAsync(session, folder, uid, remoteImages ?? false, markSeen ?? true, ct);
        if (detail is null) return Results.NotFound();
        if (markSeen ?? true)
        {
            await NotifyAccountAsync(hub, session, "message_read", folder, ct);
        }
        return Results.Ok(detail);
    }
    catch (Exception ex) { return MapMailException(ex, app.Logger); }
});

app.MapGet("/api/messages/attachment", async (
    string folder,
    uint uid,
    int index,
    HttpContext http,
    MailSessionStore sessions,
    ImapMailService mail,
    CancellationToken ct) =>
{
    var session = ResolveSession(http, sessions);
    if (session is null) return Results.Unauthorized();
    try
    {
        var att = await mail.DownloadAttachmentAsync(session, folder, uid, index, ct);
        return att is null ? Results.NotFound() : Results.File(att.Value.Data, att.Value.ContentType, att.Value.FileName);
    }
    catch (Exception ex) { return MapMailException(ex, app.Logger); }
});

app.MapGet("/api/messages/attachments.zip", async (
    string folder,
    uint uid,
    HttpContext http,
    MailSessionStore sessions,
    ImapMailService mail,
    CancellationToken ct) =>
{
    var session = ResolveSession(http, sessions);
    if (session is null) return Results.Unauthorized();
    try
    {
        var zip = await mail.DownloadAllAttachmentsZipAsync(session, folder, uid, ct);
        return zip is null ? Results.NotFound() : Results.File(zip.Value.ZipBytes, "application/zip", zip.Value.ZipFileName);
    }
    catch (Exception ex) { return MapMailException(ex, app.Logger); }
});

app.MapGet("/api/messages/raw", async (
    string folder,
    uint uid,
    HttpContext http,
    MailSessionStore sessions,
    ImapMailService mail,
    CancellationToken ct) =>
{
    var session = ResolveSession(http, sessions);
    if (session is null) return Results.Unauthorized();
    try
    {
        var eml = await mail.DownloadRawEmlAsync(session, folder, uid, ct);
        return eml is null ? Results.NotFound() : Results.File(eml.Value.EmlBytes, "message/rfc822", eml.Value.FileName);
    }
    catch (Exception ex) { return MapMailException(ex, app.Logger); }
});

app.MapPost("/api/messages/flags", async (BulkFlagsDto req, HttpContext http, MailSessionStore sessions, ImapMailService mail, IHubContext<MailHub> hub, CancellationToken ct) =>
{
    var session = ResolveSession(http, sessions);
    if (session is null) return Results.Unauthorized();
    try
    {
        await mail.SetFlagsAsync(session, req, ct);
        await NotifyAccountAsync(hub, session, "flags_updated", req.Folder, ct);
        return Results.Ok(new { ok = true });
    }
    catch (Exception ex) { return MapMailException(ex, app.Logger); }
});

app.MapPost("/api/messages/move", async (MoveMessagesDto req, HttpContext http, MailSessionStore sessions, ImapMailService mail, IHubContext<MailHub> hub, CancellationToken ct) =>
{
    var session = ResolveSession(http, sessions);
    if (session is null) return Results.Unauthorized();
    try
    {
        await mail.MoveMessagesAsync(session, req, ct);
        await NotifyAccountAsync(hub, session, "messages_moved", req.Folder, ct);
        return Results.Ok(new { ok = true });
    }
    catch (Exception ex) { return MapMailException(ex, app.Logger); }
});

app.MapPost("/api/messages/delete", async (BulkDeleteDto req, HttpContext http, MailSessionStore sessions, ImapMailService mail, IHubContext<MailHub> hub, CancellationToken ct) =>
{
    var session = ResolveSession(http, sessions);
    if (session is null) return Results.Unauthorized();
    try
    {
        await mail.DeleteMessagesAsync(session, req, ct);
        await NotifyAccountAsync(hub, session, "messages_deleted", req.Folder, ct);
        return Results.Ok(new { ok = true });
    }
    catch (Exception ex) { return MapMailException(ex, app.Logger); }
});

app.MapPost("/api/messages/send", async (
    HttpContext http,
    IOptionsMonitor<WebmailOptions> opts,
    MailSessionStore sessions,
    ImapMailService mail,
    IHubContext<MailHub> hub,
    CancellationToken ct) =>
{
    var session = ResolveSession(http, sessions);
    if (session is null) return Results.Unauthorized();

    if (!http.Request.HasFormContentType)
    {
        return Results.BadRequest(new { error = "FORM_REQUIRED", message = "multipart/form-data is required." });
    }

    var form = await http.Request.ReadFormAsync(ct);
    string to = form["to"].ToString();
    string cc = form["cc"].ToString();
    string bcc = form["bcc"].ToString();
    string subject = form["subject"].ToString();
    string htmlBody = form["htmlBody"].ToString();
    string textBody = form["textBody"].ToString();
    string displayName = form["displayName"].ToString();
    string inReplyTo = form["inReplyTo"].ToString();
    string replyFolder = form["replyFolder"].ToString();
    uint? replyUid = uint.TryParse(form["replyUid"].ToString(), out uint ru) ? ru : null;
    uint? draftUid = uint.TryParse(form["draftUid"].ToString(), out uint du) ? du : null;
    bool isDraft = string.Equals(form["isDraft"].ToString(), "true", StringComparison.OrdinalIgnoreCase);
    string sentFolder = form["sentFolder"].ToString();
    string draftsFolder = form["draftsFolder"].ToString();
    string sourceFolder = form["sourceFolder"].ToString();
    uint? sourceUid = uint.TryParse(form["sourceUid"].ToString(), out uint su) ? su : null;
    var sourceAttIndices = ImapMailService.ParseAttachmentIndices(form["sourceAttachmentIndices"].ToString());

    long maxBytes = Math.Clamp(opts.CurrentValue.MaxAttachmentMb, 1, 50) * 1024L * 1024L;
    long totalBytes = 0;
    var attachments = new List<(string FileName, string ContentType, byte[] Content)>();

    foreach (var file in form.Files)
    {
        if (file.Length <= 0) continue;
        totalBytes += file.Length;
        if (totalBytes > maxBytes)
        {
            return Results.BadRequest(new { error = "ATTACHMENT_TOO_LARGE", message = $"Total attachments exceed {opts.CurrentValue.MaxAttachmentMb} MB." });
        }

        using var ms = new MemoryStream((int)file.Length);
        await file.CopyToAsync(ms, ct);
        string cleanName = Path.GetFileName(file.FileName);
        if (string.IsNullOrWhiteSpace(cleanName)) cleanName = "attachment";
        attachments.Add((cleanName, file.ContentType ?? "application/octet-stream", ms.ToArray()));
    }

    try
    {
        if (!string.IsNullOrWhiteSpace(sourceFolder) && sourceUid.HasValue && sourceAttIndices.Count > 0)
        {
            long remaining = maxBytes - totalBytes;
            if (remaining <= 0)
            {
                return Results.BadRequest(new { error = "ATTACHMENT_TOO_LARGE", message = $"Total attachments exceed {opts.CurrentValue.MaxAttachmentMb} MB." });
            }

            try
            {
                var carried = await mail.ExtractSourceAttachmentsAsync(session, sourceFolder, sourceUid.Value, sourceAttIndices, remaining, ct);
                if (carried.Count > 0)
                {
                    attachments.InsertRange(0, carried);
                }
            }
            catch (InvalidOperationException)
            {
                return Results.BadRequest(new { error = "ATTACHMENT_TOO_LARGE", message = $"Total attachments exceed {opts.CurrentValue.MaxAttachmentMb} MB." });
            }
        }

        var result = await mail.SendOrSaveDraftAsync(
            session, to, cc, bcc, subject, htmlBody, textBody, displayName,
            inReplyTo, replyFolder, replyUid, draftUid, isDraft, attachments, ct,
            preferredSentFolder: string.IsNullOrWhiteSpace(sentFolder) ? null : sentFolder,
            preferredDraftsFolder: string.IsNullOrWhiteSpace(draftsFolder) ? null : draftsFolder);
        await NotifyAccountAsync(hub, session, isDraft ? "draft_saved" : "message_sent", result.SavedFolder ?? (isDraft ? "Drafts" : "Sent"), ct);
        return Results.Ok(result);
    }
    catch (Exception ex) { return MapMailException(ex, app.Logger); }
});

app.MapGet("/LICENSE", () =>
{
    string path = Path.Combine(AppContext.BaseDirectory, "LICENSE");
    return File.Exists(path)
        ? Results.File(path, "text/plain; charset=utf-8")
        : Results.NotFound();
});

app.MapGet("/THIRD_PARTY_NOTICES.md", () =>
{
    string path = Path.Combine(AppContext.BaseDirectory, "THIRD_PARTY_NOTICES.md");
    return File.Exists(path)
        ? Results.File(path, "text/plain; charset=utf-8")
        : Results.NotFound();
});

app.Run();

public partial class Program;
