using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using MailKit.Security;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Nextxch.LiteWebmail.Options;
using Nextxch.LiteWebmail.Services;
using Xunit;

namespace Nextxch.LiteWebmail.Tests;

public sealed class MailServerResolverSsrfEdgeTests
{
    [Theory]
    // IPv4 special ranges
    [InlineData("0.0.0.1", false)]
    [InlineData("10.1.2.3", false)]
    [InlineData("100.64.0.1", false)]
    [InlineData("100.127.255.254", false)]
    [InlineData("127.0.0.1", false)]
    [InlineData("169.254.169.254", false)]
    [InlineData("172.16.0.1", false)]
    [InlineData("172.31.255.254", false)]
    [InlineData("192.0.0.1", false)]         // 192.0.0.0/24 IETF Protocol Assignments
    [InlineData("192.0.0.255", false)]
    [InlineData("192.0.2.1", false)]         // 192.0.2.0/24 TEST-NET-1
    [InlineData("192.168.1.1", false)]
    [InlineData("198.18.0.1", false)]        // 198.18.0.0/15 Benchmarking
    [InlineData("198.19.255.254", false)]
    [InlineData("198.51.100.42", false)]     // 198.51.100.0/24 TEST-NET-2
    [InlineData("203.0.113.7", false)]       // 203.0.113.0/24 TEST-NET-3
    [InlineData("224.0.0.1", false)]         // Multicast
    [InlineData("240.0.0.1", false)]         // Reserved
    [InlineData("255.255.255.255", false)]   // Broadcast
    // IPv4-mapped IPv6
    [InlineData("::ffff:127.0.0.1", false)]
    [InlineData("::ffff:192.0.2.1", false)]
    [InlineData("::ffff:169.254.169.254", false)]
    [InlineData("::ffff:198.18.0.1", false)]
    [InlineData("::ffff:93.184.216.34", true)]
    // IPv6 special / NAT64 / SIIT / Teredo / 6to4 / Discard / Doc / Deprecated
    [InlineData("64:ff9b::127.0.0.1", false)]         // NAT64 well-known 64:ff9b::/96
    [InlineData("64:ff9b::169.254.169.254", false)]
    [InlineData("64:ff9b::10.0.0.1", false)]
    [InlineData("64:ff9b:1::1", false)]               // NAT64 local-use 64:ff9b:1::/48
    [InlineData("64:ff9b:1:ffff::127.0.0.1", false)]
    [InlineData("2001:db8::1", false)]                // Documentation 2001:db8::/32
    [InlineData("2001:db8:abcd::42", false)]
    [InlineData("2001::1", false)]                    // Teredo 2001::/32
    [InlineData("2001:0:4136:e378:8000:63bf:3fff:fdd2", false)]
    [InlineData("2002:7f00:0001::1", false)]          // 6to4 2002::/16 embedding 127.0.0.1
    [InlineData("2002:0a00:0001::1", false)]          // 6to4 2002::/16 embedding 10.0.0.1
    [InlineData("100::1", false)]                     // Discard-Only 100::/64
    [InlineData("::", false)]                         // Unspecified
    [InlineData("::1", false)]                        // Loopback
    [InlineData("::127.0.0.1", false)]                // Deprecated IPv4-compatible ::/96
    [InlineData("::10.0.0.1", false)]
    [InlineData("::ffff:0:127.0.0.1", false)]         // SIIT IPv4-translated ::ffff:0:0:0/96
    [InlineData("::ffff:0:169.254.169.254", false)]
    [InlineData("::ffff:0:10.0.0.1", false)]
    [InlineData("fc00::1", false)]
    [InlineData("fd12:3456:789a::1", false)]
    [InlineData("fe80::1", false)]
    [InlineData("ff02::1", false)]
    // Adjacent & genuine public IPs remain allowed
    [InlineData("198.17.255.254", true)]
    [InlineData("198.20.0.1", true)]
    [InlineData("192.0.1.1", true)]
    [InlineData("93.184.216.34", true)]
    [InlineData("1.1.1.1", true)]
    [InlineData("2001:4860:4860::8888", true)]
    [InlineData("2606:4700:4700::1111", true)]
    [InlineData("2a00:1450:4001:828::200e", true)]
    public void IsPublicRoutableIp_BlocksAllSpecialAndNat64Ranges(string ipText, bool expected)
    {
        Assert.Equal(expected, MailServerResolver.IsPublicRoutableIp(IPAddress.Parse(ipText)));
    }

