using System.Diagnostics;
using System.IO.Compression;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using MailKit.Security;
using MimeKit;
using Nextxch.LiteWebmail.Options;
using Nextxch.LiteWebmail.Services;
using Xunit;

namespace Nextxch.LiteWebmail.Tests;

public sealed class ImapDownloadBoundsAndSecurityTests
{
    private static string FindWwwRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Nextxch.LiteWebmail.slnx")))
            {
                return Path.Combine(dir.FullName, "src", "Nextxch.LiteWebmail", "wwwroot");
            }
            dir = dir.Parent;
        }
        throw new InvalidOperationException("Could not locate repository root.");
    }

    [Fact]
    public async Task BoundedMemoryStream_EnforcesLimitAcrossAllWritePaths()
    {
        using var ms = new ImapMailService.BoundedMemoryStream(16);
        ms.Write(new byte[10], 0, 10);
        ms.Write(new byte[4].AsSpan());
        ms.WriteByte(0x41);
        await ms.WriteAsync(new byte[1].AsMemory());
        Assert.Equal(16, ms.Length);

        // Every overflow path must fail fast with InvalidOperationException
        Assert.Throws<InvalidOperationException>(() => ms.WriteByte(0x42));
        Assert.Throws<InvalidOperationException>(() => ms.Write(new byte[1], 0, 1));
        Assert.Throws<InvalidOperationException>(() => ms.Write(new byte[1].AsSpan()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => ms.WriteAsync(new byte[1].AsMemory()).AsTask());
        await Assert.ThrowsAsync<InvalidOperationException>(() => ms.WriteAsync(new byte[1], 0, 1, CancellationToken.None));
        Assert.Throws<InvalidOperationException>(() => ms.SetLength(17));
        Assert.Equal(16, ms.Length);
    }

    [Fact]
    public async Task BuildAttachmentsZipAsync_EnforcesBoundedMemoryLimitAndBuildsValidZipWithinLimit()
    {
        // Deterministic incompressible bytes so DEFLATE cannot compress them below the tight test cap
        byte[] payload = new byte[12_000];
        new Random(42).NextBytes(payload);

        var msg = new MimeMessage();
        msg.From.Add(new MailboxAddress("Alice", "alice@example.com"));
        msg.To.Add(new MailboxAddress("Bob", "bob@example.com"));
        msg.Subject = "Large ZIP test";
        var builder = new BodyBuilder { TextBody = "See attachment." };
        builder.Attachments.Add("random.bin", payload, new ContentType("application", "octet-stream"));
        msg.Body = builder.ToMessageBody();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ImapMailService.BuildAttachmentsZipAsync(msg, CancellationToken.None, maxBytes: 4096));
        Assert.Contains("ZIP archive exceeds maximum download size limit", ex.Message, StringComparison.Ordinal);

        // Succeeds cleanly when within limit and preserves exact attachment payload
        byte[]? zipBytes = await ImapMailService.BuildAttachmentsZipAsync(msg, CancellationToken.None, maxBytes: 64_000);
        Assert.NotNull(zipBytes);
        using var zipMs = new MemoryStream(zipBytes);
        using var archive = new ZipArchive(zipMs, ZipArchiveMode.Read);
        var entry = Assert.Single(archive.Entries);
        Assert.Equal("random.bin", entry.Name);
        using var outMs = new MemoryStream();
        using (var es = entry.Open()) await es.CopyToAsync(outMs);
        Assert.Equal(payload, outMs.ToArray());
    }

    [Fact]
    public async Task SerializeRawEmlAsync_EnforcesBoundedMemoryLimitAndSucceedsWithinLimit()
    {
        var msg = new MimeMessage();
        msg.From.Add(new MailboxAddress("Alice", "alice@example.com"));
        msg.To.Add(new MailboxAddress("Bob", "bob@example.com"));
        msg.Subject = "EML bounds test";
        msg.Body = new TextPart("plain") { Text = new string('A', 8192) };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ImapMailService.SerializeRawEmlAsync(msg, CancellationToken.None, maxBytes: 2048));
        Assert.Contains(".eml download size limit", ex.Message, StringComparison.Ordinal);

        byte[] emlBytes = await ImapMailService.SerializeRawEmlAsync(msg, CancellationToken.None, maxBytes: 32_768);
        string text = Encoding.UTF8.GetString(emlBytes);
        Assert.Contains("Subject: EML bounds test", text, StringComparison.Ordinal);
        Assert.Contains(new string('A', 128), text, StringComparison.Ordinal);
    }

    [Fact]
    public void ValidateServerCertificate_EnforcesTlsServerNameAndSafeDefaults()
    {
        // AllowUntrustedTlsCert must default to false
        var defaultOpts = new WebmailOptions();
        Assert.False(defaultOpts.AllowUntrustedTlsCert);

        using var cert = CreateTestCert("mail.example.com", "*.corp.example");

        var strictTarget = new MailServerTarget(
            "10.0.0.10", 993, SecureSocketOptions.SslOnConnect,
            "10.0.0.10", 587, SecureSocketOptions.StartTls,
            TlsServerName: "mail.example.com",
            AllowUntrustedTlsCert: false);

        // Clean chain with no errors -> accepted
        Assert.True(ImapMailService.ValidateServerCertificate(strictTarget, cert, null, SslPolicyErrors.None));

        // Name mismatch ONLY + matching TlsServerName -> accepted
        Assert.True(ImapMailService.ValidateServerCertificate(strictTarget, cert, null, SslPolicyErrors.RemoteCertificateNameMismatch));

        // Wildcard SAN match via TlsServerName -> accepted
        var wildcardTarget = strictTarget with { TlsServerName = "imap.corp.example" };
        Assert.True(ImapMailService.ValidateServerCertificate(wildcardTarget, cert, null, SslPolicyErrors.RemoteCertificateNameMismatch));

        // Name mismatch with non-matching TlsServerName -> rejected
        var wrongNameTarget = strictTarget with { TlsServerName = "evil.attacker.example" };
        Assert.False(ImapMailService.ValidateServerCertificate(wrongNameTarget, cert, null, SslPolicyErrors.RemoteCertificateNameMismatch));

        // Name mismatch with no TlsServerName -> rejected
        var noNameTarget = strictTarget with { TlsServerName = null };
        Assert.False(ImapMailService.ValidateServerCertificate(noNameTarget, cert, null, SslPolicyErrors.RemoteCertificateNameMismatch));

        // Untrusted chain errors MUST be rejected even when TlsServerName matches
        Assert.False(ImapMailService.ValidateServerCertificate(strictTarget, cert, null, SslPolicyErrors.RemoteCertificateChainErrors));
        Assert.False(ImapMailService.ValidateServerCertificate(
            strictTarget, cert, null,
            SslPolicyErrors.RemoteCertificateNameMismatch | SslPolicyErrors.RemoteCertificateChainErrors));
        Assert.False(ImapMailService.ValidateServerCertificate(strictTarget, null, null, SslPolicyErrors.RemoteCertificateNotAvailable));

        // Opt-in AllowUntrustedTlsCert = true accepts untrusted chain
        var optInTarget = strictTarget with { AllowUntrustedTlsCert = true };
        Assert.True(ImapMailService.ValidateServerCertificate(optInTarget, cert, null, SslPolicyErrors.RemoteCertificateChainErrors));
    }

    [Theory]
    [InlineData("text/html", "invoice.html", "application/octet-stream")]
    [InlineData("text/plain", "sneaky.html", "application/octet-stream")]
    [InlineData("application/pdf", "sneaky.htm", "application/octet-stream")]
    [InlineData("application/octet-stream", "page.xhtml", "application/octet-stream")]
    [InlineData("image/svg+xml", "logo.svg", "application/octet-stream")]
    [InlineData("image/png", "vector.svg", "application/octet-stream")]
    [InlineData("application/javascript", "script.txt", "application/octet-stream")]
    [InlineData("text/plain", "payload.js", "application/octet-stream")]
    [InlineData("application/xhtml+xml", "doc.xml", "application/octet-stream")]
    [InlineData("application/pdf", "report.pdf", "application/pdf")]
    [InlineData("image/png", "photo.png", "image/png")]
    [InlineData("", "unknown.bin", "application/octet-stream")]
    public void SafeDownloadContentType_NeutralizesActiveWebFormats(string mimeType, string fileName, string expected)
    {
        Assert.Equal(expected, ImapMailService.SafeDownloadContentType(mimeType, fileName));
    }

    [Fact]
    public void ServiceWorker_OfflineFallback_NeverResolvesUndefined()
    {
        string swPath = Path.Combine(FindWwwRoot(), "sw.js");
        string swText = File.ReadAllText(swPath, Encoding.UTF8);

        // Static guard: explicit 503 Response fallback present and bare `.catch(() => caches.match('/'))` absent
        Assert.Contains("new Response('Offline'", swText, StringComparison.Ordinal);
        Assert.DoesNotContain(".catch(() => caches.match('/'))", swText, StringComparison.Ordinal);

        // Runtime verification in Node.js: execute sw.js with mocked SW globals under offline + empty/failing CacheStorage
        string harness = """
            const fs = require('fs');
            const vm = require('vm');
            const swCode = fs.readFileSync(process.argv[1], 'utf8');

            class FakeResponse {
              constructor(body, init = {}) {
                this.body = body;
                this.status = init.status ?? 200;
                this.ok = this.status >= 200 && this.status < 300;
                this.type = init.type ?? 'basic';
                this.headers = init.headers ?? {};
              }
              clone() { return new FakeResponse(this.body, { status: this.status, type: this.type, headers: this.headers }); }
            }

            let fetchListener = null;
            let cacheMatchImpl = async () => undefined;
            let fetchImpl = async () => { throw new TypeError('Network offline'); };

            const sandbox = {
              URL,
              Response: FakeResponse,
              fetch: (...args) => fetchImpl(...args),
              caches: {
                open: async () => ({ put: async () => {}, addAll: async () => {} }),
                keys: async () => [],
                delete: async () => true,
                match: (...args) => cacheMatchImpl(...args)
              },
              self: {
                location: { origin: 'https://mail.example.test' },
                skipWaiting: async () => {},
                clients: { claim: async () => {} },
                addEventListener: (type, fn) => { if (type === 'fetch') fetchListener = fn; }
              }
            };

            vm.runInNewContext(swCode, sandbox);
            if (!fetchListener) throw new Error('sw.js did not register a fetch listener');

            async function dispatch(url, mode = 'cors', headersMap = {}) {
              let promise = null;
              const event = {
                request: {
                  method: 'GET',
                  url,
                  mode,
                  headers: { has: (k) => Object.prototype.hasOwnProperty.call(headersMap, k) }
                },
                respondWith: (p) => { promise = p; }
              };
              fetchListener(event);
              if (!promise) return { intercepted: false, response: null };
              const res = await promise;
              return { intercepted: true, response: res };
            }

            (async () => {
              // 1. Navigation offline + cache miss -> must resolve real 503 Response, NEVER undefined
              cacheMatchImpl = async () => undefined;
              fetchImpl = async () => { throw new TypeError('Offline'); };
              let r = await dispatch('https://mail.example.test/', 'navigate');
              if (!r.intercepted || !(r.response instanceof FakeResponse) || r.response.status !== 503) {
                throw new Error('Navigation offline cache miss did not return 503 Response');
              }

              // 2. Navigation offline + CacheStorage failure -> must still resolve real 503 Response
              cacheMatchImpl = async () => { throw new Error('CacheStorage error'); };
              r = await dispatch('https://mail.example.test/', 'navigate');
              if (!r.intercepted || !(r.response instanceof FakeResponse) || r.response.status !== 503) {
                throw new Error('Navigation offline cache error did not return 503 Response');
              }

              // 3. Navigation offline + cached shell hit -> must return cached 200 Response
              const cachedHtml = new FakeResponse('<html>cached</html>', { status: 200 });
              cacheMatchImpl = async () => cachedHtml;
              r = await dispatch('https://mail.example.test/', 'navigate');
              if (!r.intercepted || r.response !== cachedHtml) {
                throw new Error('Navigation offline cache hit did not return cached shell');
              }

              // 4. Versioned asset cache miss + offline fetch failure -> must resolve 503 Response, NEVER undefined/reject
              cacheMatchImpl = async () => undefined;
              fetchImpl = async () => { throw new TypeError('Offline'); };
              r = await dispatch('https://mail.example.test/app.js?v=1.21.4', 'no-cors');
              if (!r.intercepted || !(r.response instanceof FakeResponse) || r.response.status !== 503) {
                throw new Error('Asset cache miss + offline did not return 503 Response');
              }

              // 5. Static icon CacheStorage error + offline fetch failure -> must resolve 503 Response
              cacheMatchImpl = async () => { throw new Error('CacheStorage error'); };
              r = await dispatch('https://mail.example.test/favicon.svg', 'no-cors');
              if (!r.intercepted || !(r.response instanceof FakeResponse) || r.response.status !== 503) {
                throw new Error('Icon cache error + offline did not return 503 Response');
              }

              // 6. API and sw.js must never be intercepted
              r = await dispatch('https://mail.example.test/api/folders', 'cors');
              if (r.intercepted) throw new Error('/api/ must not be intercepted');
              r = await dispatch('https://mail.example.test/sw.js', 'cors');
              if (r.intercepted) throw new Error('/sw.js must not be intercepted');

              console.log('SW_OFFLINE_CHECKS_OK');
            })().catch((err) => {
              console.error(err);
              process.exit(1);
            });
            """;

        var psi = new ProcessStartInfo("node")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        psi.ArgumentList.Add("-e");
        psi.ArgumentList.Add(harness);
        psi.ArgumentList.Add(swPath);

        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start node.");
        string stdout = proc.StandardOutput.ReadToEnd();
        string stderr = proc.StandardError.ReadToEnd();
        proc.WaitForExit(15_000);

        Assert.True(proc.HasExited && proc.ExitCode == 0, $"sw.js runtime harness failed: {stderr}\n{stdout}");
        Assert.Contains("SW_OFFLINE_CHECKS_OK", stdout, StringComparison.Ordinal);
    }

    private static X509Certificate2 CreateTestCert(params string[] dnsNames)
    {
        using var rsa = RSA.Create(2048);
        var req = new CertificateRequest($"CN={dnsNames[0]}", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var san = new SubjectAlternativeNameBuilder();
        foreach (string name in dnsNames) san.AddDnsName(name);
        req.CertificateExtensions.Add(san.Build());
        return req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
    }
}
