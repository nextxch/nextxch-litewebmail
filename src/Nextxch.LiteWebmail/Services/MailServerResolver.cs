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

        // Custom user-supplied server (disabled by default; SSRF-protected when enabled)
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

            if (!await IsPublicHostAllowedAsync(imapHost, ct).ConfigureAwait(false) ||
                !await IsPublicHostAllowedAsync(smtpHost, ct).ConfigureAwait(false))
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
                AllowUntrustedTlsCert: false), null);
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
            byte[] b = ip.GetAddressBytes();
            if (b[0] == 0 || b[0] == 10 || b[0] == 127) return false;
            if (b[0] == 100 && (b[1] & 0xC0) == 64) return false; // CGNAT 100.64.0.0/10
            if (b[0] == 169 && b[1] == 254) return false;         // Link-local / Cloud metadata
            if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return false;
            if (b[0] == 192 && b[1] == 168) return false;
            if (b[0] >= 224) return false;
            return true;
        }

        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (ip.Equals(IPAddress.IPv6Any) || ip.IsIPv6LinkLocal || ip.IsIPv6Multicast || ip.IsIPv6SiteLocal)
                return false;
            byte[] b = ip.GetAddressBytes();
            if ((b[0] & 0xFE) == 0xFC) return false; // ULA fc00::/7
            return true;
        }

        return false;
    }

    private static async Task<bool> IsPublicHostAllowedAsync(string host, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(host) || host.Length > 253) return false;
        if (IPAddress.TryParse(host, out _)) return false; // Disallow raw IP literals from untrusted input
        if (!HostnameRegex().IsMatch(host)) return false;

        try
        {
            var addrs = await Dns.GetHostAddressesAsync(host, ct).ConfigureAwait(false);
            return addrs.Length > 0 && addrs.All(IsPublicRoutableIp);
        }
        catch
        {
            return false;
        }
    }
}
