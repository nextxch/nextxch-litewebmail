using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using MailKit.Security;
using Nextxch.LiteWebmail.Options;

namespace Nextxch.LiteWebmail.Services;

/// <summary>
/// Resolves an email login to a validated IMAP/SMTP server target while preventing SSRF.
/// Admin-configured hosts may use private LAN IPs (e.g. 10.0.0.10); user-supplied hosts are strictly
/// restricted to public internet hosts and standard mail ports when EnableCustomServerInput is enabled.
/// </summary>
public sealed partial class MailServerResolver
{
    private static readonly int[] AllowedImapPorts = [143, 993];
    private static readonly int[] AllowedSmtpPorts = [25, 465, 587];

    private static readonly IPNetwork[] BlockedIpv4Networks =
    [
        new(IPAddress.Parse("0.0.0.0"), 8),        // "This" network (RFC 1122)
        new(IPAddress.Parse("10.0.0.0"), 8),       // Private RFC 1918
        new(IPAddress.Parse("100.64.0.0"), 10),    // Shared Address Space / CGNAT (RFC 6598)
        new(IPAddress.Parse("127.0.0.0"), 8),      // Loopback
        new(IPAddress.Parse("169.254.0.0"), 16),   // Link-local / Cloud metadata
        new(IPAddress.Parse("172.16.0.0"), 12),    // Private RFC 1918
        new(IPAddress.Parse("192.0.0.0"), 24),     // IETF Protocol Assignments (RFC 6890)
        new(IPAddress.Parse("192.0.2.0"), 24),     // TEST-NET-1 (RFC 5737)
        new(IPAddress.Parse("192.168.0.0"), 16),   // Private RFC 1918
        new(IPAddress.Parse("198.18.0.0"), 15),    // Benchmarking (RFC 2544)
        new(IPAddress.Parse("198.51.100.0"), 24),  // TEST-NET-2 (RFC 5737)
        new(IPAddress.Parse("203.0.113.0"), 24),   // TEST-NET-3 (RFC 5737)
        new(IPAddress.Parse("224.0.0.0"), 4),      // Multicast
        new(IPAddress.Parse("240.0.0.0"), 4)       // Reserved & Broadcast
    ];

    private static readonly IPNetwork[] BlockedIpv6Networks =
    [
        new(IPAddress.Parse("::"), 96),              // Deprecated IPv4-compatible IPv6 (includes :: and ::1)
        new(IPAddress.Parse("::ffff:0:0:0"), 96),    // SIIT IPv4-translated (RFC 2765)
        new(IPAddress.Parse("64:ff9b::"), 96),       // NAT64 Well-Known Prefix (RFC 6052)
        new(IPAddress.Parse("64:ff9b:1::"), 48),     // NAT64 Local-Use Prefix (RFC 8215)
        new(IPAddress.Parse("100::"), 64),           // Discard-Only Address Block (RFC 6666)
        new(IPAddress.Parse("2001::"), 32),          // Teredo Tunneling (RFC 4380)
        new(IPAddress.Parse("2001:db8::"), 32),      // Documentation (RFC 3849)
        new(IPAddress.Parse("2002::"), 16),          // 6to4 Tunneling (RFC 3056)
        new(IPAddress.Parse("fc00::"), 7),           // Unique Local Addresses (RFC 4193)
        new(IPAddress.Parse("fe80::"), 10),          // Link-local
        new(IPAddress.Parse("fec0::"), 10),          // Deprecated Site-local
        new(IPAddress.Parse("ff00::"), 8)            // Multicast
    ];

    private readonly Func<string, CancellationToken, Task<IPAddress[]>> _dnsResolver;

    public MailServerResolver()
        : this(Dns.GetHostAddressesAsync)
    {
    }

    internal MailServerResolver(Func<string, CancellationToken, Task<IPAddress[]>> dnsResolver)
    {
        _dnsResolver = dnsResolver;
    }

    [GeneratedRegex(@"^(?!-)[a-z0-9-]{1,63}(?<!-)(\.(?!-)[a-z0-9-]{1,63}(?<!-))+$")]
    private static partial Regex HostnameRegex();