    [Fact]
    public async Task ResolveAsync_PinsValidatedPublicIpsAndRejectsMixedOrNat64DnsAnswers()
    {
        var opts = new WebmailOptions { EnableCustomServerInput = true };

        var publicIp = IPAddress.Parse("93.184.216.34");
        var smtpPublicIp = IPAddress.Parse("1.1.1.1");
        var resolver = new MailServerResolver((host, _) => host switch
        {
            "imap.public.example" => Task.FromResult(new[] { publicIp }),
            "smtp.public.example" => Task.FromResult(new[] { smtpPublicIp }),
            "mixed.rebind.example" => Task.FromResult(new[] { publicIp, IPAddress.Loopback }),
            "nat64.rebind.example" => Task.FromResult(new[] { IPAddress.Parse("64:ff9b::127.0.0.1") }),
            "siit.rebind.example" => Task.FromResult(new[] { IPAddress.Parse("::ffff:0:127.0.0.1") }),
            _ => Task.FromResult(Array.Empty<IPAddress>())
        });

        var (okTarget, okErr) = await resolver.ResolveAsync(
            "alice@example.com", opts, "imap.public.example", 993, "smtp.public.example", 587, CancellationToken.None);
        Assert.Null(okErr);
        Assert.NotNull(okTarget);
        Assert.Equal("imap.public.example", okTarget.ImapHost);
        Assert.Equal("smtp.public.example", okTarget.SmtpHost);
        Assert.NotNull(okTarget.PinnedImapAddresses);
        Assert.Equal([publicIp], okTarget.PinnedImapAddresses);
        Assert.NotNull(okTarget.PinnedSmtpAddresses);
        Assert.Equal([smtpPublicIp], okTarget.PinnedSmtpAddresses);

        foreach (string badHost in new[] { "mixed.rebind.example", "nat64.rebind.example", "siit.rebind.example" })
        {
            var (blocked, err) = await resolver.ResolveAsync(
                "alice@example.com", opts, badHost, 993, null, null, CancellationToken.None);
            Assert.Null(blocked);
            Assert.NotNull(err);
        }
    }

    [Fact]
    public async Task ConnectAndAuthenticateAsync_UsesPinnedIpWithoutDnsAndPreservesOriginalTlsSni()
    {
        const string fakeDnsHost = "pinned-sni-only.example.invalid";
        using var cert = CreateSelfSignedServerCert(fakeDnsHost);
        await using var imap = new LoopbackImapServer("alice@example.com", "pw-secret", tlsCert: cert);

        var service = new ImapMailService(new EmailHtmlSanitizer(), NullLogger<ImapMailService>.Instance);
        var target = new MailServerTarget(
            ImapHost: fakeDnsHost,
            ImapPort: imap.Port,
            ImapSecurity: SecureSocketOptions.SslOnConnect,
            SmtpHost: fakeDnsHost,
            SmtpPort: 587,
            SmtpSecurity: SecureSocketOptions.StartTls,
            TlsServerName: null,
            AllowUntrustedTlsCert: true,
            PinnedImapAddresses: [IPAddress.Loopback],
            PinnedSmtpAddresses: [IPAddress.Loopback]);

        // Must connect via PinnedImapAddresses (127.0.0.1) without ever resolving fakeDnsHost in DNS,
        // and still send fakeDnsHost as TLS SNI for certificate validation.
        using var client = await service.ConnectAndAuthenticateAsync("alice@example.com", "pw-secret", target, CancellationToken.None);
        Assert.True(client.IsConnected);
        Assert.True(client.IsAuthenticated);
        Assert.Equal(fakeDnsHost, imap.LastTlsSniHostName);
    }

