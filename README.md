# nextxch-litewebmail

**Lightweight, zero-database, open-source IMAP/SMTP webmail built with .NET 11 Minimal API, MailKit, and SignalR.**

- **Project Page:** [https://nextxch.com/litewebmail/](https://nextxch.com/litewebmail/)
- **Source Code:** [https://github.com/nextxch/nextxch-litewebmail](https://github.com/nextxch/nextxch-litewebmail)
- **Container Image:** `ghcr.io/nextxch/nextxch-litewebmail:latest` (`linux/amd64`, `linux/arm64`)
- **License:** GNU AGPLv3

A clean, modern, memory-safe alternative to Roundcube, SnappyMail, and legacy ASP.NET webmail (such as AfterLogic ASP.NET) for **hMailServer**, **Dovecot/Postfix**, **Stalwart**, **Cyrus**, and any standard IMAP/SMTP mail server.

> Looking for a complete self-hosted Exchange alternative with built-in SMTP/IMAP/JMAP, ActiveSync, MAPI over HTTP, CalDAV/CardDAV, DANE/MTA-STS, GoBD archiving, and AI anti-spam? Check out **[nextxch](https://nextxch.com)**.

## Why nextxch-litewebmail?

- **Zero PHP, zero legacy ASP.NET WebForms:** Runs on modern .NET 11 Minimal API (immune to classic .NET Framework / IIS `System.Web` vulnerabilities such as CVE-2026-142748).
- **Zero database required:** Authenticates directly against your IMAP/SMTP server. IMAP/SMTP credentials live strictly in server RAM with sliding idle timeout and never touch disk or browser storage (each browser tab stores only opaque Bearer session tokens in `sessionStorage`, never in `localStorage` or cookies).
- **Defense-in-depth email security:**
  - Server-side HTML sanitization (`HtmlSanitizer`) + sandboxed `<iframe sandbox="allow-same-origin allow-popups allow-popups-to-escape-sandbox">` without `allow-scripts` and with a strict inner CSP (`default-src 'none'; script-src 'none'`), plus a double-sanitized closed Shadow DOM fallback.
  - Remote images blocked by default with 1-click reveal per message and optional trusted-sender allowlist.
  - Strict SSRF guard: only configured mail hosts are allowed by default (`EnableCustomServerInput=false`).
  - Per-tab isolated Bearer token auth (`sessionStorage`, zero auth cookies) + custom `X-Requested-With` CSRF header guard + strict same-origin CSWSH check (exact scheme, host, and port) + single-use SignalR realtime tickets + login brute-force rate limiting.
- **Real-time push (SignalR + IMAP IDLE):** Instant inbox updates when new emails arrive or another client reads/moves/deletes messages (automatic `NOOP` fallback if the mail server does not advertise IMAP `IDLE`) plus a blocking connection-lost / session-expired recovery modal with automatic reconnect.
- **Multi-account tabs & PWA:** Per-tab isolated Bearer sessions (`sessionStorage`) plus an in-app multi-account switcher for mobile/PWA installations without cookie collisions.
- **Fast & clean UI:** Responsive 3-column layout with resizable desktop split panes, Light/Dark mode, German & English, keyboard + mouse multi-select (including Shift/Ctrl range selection, drag-and-drop, right-click context menu, and searchable Move-to-Folder modal), folder subscriptions & real-path display, IMAP quota bar, contiguous range `FETCH` + `SEARCH`, hMailServer-hardened bulk UID operations, attachments (single & ZIP Blob downloads without tokens in URLs), `.eml` export, drag-and-drop compose, 10s automatic draft save, reply/reply-all/forward (with or without attachments), and per-account signature settings.
- **Runs anywhere:** Single ~45 MB Docker container (non-root Alpine), Windows IIS (.NET 11 In-Process), or standalone binary on Linux/Windows/macOS.

## Quick Start (Docker)

```bash
docker compose up -d
```

Or directly:

```bash
docker run -d --name nextxch-litewebmail -p 8080:8080 \
  -e LiteWebmail__ImapHost=mail.example.com \
  -e LiteWebmail__ImapPort=993 \
  -e LiteWebmail__ImapSecurity=Ssl \
  -e LiteWebmail__SmtpHost=mail.example.com \
  -e LiteWebmail__SmtpPort=587 \
  -e LiteWebmail__SmtpSecurity=StartTls \
  ghcr.io/nextxch/nextxch-litewebmail:latest
```

## Configuration (`appsettings.json` or Environment Variables)

All settings under `LiteWebmail` can be overridden via environment variables using double underscores (`LiteWebmail__<Key>`):

| Key | Default | Description |
| :--- | :--- | :--- |
| `ImapHost` | `localhost` | Default IMAP server hostname or LAN IP |
| `ImapPort` | `993` | Default IMAP port (`993` for SSL, `143` for STARTTLS/plain) |
| `ImapSecurity` | `Ssl` | `Ssl`, `StartTls`, `Auto`, or `None` |
| `SmtpHost` | `localhost` | Default SMTP server hostname or LAN IP |
| `SmtpPort` | `587` | Default SMTP port (`587` for STARTTLS, `465` for SSL, `25` for plain) |
| `SmtpSecurity` | `StartTls` | `StartTls`, `Ssl`, `Auto`, or `None` |
| `TlsServerName` | `""` | Optional expected TLS certificate hostname when connecting over a private LAN IP (e.g. `10.0.0.10` with cert `CN=mail.example.com`) |
| `AllowUntrustedTlsCert` | `false` | Opt-in for self-signed internal certificates (keep `false` whenever possible) |
| `AllowedDomains` | `[]` | Optional list of allowed email domains (empty = all domains served by the configured mail host) |
| `DomainOverrides` | `{}` | Optional per-domain IMAP/SMTP host/port/TLS mapping |
| `EnableCustomServerInput` | `false` | Allow users to specify a custom IMAP/SMTP host on login (blocks private/loopback/link-local IPs to prevent SSRF) |
| `BrandTitle` | `nextxch-litewebmail` | Title displayed on the login page and header |
| `DefaultLanguage` | `de` | Default UI language (`de` or `en`) |
| `MaxAttachmentMb` | `25` | Maximum total upload size per outgoing message (MB) |
| `SessionIdleMinutes` | `480` | Session idle timeout in minutes |
| `ShowPoweredBy` | `true` | Displays the subtle footer attribution link to `nextxch-litewebmail` and GitHub |

## IIS Deployment (Windows Server with .NET 11 Hosting Bundle)

```powershell
dotnet publish src/Nextxch.LiteWebmail/Nextxch.LiteWebmail.csproj -c Release -r win-x64 --self-contained false -p:PublishReadyToRun=true -o publish
```

Copy `publish` to your IIS site folder (AppPool set to **No Managed Code**) and place your environment-specific configuration in `appsettings.Production.json`.

## License

Licensed under the **GNU Affero General Public License v3.0 (AGPLv3)**. See [LICENSE](LICENSE).

Third-party open-source dependencies (all MIT / Apache-2.0, fully compatible with AGPLv3) and their copyright notices are listed in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

Built by [iqmeta GmbH](https://nextxch.com) as part of the open [nextxch](https://nextxch.com) ecosystem. Project overview: [https://nextxch.com/litewebmail/](https://nextxch.com/litewebmail/).
