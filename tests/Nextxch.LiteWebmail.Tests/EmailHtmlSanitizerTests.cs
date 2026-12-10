using Nextxch.LiteWebmail.Services;
using Xunit;

namespace Nextxch.LiteWebmail.Tests;

public sealed class EmailHtmlSanitizerTests
{
    private readonly EmailHtmlSanitizer _sanitizer = new();

    [Fact]
    public void StripsScriptsIframesAndEventHandlers()
    {
        string evil = """
            <div>
              <p onclick="alert(1)">Hello</p>
              <script>alert('xss')</script>
              <iframe src="https://evil.example"></iframe>
              <a href="javascript:alert(2)">Click</a>
              <a href="https://nextxch.com">Safe Link</a>
            </div>
            """;

        var (clean, hasRemote) = _sanitizer.Sanitize(evil, null, allowRemoteImages: false);

        Assert.False(hasRemote);
        Assert.DoesNotContain("<script", clean, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<iframe", clean, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("onclick", clean, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("javascript:", clean, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("https://nextxch.com", clean);
        Assert.Contains("rel=\"noopener noreferrer\"", clean);
        Assert.Contains("target=\"_blank\"", clean);
    }

    [Fact]
    public void GatesRemoteImagesAndResolvesCidInlineImages()
    {
        string html = """
            <div>
              <img src="https://tracker.example/pixel.png" />
              <img src="cid:logo@mail" alt="Logo" />
            </div>
            """;
        var cidMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["logo@mail"] = "data:image/png;base64,iVBORw0KGgo="
        };

        var (blockedHtml, hasRemote1) = _sanitizer.Sanitize(html, cidMap, allowRemoteImages: false);
        Assert.True(hasRemote1);
        Assert.DoesNotContain("https://tracker.example/pixel.png", blockedHtml);
        Assert.Contains("data:image/png;base64,iVBORw0KGgo=", blockedHtml);

        var (allowedHtml, hasRemote2) = _sanitizer.Sanitize(html, cidMap, allowRemoteImages: true);
        Assert.True(hasRemote2);
        Assert.Contains("https://tracker.example/pixel.png", allowedHtml);
        Assert.Contains("data:image/png;base64,iVBORw0KGgo=", allowedHtml);
    }

    [Fact]
    public void PlainTextToSafeHtml_EscapesHtmlAndAutoLinksUrls()
    {
        string html = EmailHtmlSanitizer.PlainTextToSafeHtml("Hi <script>x</script> see https://nextxch.com/docs/");
        Assert.DoesNotContain("<script>", html);
        Assert.Contains("&lt;script&gt;", html);
        Assert.Contains("href=\"https://nextxch.com/docs/\"", html);
    }

    [Fact]
    public void StripsOverlayCssPropertiesAndNormalizesProtocolRelativeImages()
    {
        string html = """
            <div style="position:fixed;top:0;left:0;z-index:99999;color:red">
              <img src="//cdn.example.com/banner.jpg" />
            </div>
            """;

        var (clean, hasRemote) = _sanitizer.Sanitize(html, null, allowRemoteImages: true);

        Assert.True(hasRemote);
        Assert.DoesNotContain("position", clean, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("z-index", clean, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("https://cdn.example.com/banner.jpg", clean);
    }

    [Fact]
    public void BlocksExternalUrlsAcrossAllCssPropertiesAndSrcsetWhenRemoteBlocked()
    {
        string html = """
            <div>
              <ul style="list-style-image: url('https://tracker.evil/px1.gif')"><li style="content: url(//tracker.evil/px2.png)">Item</li></ul>
              <img src="https://tracker.evil/main.jpg" srcset="https://tracker.evil/2x.jpg 2x" />
            </div>
            """;

        var (clean, hasRemote) = _sanitizer.Sanitize(html, null, allowRemoteImages: false);

        Assert.True(hasRemote);
        Assert.DoesNotContain("tracker.evil", clean, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("srcset", clean, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void UnwrapsFormAndCustomContainersWhileDroppingActiveSubtrees()
    {
        string html = """
            <form action="https://evil.example/steal">
              <script>alert('xss')</script>
              <style>body { color: red; }</style>
              <custom-wrapper>
                <p onclick="alert(2)">Guthaben aufladen</p>
              </custom-wrapper>
            </form>
            """;

        var (clean, _) = _sanitizer.Sanitize(html, null, allowRemoteImages: false);

        Assert.DoesNotContain("<form", clean, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<script", clean, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("alert('xss')", clean, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("color: red", clean, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("onclick", clean, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Guthaben aufladen", clean);
    }
}