    [Fact]
    public async Task SendOrSaveDraftAsync_UsesPinnedSmtpIpWithoutDnsLookup()
    {
        const string fakeDnsHost = "pinned-smtp-only.example.invalid";
        await using var imap = new LoopbackImapServer("alice@example.com", "pw-secret");
        await using var smtp = new LoopbackSmtpServer("alice@example.com", "pw-secret");

        var service = new ImapMailService(new EmailHtmlSanitizer(), NullLogger<ImapMailService>.Instance);
        var target = new MailServerTarget(
            ImapHost: fakeDnsHost,
            ImapPort: imap.Port,
            ImapSecurity: SecureSocketOptions.None,
            SmtpHost: fakeDnsHost,
            SmtpPort: smtp.Port,
            SmtpSecurity: SecureSocketOptions.None,
            TlsServerName: null,
            AllowUntrustedTlsCert: false,
            PinnedImapAddresses: [IPAddress.Loopback],
            PinnedSmtpAddresses: [IPAddress.Loopback]);

        var connectedImap = await service.ConnectAndAuthenticateAsync("alice@example.com", "pw-secret", target, CancellationToken.None);
        using var session = new UserMailSession("tok-pinned-smtp", "alice@example.com", "pw-secret", target)
        {
            Client = connectedImap
        };

        var result = await service.SendOrSaveDraftAsync(
            session,
            toRaw: "bob@example.com",
            ccRaw: null,
            bccRaw: null,
            subject: "Pinned SMTP Test",
            htmlBody: "<p>Pinned</p>",
            textBody: "Pinned",
            displayName: "Alice",
            inReplyTo: null,
            replyFolder: null,
            replyUid: null,
            draftUid: null,
            isDraft: false,
            attachments: [],
            ct: CancellationToken.None);

        Assert.True(result.Ok);
        Assert.Null(result.Warning);
        Assert.True(smtp.ReceivedMessages.TryDequeue(out var received));
        Assert.Contains("Subject: Pinned SMTP Test", Encoding.UTF8.GetString(received!.RawMime), StringComparison.Ordinal);
        Assert.Equal(1, imap.GetMessageCount("Sent"));
    }

    [Fact]
    public async Task LoginEndpoint_RateLimitsRepeatedConnectFailuresWith429()
    {
        // Fast-failing loopback TCP stub that accepts and immediately closes with invalid banner -> 502 CONNECT_FAILED
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int badPort = ((IPEndPoint)listener.LocalEndpoint).Port;
        using var stubCts = new CancellationTokenSource();
        var stubTask = Task.Run(async () =>
        {
            while (!stubCts.Token.IsCancellationRequested)
            {
                try
                {
                    using var tcp = await listener.AcceptTcpClientAsync(stubCts.Token).ConfigureAwait(false);
                    byte[] garbage = Encoding.ASCII.GetBytes("NOT-AN-IMAP-SERVER\r\n");
                    await tcp.GetStream().WriteAsync(garbage, stubCts.Token).ConfigureAwait(false);
                }
                catch
                {
                    break;
                }
            }
        });

        try
        {
            await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
            {
                b.ConfigureAppConfiguration((_, cfg) =>
                {
                    cfg.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["LiteWebmail:ImapHost"] = "127.0.0.1",
                        ["LiteWebmail:ImapPort"] = badPort.ToString(),
                        ["LiteWebmail:ImapSecurity"] = "None",
                        ["LiteWebmail:SmtpHost"] = "127.0.0.1",
                        ["LiteWebmail:SmtpPort"] = badPort.ToString(),
                        ["LiteWebmail:SmtpSecurity"] = "None"
                    });
                });
            });

            using var client = factory.CreateClient();
            const string probeEmail = "probe-connect@example.com";

            for (int i = 0; i < 10; i++)
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
                {
                    Content = JsonContent.Create(new { email = probeEmail, password = "any" })
                };
                req.Headers.Add("X-Requested-With", "nextxch-litewebmail");

                var resp = await client.SendAsync(req);
                Assert.Equal(HttpStatusCode.BadGateway, resp.StatusCode);
                using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
                Assert.Equal("CONNECT_FAILED", doc.RootElement.GetProperty("error").GetString());
            }

            // 11th attempt must be blocked immediately with 429 RATE_LIMITED
            using var blockedReq = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
            {
                Content = JsonContent.Create(new { email = probeEmail, password = "any" })
            };
            blockedReq.Headers.Add("X-Requested-With", "nextxch-litewebmail");

            var blockedResp = await client.SendAsync(blockedReq);
            Assert.Equal(HttpStatusCode.TooManyRequests, blockedResp.StatusCode);
            using var blockedDoc = JsonDocument.Parse(await blockedResp.Content.ReadAsStringAsync());
            Assert.Equal("RATE_LIMITED", blockedDoc.RootElement.GetProperty("error").GetString());
        }
        finally
        {
            await stubCts.CancelAsync();
            listener.Stop();
            try { await stubTask; } catch { }
        }
    }

    private static X509Certificate2 CreateSelfSignedServerCert(string dnsName)
    {
        using var rsa = RSA.Create(2048);
        var req = new CertificateRequest($"CN={dnsName}", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var san = new SubjectAlternativeNameBuilder();
        san.AddDnsName(dnsName);
        req.CertificateExtensions.Add(san.Build());
        using var ephemeral = req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
        // Re-load as exportable PFX so Windows SChannel can access the private key on SslStream server auth
        byte[] pfx = ephemeral.Export(X509ContentType.Pfx);
        return X509CertificateLoader.LoadPkcs12(pfx, null);
    }
}
