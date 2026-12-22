using System.Net;
using MailKit.Security;

namespace Nextxch.LiteWebmail.Options;

public sealed class WebmailOptions
{
    public const string SectionName = "LiteWebmail";

    public string ImapHost { get; set; } = "localhost";
    public int ImapPort { get; set; } = 993;
    public string ImapSecurity { get; set; } = "Ssl";

    public string SmtpHost { get; set; } = "localhost";
    public int SmtpPort { get; set; } = 587;
    public string SmtpSecurity { get; set; } = "StartTls";

    /// <summary>
    /// Optional expected TLS certificate hostname when connecting over a private LAN IP
    /// (for example ImapHost=10.0.0.10 with a Let's Encrypt certificate issued for mail.example.com).
    /// </summary>
    public string TlsServerName { get; set; } = string.Empty;

    /// <summary>
    /// Opt-in for self-signed internal certificates. Keep false whenever a trusted CA certificate is available.
    /// </summary>
    public bool AllowUntrustedTlsCert { get; set; }

    /// <summary>
    /// Allows users to enter custom IMAP/SMTP hostnames on the login form.
    /// Disabled by default to keep the deployment locked to configured servers.
    /// When enabled, private/loopback/link-local targets are blocked to prevent SSRF.
    /// </summary>
    public bool EnableCustomServerInput { get; set; }

    public string[] AllowedDomains { get; set; } = [];
    public Dictionary<string, DomainServerOverride> DomainOverrides { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public string BrandTitle { get; set; } = "nextxch-litewebmail";
    public string DefaultLanguage { get; set; } = "de";
    public int MaxAttachmentMb { get; set; } = 25;
    public int SessionIdleMinutes { get; set; } = 480;
    public bool ShowPoweredBy { get; set; } = true;

    public static SecureSocketOptions ParseSocketOptions(string? value, int port)
    {
        return (value ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "ssl" or "tls" or "sslonconnect" => SecureSocketOptions.SslOnConnect,
            "starttls" => SecureSocketOptions.StartTls,
            "starttlswhenavailable" => SecureSocketOptions.StartTlsWhenAvailable,
            "none" or "plain" => SecureSocketOptions.None,
            "auto" => SecureSocketOptions.Auto,
            _ => port is 993 or 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTlsWhenAvailable
        };
    }
}

public sealed class DomainServerOverride
{
    public string? ImapHost { get; set; }
    public int? ImapPort { get; set; }
    public string? ImapSecurity { get; set; }
    public string? SmtpHost { get; set; }
    public int? SmtpPort { get; set; }
    public string? SmtpSecurity { get; set; }
    public string? TlsServerName { get; set; }
    public bool? AllowUntrustedTlsCert { get; set; }
}

public sealed record MailServerTarget(
    string ImapHost,
    int ImapPort,
    SecureSocketOptions ImapSecurity,
    string SmtpHost,
    int SmtpPort,
    SecureSocketOptions SmtpSecurity,
    string? TlsServerName,
    bool AllowUntrustedTlsCert,
    IReadOnlyList<IPAddress>? PinnedImapAddresses = null,
    IReadOnlyList<IPAddress>? PinnedSmtpAddresses = null);
