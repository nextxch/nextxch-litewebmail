using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using MimeKit;
using Xunit;

namespace Nextxch.LiteWebmail.Tests;

public sealed class LoopbackMailFlowTests
{
    private const string UserEmail = "alice@example.com";
    private const string UserPass = "s3cr3t-pass";

    private static WebApplicationFactory<Program> CreateFactory(int imapPort, int smtpPort)
        => new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.ConfigureAppConfiguration((_, cfg) =>
            {
                cfg.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["LiteWebmail:ImapHost"] = "127.0.0.1",
                    ["LiteWebmail:ImapPort"] = imapPort.ToString(),
                    ["LiteWebmail:ImapSecurity"] = "None",
                    ["LiteWebmail:SmtpHost"] = "127.0.0.1",
                    ["LiteWebmail:SmtpPort"] = smtpPort.ToString(),
                    ["LiteWebmail:SmtpSecurity"] = "None",
                    ["LiteWebmail:BrandTitle"] = "nextxch-litewebmail"
                });
            });
        });

    private static HttpRequestMessage ApiRequest(HttpMethod method, string url, string? bearerToken = null, object? jsonBody = null)
    {
        var req = new HttpRequestMessage(method, url);
        if (!string.IsNullOrEmpty(bearerToken))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
        }
        if (method != HttpMethod.Get && method != HttpMethod.Head)
        {
            req.Headers.Add("X-Requested-With", "nextxch-litewebmail");
        }
        if (jsonBody is not null)
        {
            req.Content = JsonContent.Create(jsonBody);
        }
        return req;
    }

    private static MimeMessage BuildSampleMessage(
        string from,
        string to,
        string subject,
        string htmlBody,
        string textBody,
        DateTimeOffset date,
        params (string FileName, string ContentType, byte[] Data)[] attachments)
    {
        var msg = new MimeMessage();
        msg.From.Add(new MailboxAddress("Sender", from));
        msg.To.Add(new MailboxAddress("Alice", to));
        msg.Subject = subject;
        msg.Date = date;
        msg.MessageId = $"<{Guid.NewGuid():N}@example.com>";

        var builder = new BodyBuilder
        {
            HtmlBody = htmlBody,
            TextBody = textBody
        };
        foreach (var (fn, ct, data) in attachments)
        {
            builder.Attachments.Add(fn, data, ContentType.Parse(ct));
        }
        msg.Body = builder.ToMessageBody();
        return msg;
    }

    [Fact]
    public async Task Login_ValidationBadCredentialsAndRateLimit_EnforcedEndToEnd()
    {
        await using var imap = new LoopbackImapServer(UserEmail, UserPass);
        await using var smtp = new LoopbackSmtpServer(UserEmail, UserPass);
        await using var factory = CreateFactory(imap.Port, smtp.Port);
        using var client = factory.CreateClient();

        // 400 MISSING_CREDENTIALS
        using (var req = ApiRequest(HttpMethod.Post, "/api/auth/login", jsonBody: new { email = "", password = "" }))
        {
            var resp = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            Assert.Equal("MISSING_CREDENTIALS", doc.RootElement.GetProperty("error").GetString());
        }

        // 400 INVALID_SERVER (invalid email syntax)
        using (var req = ApiRequest(HttpMethod.Post, "/api/auth/login", jsonBody: new { email = "not-an-email", password = "pw" }))
        {
            var resp = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            Assert.Equal("INVALID_SERVER", doc.RootElement.GetProperty("error").GetString());
        }

        // 10 bad passwords -> 401 AUTH_FAILED, 11th -> 429 RATE_LIMITED
        const string bruteEmail = "alice@example.com";
        for (int i = 0; i < 10; i++)
        {
            using var req = ApiRequest(HttpMethod.Post, "/api/auth/login", jsonBody: new { email = bruteEmail, password = "wrong" });
            var resp = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            Assert.Equal("AUTH_FAILED", doc.RootElement.GetProperty("error").GetString());
        }

        using (var req = ApiRequest(HttpMethod.Post, "/api/auth/login", jsonBody: new { email = bruteEmail, password = UserPass }))
        {
            var resp = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.TooManyRequests, resp.StatusCode);
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            Assert.Equal("RATE_LIMITED", doc.RootElement.GetProperty("error").GetString());
        }
    }

    [Fact]
    public async Task FullMailboxLifecycle_FoldersMessagesSearchDownloadsSendRealtimeTicketAndLogout()
    {
        await using var imap = new LoopbackImapServer(UserEmail, UserPass);
        await using var smtp = new LoopbackSmtpServer(UserEmail, UserPass);

        byte[] pdfBytes = Encoding.ASCII.GetBytes("%PDF-1.4 sample invoice payload");
        byte[] htmlAttBytes = Encoding.UTF8.GetBytes("<html><body><script>alert(1)</script></body></html>");

        uint invoiceUid = imap.SeedMessage(
            "INBOX",
            BuildSampleMessage(
                "billing@vendor.example",
                UserEmail,
                "Invoice 2026-001",
                "<div><p>Please pay invoice 2026-001.</p><script>evil()</script></div>",
                "Please pay invoice 2026-001. SecretBodyTokenXYZ",
                new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero),
                ("invoice.pdf", "application/pdf", pdfBytes),
                ("sneaky.html", "text/html", htmlAttBytes)),
            new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero));

        uint newsletterUid = imap.SeedMessage(
            "INBOX",
            BuildSampleMessage(
                "news@digest.example",
                UserEmail,
                "Weekly Digest",
                "<p>Weekly summary</p>",
                "Weekly summary",
                new DateTimeOffset(2026, 12, 19, 8, 0, 0, TimeSpan.Zero)),
            new DateTimeOffset(2026, 12, 19, 8, 0, 0, TimeSpan.Zero),
            @"\Seen");

        await using var factory = CreateFactory(imap.Port, smtp.Port);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        // 1. Valid login
        string token;
        using (var req = ApiRequest(HttpMethod.Post, "/api/auth/login", jsonBody: new { email = UserEmail, password = UserPass }))
        {
            var resp = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            token = doc.RootElement.GetProperty("token").GetString()!;
            Assert.False(string.IsNullOrWhiteSpace(token));
            Assert.Equal(UserEmail, doc.RootElement.GetProperty("email").GetString());
            Assert.Equal(1024L * 1024L, doc.RootElement.GetProperty("quotaUsedBytes").GetInt64());
            Assert.Equal(102400L * 1024L, doc.RootElement.GetProperty("quotaLimitBytes").GetInt64());
        }

        // 2. Folders list + create/rename/subscription/delete
        using (var req = ApiRequest(HttpMethod.Get, "/api/folders", token))
        {
            var resp = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            var names = doc.RootElement.EnumerateArray().Select(x => x.GetProperty("fullName").GetString()).ToList();
            Assert.Contains("INBOX", names);
            Assert.Contains("Sent", names);
            Assert.Contains("Drafts", names);
            Assert.Contains("Trash", names);
        }

        using (var req = ApiRequest(HttpMethod.Post, "/api/folders", token, new { name = "Work" }))
        {
            Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(req)).StatusCode);
            Assert.True(imap.HasFolder("Work"));
        }

        using (var req = ApiRequest(HttpMethod.Put, "/api/folders/rename", token, new { fullName = "Work", newName = "Projects" }))
        {
            Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(req)).StatusCode);
            Assert.True(imap.HasFolder("Projects"));
        }

        using (var req = ApiRequest(HttpMethod.Post, "/api/folders/subscription", token, new { fullName = "Projects", subscribed = false }))
        {
            Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(req)).StatusCode);
        }

        using (var req = ApiRequest(HttpMethod.Post, "/api/folders/delete", token, new { fullName = "Projects" }))
        {
            Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(req)).StatusCode);
            Assert.False(imap.HasFolder("Projects"));
        }

        // 3. List messages + search (headers & full-text body)
        using (var req = ApiRequest(HttpMethod.Get, "/api/messages?folder=INBOX&page=1&pageSize=25", token))
        {
            var resp = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            Assert.Equal(2, doc.RootElement.GetProperty("totalCount").GetInt32());
            var msgs = doc.RootElement.GetProperty("messages");
            Assert.Equal(2, msgs.GetArrayLength());
            Assert.Equal("Invoice 2026-001", msgs[0].GetProperty("subject").GetString());
            Assert.True(msgs[0].GetProperty("hasAttachments").GetBoolean());
        }

        using (var req = ApiRequest(HttpMethod.Get, "/api/messages?folder=INBOX&q=Invoice&scope=headers", token))
        {
            var resp = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            Assert.Equal(1, doc.RootElement.GetProperty("totalCount").GetInt32());
            Assert.Equal(invoiceUid, doc.RootElement.GetProperty("messages")[0].GetProperty("uid").GetUInt32());
        }

        using (var req = ApiRequest(HttpMethod.Get, "/api/messages?folder=INBOX&q=SecretBodyTokenXYZ&scope=full", token))
        {
            var resp = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            Assert.Equal(1, doc.RootElement.GetProperty("totalCount").GetInt32());
            Assert.Equal(invoiceUid, doc.RootElement.GetProperty("messages")[0].GetProperty("uid").GetUInt32());
        }

        // 4. Detail fetch (sanitizes <script>, extracts attachments, marks Seen)
        using (var req = ApiRequest(HttpMethod.Get, $"/api/messages/detail?folder=INBOX&uid={invoiceUid}&markSeen=true", token))
        {
            var resp = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            Assert.True(doc.RootElement.GetProperty("isSeen").GetBoolean());
            string html = doc.RootElement.GetProperty("htmlBody").GetString()!;
            Assert.Contains("Please pay invoice 2026-001.", html, StringComparison.Ordinal);
            Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(2, doc.RootElement.GetProperty("attachments").GetArrayLength());
        }

        // 5. Attachment download (PDF preserved, HTML neutralized to application/octet-stream) + ZIP + raw .eml
        using (var req = ApiRequest(HttpMethod.Get, $"/api/messages/attachment?folder=INBOX&uid={invoiceUid}&index=0", token))
        {
            var resp = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            Assert.Equal("application/pdf", resp.Content.Headers.ContentType?.MediaType);
            Assert.Equal(pdfBytes, await resp.Content.ReadAsByteArrayAsync());
        }

        using (var req = ApiRequest(HttpMethod.Get, $"/api/messages/attachment?folder=INBOX&uid={invoiceUid}&index=1", token))
        {
            var resp = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            Assert.Equal("application/octet-stream", resp.Content.Headers.ContentType?.MediaType);
            Assert.Equal(htmlAttBytes, await resp.Content.ReadAsByteArrayAsync());
        }

        using (var req = ApiRequest(HttpMethod.Get, $"/api/messages/attachments.zip?folder=INBOX&uid={invoiceUid}", token))
        {
            var resp = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            Assert.Equal("application/zip", resp.Content.Headers.ContentType?.MediaType);
            using var zipMs = new MemoryStream(await resp.Content.ReadAsByteArrayAsync());
            using var archive = new ZipArchive(zipMs, ZipArchiveMode.Read);
            Assert.Equal(2, archive.Entries.Count);
            Assert.Contains(archive.Entries, e => e.Name == "invoice.pdf");
            Assert.Contains(archive.Entries, e => e.Name == "sneaky.html");
        }

        using (var req = ApiRequest(HttpMethod.Get, $"/api/messages/raw?folder=INBOX&uid={invoiceUid}", token))
        {
            var resp = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            Assert.Equal("message/rfc822", resp.Content.Headers.ContentType?.MediaType);
            string rawEml = await resp.Content.ReadAsStringAsync();
            Assert.Contains("Subject: Invoice 2026-001", rawEml, StringComparison.Ordinal);
        }

        // 6. Send email via SMTP + verify Sent copy + save Draft
        using (var form = new MultipartFormDataContent())
        {
            form.Add(new StringContent("bob@partner.example"), "to");
            form.Add(new StringContent("Hello Bob"), "subject");
            form.Add(new StringContent("<p>Hi Bob!</p>"), "htmlBody");
            form.Add(new StringContent("Hi Bob!"), "textBody");
            var attContent = new ByteArrayContent(Encoding.UTF8.GetBytes("hello-attachment"));
            attContent.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
            form.Add(attContent, "files", "note.txt");

            using var req = ApiRequest(HttpMethod.Post, "/api/messages/send", token);
            req.Content = form;
            var resp = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            Assert.True(doc.RootElement.GetProperty("ok").GetBoolean());
            Assert.False(doc.RootElement.GetProperty("savedAsDraft").GetBoolean());

            Assert.True(smtp.ReceivedMessages.TryDequeue(out var sentMsg));
            Assert.Contains(UserEmail, sentMsg!.MailFrom, StringComparison.OrdinalIgnoreCase);
            Assert.Contains(sentMsg.RcptTo, r => r.Contains("bob@partner.example", StringComparison.OrdinalIgnoreCase));
            string sentRaw = Encoding.UTF8.GetString(sentMsg.RawMime);
            Assert.Contains("Subject: Hello Bob", sentRaw, StringComparison.Ordinal);
            Assert.Equal(1, imap.GetMessageCount("Sent"));
        }

        using (var draftForm = new MultipartFormDataContent())
        {
            draftForm.Add(new StringContent("draft@partner.example"), "to");
            draftForm.Add(new StringContent("Draft Subject"), "subject");
            draftForm.Add(new StringContent("Draft body"), "textBody");
            draftForm.Add(new StringContent("true"), "isDraft");

            using var req = ApiRequest(HttpMethod.Post, "/api/messages/send", token);
            req.Content = draftForm;
            var resp = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            Assert.True(doc.RootElement.GetProperty("savedAsDraft").GetBoolean());
            Assert.Equal(1, imap.GetMessageCount("Drafts"));
        }

        // 7. Flags, Move, Delete (soft to Trash + permanent delete)
        using (var req = ApiRequest(HttpMethod.Post, "/api/messages/flags", token, new { folder = "INBOX", uids = new[] { invoiceUid }, flagged = true, seen = false }))
        {
            Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(req)).StatusCode);
        }

        using (var req = ApiRequest(HttpMethod.Get, "/api/messages?folder=INBOX&filter=flagged", token))
        {
            var resp = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            Assert.Equal(1, doc.RootElement.GetProperty("totalCount").GetInt32());
            Assert.Equal(invoiceUid, doc.RootElement.GetProperty("messages")[0].GetProperty("uid").GetUInt32());
            Assert.True(doc.RootElement.GetProperty("messages")[0].GetProperty("isFlagged").GetBoolean());
        }

        using (var req = ApiRequest(HttpMethod.Post, "/api/messages/move", token, new { folder = "INBOX", uids = new[] { newsletterUid }, targetFolder = "Archive" }))
        {
            Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(req)).StatusCode);
            Assert.Equal(1, imap.GetMessageCount("INBOX"));
            Assert.Equal(1, imap.GetMessageCount("Archive"));
        }

        using (var req = ApiRequest(HttpMethod.Post, "/api/messages/delete", token, new { folder = "INBOX", uids = new[] { invoiceUid }, permanent = false }))
        {
            Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(req)).StatusCode);
            Assert.Equal(0, imap.GetMessageCount("INBOX"));
            Assert.Equal(1, imap.GetMessageCount("Trash"));
        }

        // Permanent delete from Trash
        using (var req = ApiRequest(HttpMethod.Post, "/api/messages/delete", token, new { folder = "Trash", uids = new[] { 1u }, permanent = true }))
        {
            Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(req)).StatusCode);
            Assert.Equal(0, imap.GetMessageCount("Trash"));
        }

        // 8. SignalR single-use realtime ticket + /hubs/mail/negotiate
        string realtimeTicket;
        using (var req = ApiRequest(HttpMethod.Post, "/api/realtime/ticket", token))
        {
            var resp = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            realtimeTicket = doc.RootElement.GetProperty("ticket").GetString()!;
            Assert.StartsWith("rt_", realtimeTicket, StringComparison.Ordinal);
        }

        // First negotiate with valid single-use ticket & matching Origin succeeds with 200 OK
        using (var req = new HttpRequestMessage(HttpMethod.Post, "/hubs/mail/negotiate?negotiateVersion=1"))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", realtimeTicket);
            req.Headers.Add("Origin", "http://localhost");
            var resp = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            Assert.False(string.IsNullOrWhiteSpace(doc.RootElement.GetProperty("connectionId").GetString()));
            Assert.True(doc.RootElement.GetProperty("availableTransports").GetArrayLength() > 0);
        }

        // Reusing the same single-use ticket MUST fail with 401 Unauthorized
        using (var req = new HttpRequestMessage(HttpMethod.Post, "/hubs/mail/negotiate?negotiateVersion=1"))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", realtimeTicket);
            req.Headers.Add("Origin", "http://localhost");
            var resp = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
        }

        // 9. Logout revokes session immediately
        using (var req = ApiRequest(HttpMethod.Post, "/api/auth/logout", token))
        {
            var resp = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        }

        using (var req = ApiRequest(HttpMethod.Get, "/api/auth/ping", token))
        {
            var resp = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
        }

        using (var req = ApiRequest(HttpMethod.Get, "/api/folders", token))
        {
            var resp = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
        }
    }
}