    public async Task<(MailServerTarget? Target, string? Error)> ResolveAsync(
        string email,
        WebmailOptions opts,
        string? customImapHost,
        int? customImapPort,
        string? customSmtpHost,
        int? customSmtpPort,
        CancellationToken ct)
    {
        string normalizedEmail = (email ?? string.Empty).Trim();
        int at = normalizedEmail.LastIndexOf('@');
        if (at <= 0 || at >= normalizedEmail.Length - 1)
        {
            return (null, "Please enter a valid email address.");
        }

        string domain = normalizedEmail[(at + 1)..].Trim().ToLowerInvariant();
        if (domain.Length > 253 || !HostnameRegex().IsMatch(domain))
        {
            return (null, "Please enter a valid email domain.");
        }

        if (opts.AllowedDomains.Length > 0 &&
            !opts.AllowedDomains.Any(d => string.Equals(d.Trim(), domain, StringComparison.OrdinalIgnoreCase)))
        {
            return (null, $"Domain '{domain}' is not enabled on this webmail server.");
        }

        // Custom user-supplied server (disabled by default; SSRF-protected with IP pinning when enabled)
        if (!string.IsNullOrWhiteSpace(customImapHost))
        {
            if (!opts.EnableCustomServerInput)
            {
                return (null, "Custom mail server selection is disabled by the administrator.");
            }

            string imapHost = customImapHost.Trim().ToLowerInvariant();
            string smtpHost = string.IsNullOrWhiteSpace(customSmtpHost) ? imapHost : customSmtpHost.Trim().ToLowerInvariant();
            int imapPort = customImapPort ?? 993;
            int smtpPort = customSmtpPort ?? 587;

            if (!AllowedImapPorts.Contains(imapPort) || !AllowedSmtpPorts.Contains(smtpPort))
            {
                return (null, "Only standard IMAP (143/993) and SMTP (25/465/587) ports are allowed.");
            }

            var imapAddresses = await ResolvePublicHostAddressesAsync(imapHost, ct).ConfigureAwait(false);
            if (imapAddresses is null)
            {
                return (null, "Private, loopback, or invalid mail server hosts are blocked.");
            }

            var smtpAddresses = string.Equals(smtpHost, imapHost, StringComparison.Ordinal)
                ? imapAddresses
                : await ResolvePublicHostAddressesAsync(smtpHost, ct).ConfigureAwait(false);
            if (smtpAddresses is null)
            {
                return (null, "Private, loopback, or invalid mail server hosts are blocked.");
            }

            return (new MailServerTarget(
                ImapHost: imapHost,
                ImapPort: imapPort,
                ImapSecurity: imapPort == 993 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls,
                SmtpHost: smtpHost,
                SmtpPort: smtpPort,
                SmtpSecurity: smtpPort == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls,
                TlsServerName: null,
                AllowUntrustedTlsCert: false,
                PinnedImapAddresses: imapAddresses,
                PinnedSmtpAddresses: smtpAddresses), null);
        }

        // Admin-configured default or per-domain override
        opts.DomainOverrides.TryGetValue(domain, out var ov);

        string resolvedImapHost = !string.IsNullOrWhiteSpace(ov?.ImapHost) ? ov!.ImapHost!.Trim() : opts.ImapHost.Trim();
        int resolvedImapPort = ov?.ImapPort ?? opts.ImapPort;
        var resolvedImapSec = WebmailOptions.ParseSocketOptions(ov?.ImapSecurity ?? opts.ImapSecurity, resolvedImapPort);

        string resolvedSmtpHost = !string.IsNullOrWhiteSpace(ov?.SmtpHost) ? ov!.SmtpHost!.Trim() : opts.SmtpHost.Trim();
        int resolvedSmtpPort = ov?.SmtpPort ?? opts.SmtpPort;
        var resolvedSmtpSec = WebmailOptions.ParseSocketOptions(ov?.SmtpSecurity ?? opts.SmtpSecurity, resolvedSmtpPort);

        string? tlsName = !string.IsNullOrWhiteSpace(ov?.TlsServerName)
            ? ov!.TlsServerName!.Trim()
            : (!string.IsNullOrWhiteSpace(opts.TlsServerName) ? opts.TlsServerName.Trim() : null);

        bool allowUntrusted = ov?.AllowUntrustedTlsCert ?? opts.AllowUntrustedTlsCert;

        return (new MailServerTarget(
            resolvedImapHost,
            resolvedImapPort,
            resolvedImapSec,
            resolvedSmtpHost,
            resolvedSmtpPort,
            resolvedSmtpSec,
            tlsName,
            allowUntrusted), null);
    }

    public static bool IsPublicRoutableIp(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        if (IPAddress.IsLoopback(ip)) return false;

        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            foreach (var net in BlockedIpv4Networks)
            {
                if (net.Contains(ip)) return false;
            }
            return true;
        }

        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (ip.Equals(IPAddress.IPv6Any) || ip.IsIPv6LinkLocal || ip.IsIPv6Multicast || ip.IsIPv6SiteLocal)
                return false;

            foreach (var net in BlockedIpv6Networks)
            {
                if (net.Contains(ip)) return false;
            }
            return true;
        }

        return false;
    }

    private async Task<IPAddress[]?> ResolvePublicHostAddressesAsync(string host, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(host) || host.Length > 253) return null;
        if (IPAddress.TryParse(host, out _)) return null; // Disallow raw IP literals from untrusted input
        if (!HostnameRegex().IsMatch(host)) return null;

        try
        {
            var addrs = await _dnsResolver(host, ct).ConfigureAwait(false);
            if (addrs.Length == 0 || !addrs.All(IsPublicRoutableIp))
            {
                return null;
            }
            return addrs;
        }
        catch
        {
            return null;
        }
    }
}
