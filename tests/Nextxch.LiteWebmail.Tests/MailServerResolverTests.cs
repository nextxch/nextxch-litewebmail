using System.Net;
using MailKit.Security;
using Nextxch.LiteWebmail.Options;
using Nextxch.LiteWebmail.Services;
using Xunit;

namespace Nextxch.LiteWebmail.Tests;

public sealed class MailServerResolverTests
{
    private readonly MailServerResolver _resolver = new();

    [Fact]
    public async Task ResolvesAdminConfiguredPrivateLanHost()
    {
        var opts = new WebmailOptions
        {
            ImapHost = "10.0.0.10",
            ImapPort = 993,
            ImapSecurity = "Ssl",
            SmtpHost = "10.0.0.10",
            SmtpPort = 587,
            SmtpSecurity = "StartTls",
            TlsServerName = "mail.example.com"
        };

        var (target, err) = await _resolver.ResolveAsync("user@example.com", opts, null, null, null, null, CancellationToken.None);

        Assert.Null(err);
        Assert.NotNull(target);
        Assert.Equal("10.0.0.10", target.ImapHost);
        Assert.Equal(993, target.ImapPort);
        Assert.Equal(SecureSocketOptions.SslOnConnect, target.ImapSecurity);
        Assert.Equal("10.0.0.10", target.SmtpHost);
        Assert.Equal(587, target.SmtpPort);
        Assert.Equal(SecureSocketOptions.StartTls, target.SmtpSecurity);
        Assert.Equal("mail.example.com", target.TlsServerName);
    }

    [Fact]
    public async Task AppliesPerDomainOverrideAndAllowedDomains()
    {
        var opts = new WebmailOptions
        {
            ImapHost = "10.0.0.10",
            AllowedDomains = ["example.com", "example.de"],
            DomainOverrides = new Dictionary<string, DomainServerOverride>(StringComparer.OrdinalIgnoreCase)
            {
                ["example.de"] = new() { ImapHost = "mail.example.de", ImapPort = 143, ImapSecurity = "StartTls" }
            }
        };

        var (okTarget, okErr) = await _resolver.ResolveAsync("alice@example.de", opts, null, null, null, null, CancellationToken.None);
        Assert.Null(okErr);
        Assert.Equal("mail.example.de", okTarget!.ImapHost);
        Assert.Equal(143, okTarget.ImapPort);
        Assert.Equal(SecureSocketOptions.StartTls, okTarget.ImapSecurity);

        var (blockedTarget, blockedErr) = await _resolver.ResolveAsync("bob@other.org", opts, null, null, null, null, CancellationToken.None);
        Assert.Null(blockedTarget);
        Assert.NotNull(blockedErr);
    }

    [Fact]
    public async Task RejectsCustomServerWhenDisabledOrTargetingPrivateIps()
    {
        var disabledOpts = new WebmailOptions { EnableCustomServerInput = false };
        var (t1, e1) = await _resolver.ResolveAsync("a@example.com", disabledOpts, "mail.example.com", 993, null, null, CancellationToken.None);
        Assert.Null(t1);
        Assert.Contains("disabled", e1!, StringComparison.OrdinalIgnoreCase);

        var enabledOpts = new WebmailOptions { EnableCustomServerInput = true };
        var (t2, e2) = await _resolver.ResolveAsync("a@example.com", enabledOpts, "127.0.0.1", 993, null, null, CancellationToken.None);
        Assert.Null(t2);
        Assert.NotNull(e2);

        var (t3, e3) = await _resolver.ResolveAsync("a@example.com", enabledOpts, "169.254.169.254", 993, null, null, CancellationToken.None);
        Assert.Null(t3);
        Assert.NotNull(e3);

        var (t4, e4) = await _resolver.ResolveAsync("a@example.com", enabledOpts, "mail.example.com", 22, null, null, CancellationToken.None);
        Assert.Null(t4);
        Assert.Contains("port", e4!, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("127.0.0.1", false)]
    [InlineData("10.0.0.1", false)]
    [InlineData("172.16.10.20", false)]
    [InlineData("192.168.1.10", false)]
    [InlineData("169.254.169.254", false)]
    [InlineData("100.64.0.1", false)]
    [InlineData("::1", false)]
    [InlineData("fe80::1", false)]
    [InlineData("fc00::1", false)]
    [InlineData("93.184.216.34", true)]
    [InlineData("2001:4860:4860::8888", true)]
    public void IsPublicRoutableIp_BlocksPrivateAndAllowsPublic(string ipText, bool expected)
    {
        Assert.Equal(expected, MailServerResolver.IsPublicRoutableIp(IPAddress.Parse(ipText)));
    }
}
