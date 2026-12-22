using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Nextxch.LiteWebmail.Tests;

/// <summary>
/// Pre-rollout HTTP security, CSRF/CSWSH guard, auth boundary, public endpoint,
/// legal notices, service-worker asset parity, and brand/JS hygiene tests for nextxch-litewebmail.
/// </summary>
public sealed partial class HttpSecurityAndEndpointsTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public HttpSecurityAndEndpointsTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Nextxch.LiteWebmail.slnx")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        throw new InvalidOperationException("Could not locate Nextxch.LiteWebmail.slnx above test output directory.");
    }

    private static string FindWwwRoot()
        => Path.Combine(FindRepoRoot(), "src", "Nextxch.LiteWebmail", "wwwroot");

    [GeneratedRegex(@"/(?:app\.css|app\.js|vendor/signalr\.min\.js)\?v=([A-Za-z0-9._\-]+)", RegexOptions.CultureInvariant)]
    private static partial Regex VersionedAssetRx();

    [GeneratedRegex(@"[\u2600-\u27BF\u2B50\u2B55]|\p{Cs}", RegexOptions.CultureInvariant)]
    private static partial Regex DingbatOrEmojiRx();

    [GeneratedRegex(@"(?<![A-Za-z0-9_])Nextxch(?![A-Za-z0-9_.])", RegexOptions.CultureInvariant)]
    private static partial Regex CapitalizedBrandRx();

    private static void AssertNodeCheckPasses(string jsPath)
    {
        var psi = new ProcessStartInfo("node", $"--check \"{jsPath}\"")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start node process.");
        string stderr = proc.StandardError.ReadToEnd();
        proc.WaitForExit(15_000);
        Assert.True(proc.HasExited && proc.ExitCode == 0, $"node --check failed on {jsPath}: {stderr}");
    }

    [Fact]
    public async Task SecurityHeaders_EmittedOnIndexAndApiResponses()
    {
        var indexResp = await _client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, indexResp.StatusCode);
        AssertBaselineSecurityHeaders(indexResp);

        var apiResp = await _client.GetAsync("/api/config");
        Assert.Equal(HttpStatusCode.OK, apiResp.StatusCode);
        AssertBaselineSecurityHeaders(apiResp);
        Assert.NotNull(apiResp.Headers.CacheControl);
        Assert.True(apiResp.Headers.CacheControl!.NoStore);
    }

    private static void AssertBaselineSecurityHeaders(HttpResponseMessage resp)
    {
        Assert.True(resp.Headers.TryGetValues("Content-Security-Policy", out var cspVals));
        string csp = string.Join("; ", cspVals);
        Assert.Contains("default-src 'self'", csp, StringComparison.Ordinal);
        Assert.Contains("object-src 'none'", csp, StringComparison.Ordinal);
        Assert.Contains("frame-ancestors 'self'", csp, StringComparison.Ordinal);

        Assert.True(resp.Headers.TryGetValues("X-Content-Type-Options", out var xcto));
        Assert.Contains("nosniff", xcto);

        Assert.True(resp.Headers.TryGetValues("X-Frame-Options", out var xfo));
        Assert.Contains("SAMEORIGIN", xfo);

        Assert.True(resp.Headers.TryGetValues("Referrer-Policy", out var rp));
        Assert.Contains("no-referrer", rp);
    }

    [Theory]
    [InlineData("POST", "/api/realtime/ticket")]
    [InlineData("POST", "/api/messages/send")]
    [InlineData("POST", "/api/folders")]
    [InlineData("PUT", "/api/folders/rename")]
    public async Task CsrfGuard_RejectsNonGetApiWithoutRequestedWithHeader(string method, string path)
    {
        using var reqNoHeader = new HttpRequestMessage(new HttpMethod(method), path);
        var respNoHeader = await _client.SendAsync(reqNoHeader);
        Assert.Equal(HttpStatusCode.Forbidden, respNoHeader.StatusCode);
        using (var doc = JsonDocument.Parse(await respNoHeader.Content.ReadAsStringAsync()))
        {
            Assert.Equal("CSRF_HEADER_REQUIRED", doc.RootElement.GetProperty("error").GetString());
        }

        using var reqWrongHeader = new HttpRequestMessage(new HttpMethod(method), path);
        reqWrongHeader.Headers.Add("X-Requested-With", "XMLHttpRequest");
        var respWrongHeader = await _client.SendAsync(reqWrongHeader);
        Assert.Equal(HttpStatusCode.Forbidden, respWrongHeader.StatusCode);
    }

    [Theory]
    [InlineData("https://evil.attacker.example")]
    [InlineData("https://localhost")]
    [InlineData("http://localhost:8080")]
    [InlineData("http://localhost:8443")]
    [InlineData("http://user@localhost")]
    [InlineData("null")]
    public async Task CswshGuard_BlocksForeignCrossSchemeAndCrossPortOriginsOnHubNegotiate(string blockedOrigin)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "/hubs/mail/negotiate?negotiateVersion=1");
        req.Headers.Add("Origin", blockedOrigin);

        var resp = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
        Assert.Equal("CROSS_ORIGIN_BLOCKED", doc.RootElement.GetProperty("error").GetString());
    }

    [Theory]
    [InlineData("http://localhost")]
    [InlineData("http://localhost:80")]
    public async Task CswshGuard_AllowsExactSameOriginOnHubNegotiate(string allowedOrigin)
    {
        // Exact same-origin request passes CSWSH check and then fails realtime ticket auth with 401
        using var sameOriginReq = new HttpRequestMessage(HttpMethod.Post, "/hubs/mail/negotiate?negotiateVersion=1");
        sameOriginReq.Headers.Add("Origin", allowedOrigin);
        var sameOriginResp = await _client.SendAsync(sameOriginReq);
        Assert.Equal(HttpStatusCode.Unauthorized, sameOriginResp.StatusCode);
    }

    [Theory]
    [InlineData("GET", "/api/folders")]
    [InlineData("GET", "/api/messages?folder=INBOX")]
    [InlineData("POST", "/api/messages/send")]
    [InlineData("POST", "/api/realtime/ticket")]
    public async Task UnauthenticatedProtectedApiEndpoints_Return401(string method, string path)
    {
        using var req = new HttpRequestMessage(new HttpMethod(method), path);
        if (!HttpMethods.IsGet(method))
        {
            req.Headers.Add("X-Requested-With", "nextxch-litewebmail");
        }

        var resp = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    [Fact]
    public async Task PublicEndpoints_HealthManifestConfigAndLegalNotices_Return200()
    {
        var health = await _client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        using (var doc = JsonDocument.Parse(await health.Content.ReadAsStringAsync()))
        {
            Assert.Equal("ok", doc.RootElement.GetProperty("status").GetString());
            Assert.Equal("nextxch-litewebmail", doc.RootElement.GetProperty("product").GetString());
        }

        var manifest = await _client.GetAsync("/manifest.webmanifest");
        Assert.Equal(HttpStatusCode.OK, manifest.StatusCode);
        Assert.Equal("application/manifest+json", manifest.Content.Headers.ContentType?.MediaType);
        using (var doc = JsonDocument.Parse(await manifest.Content.ReadAsStringAsync()))
        {
            Assert.Equal("/", doc.RootElement.GetProperty("start_url").GetString());
            Assert.True(doc.RootElement.GetProperty("icons").GetArrayLength() >= 3);
        }

        var config = await _client.GetAsync("/api/config");
        Assert.Equal(HttpStatusCode.OK, config.StatusCode);
        using (var doc = JsonDocument.Parse(await config.Content.ReadAsStringAsync()))
        {
            Assert.False(string.IsNullOrWhiteSpace(doc.RootElement.GetProperty("brandTitle").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(doc.RootElement.GetProperty("version").GetString()));
        }

        var license = await _client.GetAsync("/LICENSE");
        Assert.Equal(HttpStatusCode.OK, license.StatusCode);
        Assert.Equal("text/plain", license.Content.Headers.ContentType?.MediaType);
        string licenseBody = await license.Content.ReadAsStringAsync();
        Assert.Contains("GNU AFFERO GENERAL PUBLIC LICENSE", licenseBody, StringComparison.OrdinalIgnoreCase);

        var notices = await _client.GetAsync("/THIRD_PARTY_NOTICES.md");
        Assert.Equal(HttpStatusCode.OK, notices.StatusCode);
        Assert.Equal("text/plain", notices.Content.Headers.ContentType?.MediaType);
        string noticesBody = await notices.Content.ReadAsStringAsync();
        Assert.Contains("MailKit", noticesBody, StringComparison.Ordinal);
        Assert.Contains("HtmlSanitizer", noticesBody, StringComparison.Ordinal);
    }

    [Fact]
    public void ServiceWorkerAndIndexHtml_MatchVersionedAssets_AndJsPassesNodeCheck()
    {
        string wwwroot = FindWwwRoot();
        string indexHtml = File.ReadAllText(Path.Combine(wwwroot, "index.html"), Encoding.UTF8);
        string swJsPath = Path.Combine(wwwroot, "sw.js");
        string swJs = File.ReadAllText(swJsPath, Encoding.UTF8);
        string appJsPath = Path.Combine(wwwroot, "app.js");
        string appJs = File.ReadAllText(appJsPath, Encoding.UTF8);

        var indexVersions = VersionedAssetRx().Matches(indexHtml)
            .Select(m => m.Value)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(v => v, StringComparer.Ordinal)
            .ToList();

        var swVersions = VersionedAssetRx().Matches(swJs)
            .Select(m => m.Value)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(v => v, StringComparer.Ordinal)
            .ToList();

        Assert.Equal(3, indexVersions.Count);
        Assert.Equal(indexVersions, swVersions);

        // Verify CACHE_NAME matches the ?v= version tag
        string expectedTag = VersionedAssetRx().Match(indexHtml).Groups[1].Value;
        Assert.Contains($"nx-litewebmail-shell-v{expectedTag}", swJs, StringComparison.Ordinal);

        // Verify zero BMP dingbats, emojis, or em-dashes in app.js and sw.js
        Assert.False(DingbatOrEmojiRx().IsMatch(appJs), "wwwroot/app.js must not contain BMP dingbats or emojis.");
        Assert.DoesNotContain("\u2014", appJs, StringComparison.Ordinal);
        Assert.False(DingbatOrEmojiRx().IsMatch(swJs), "wwwroot/sw.js must not contain BMP dingbats or emojis.");
        Assert.DoesNotContain("\u2014", swJs, StringComparison.Ordinal);

        // Verify active session Bearer tokens are never stored in localStorage (strictly sessionStorage)
        Assert.DoesNotContain("localStorage.setItem(ACCOUNTS_STORAGE_KEY", appJs, StringComparison.Ordinal);
        Assert.DoesNotContain("localStorage.getItem(ACCOUNTS_STORAGE_KEY", appJs, StringComparison.Ordinal);
        Assert.DoesNotContain("localStorage.setItem(TAB_TOKEN_KEY", appJs, StringComparison.Ordinal);
        Assert.DoesNotContain("localStorage.getItem(TAB_TOKEN_KEY", appJs, StringComparison.Ordinal);
        Assert.Contains("sessionStorage.setItem(ACCOUNTS_STORAGE_KEY", appJs, StringComparison.Ordinal);
        Assert.Contains("sessionStorage.getItem(ACCOUNTS_STORAGE_KEY", appJs, StringComparison.Ordinal);
        Assert.Contains("sessionStorage.setItem(TAB_TOKEN_KEY", appJs, StringComparison.Ordinal);
        Assert.Contains("sessionStorage.getItem(TAB_TOKEN_KEY", appJs, StringComparison.Ordinal);

        // Verify app.js and sw.js syntax via node --check
        AssertNodeCheckPasses(appJsPath);
        AssertNodeCheckPasses(swJsPath);
    }

    [Fact]
    public void BrandAndTypographyHygiene_EnforcedOnIndexHtmlAndReadme()
    {
        string repoRoot = FindRepoRoot();
        string indexHtmlPath = Path.Combine(FindWwwRoot(), "index.html");
        string readmePath = Path.Combine(repoRoot, "README.md");

        foreach (var (label, fullPath) in new[] { ("wwwroot/index.html", indexHtmlPath), ("README.md", readmePath) })
        {
            string text = File.ReadAllText(fullPath, Encoding.UTF8);
            Assert.DoesNotContain("\u2014", text, StringComparison.Ordinal);
            Assert.DoesNotContain("&" + "mdash;", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("&#" + "8212;", text, StringComparison.Ordinal);
            Assert.False(DingbatOrEmojiRx().IsMatch(text), $"{label} must not contain emojis or BMP dingbats.");
            Assert.False(CapitalizedBrandRx().IsMatch(text), $"{label} must always use lowercase 'nextxch'.");
        }

        string readme = File.ReadAllText(readmePath, Encoding.UTF8);
        Assert.Contains("sessionStorage", readme, StringComparison.Ordinal);
        Assert.DoesNotContain("RequireHttpsCookies", readme, StringComparison.Ordinal);
        Assert.DoesNotContain("SameSite=Strict", readme, StringComparison.OrdinalIgnoreCase);
    }
}
