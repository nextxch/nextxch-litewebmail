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
/// service-worker asset parity, and JS hygiene tests for nextxch-litewebmail.
/// </summary>
public sealed partial class HttpSecurityAndEndpointsTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public HttpSecurityAndEndpointsTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    private static string FindWwwRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(dir.FullName, "src", "Nextxch.LiteWebmail", "wwwroot");
            if (Directory.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }
        throw new InvalidOperationException("Could not locate src/Nextxch.LiteWebmail/wwwroot above test output directory.");
    }

    [GeneratedRegex(@"/(?:app\.css|app\.js|vendor/signalr\.min\.js)\?v=([A-Za-z0-9._\-]+)", RegexOptions.CultureInvariant)]
    private static partial Regex VersionedAssetRx();

    [GeneratedRegex(@"[\u2600-\u27BF\u2B50\u2B55]|\p{Cs}", RegexOptions.CultureInvariant)]
    private static partial Regex DingbatOrEmojiRx();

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

    [Fact]
    public async Task CswshGuard_BlocksForeignOriginOnHubNegotiate()
    {
        using var foreignReq = new HttpRequestMessage(HttpMethod.Post, "/hubs/mail/negotiate?negotiateVersion=1");
        foreignReq.Headers.Add("Origin", "https://evil.attacker.example");

        var foreignResp = await _client.SendAsync(foreignReq);
        Assert.Equal(HttpStatusCode.Forbidden, foreignResp.StatusCode);
        using (var doc = JsonDocument.Parse(await foreignResp.Content.ReadAsStringAsync()))
        {
            Assert.Equal("CROSS_ORIGIN_BLOCKED", doc.RootElement.GetProperty("error").GetString());
        }

        // Same-origin request passes CSWSH check and then fails realtime ticket auth with 401
        using var sameOriginReq = new HttpRequestMessage(HttpMethod.Post, "/hubs/mail/negotiate?negotiateVersion=1");
        sameOriginReq.Headers.Add("Origin", "http://localhost");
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
    public async Task PublicEndpoints_HealthManifestAndConfig_Return200()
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
    }

    [Fact]
    public void ServiceWorkerAndIndexHtml_MatchVersionedAssets_AndAppJsPassesNodeCheckWithZeroDingbats()
    {
        string wwwroot = FindWwwRoot();
        string indexHtml = File.ReadAllText(Path.Combine(wwwroot, "index.html"), Encoding.UTF8);
        string swJs = File.ReadAllText(Path.Combine(wwwroot, "sw.js"), Encoding.UTF8);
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

        // Verify zero BMP dingbats, emojis, or em-dashes in app.js
        Assert.False(DingbatOrEmojiRx().IsMatch(appJs), "wwwroot/app.js must not contain BMP dingbats or emojis.");
        Assert.DoesNotContain("\u2014", appJs, StringComparison.Ordinal);

        // Verify app.js syntax via node --check
        var psi = new ProcessStartInfo("node", $"--check \"{appJsPath}\"")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start node process.");
        string stderr = proc.StandardError.ReadToEnd();
        proc.WaitForExit(15_000);
        Assert.True(proc.HasExited && proc.ExitCode == 0, $"node --check failed on wwwroot/app.js: {stderr}");
    }
}
