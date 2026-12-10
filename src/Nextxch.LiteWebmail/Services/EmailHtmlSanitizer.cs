using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using Ganss.Xss;

namespace Nextxch.LiteWebmail.Services;

/// <summary>
/// Strict server-side HTML sanitizer for untrusted email bodies.
/// Strips active content, resolves cid: inline images to safe data: URIs, gates external http/https images
/// until explicitly requested by the user, and forces rel="noopener noreferrer" target="_blank" on links.
/// </summary>
public sealed partial class EmailHtmlSanitizer
{
    [GeneratedRegex(@"url\(\s*['""]?\s*(https?:|//)[^)]*\)", RegexOptions.IgnoreCase)]
    private static partial Regex ExternalCssUrlRegex();

    [GeneratedRegex(@"(https?://[^\s<""']+)", RegexOptions.IgnoreCase)]
    private static partial Regex PlainUrlRegex();

    private static readonly HtmlSanitizerOptions BaseOptions = BuildBaseOptions();

    // Non-content or active elements whose entire subtree (text + children) must be discarded when stripped.
    // All other disallowed wrapper tags (such as <form>, <picture>, or custom email wrappers) are unwrapped
    // so legitimate email body text inside them is never wiped out.
    private static readonly HashSet<string> DropSubtreeTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "script", "style", "head", "title", "iframe", "frame", "frameset",
        "object", "embed", "applet", "noscript", "template", "svg", "math",
        "canvas", "audio", "video", "source", "select", "option", "optgroup",
        "textarea", "button", "input", "base", "meta", "link", "xml",
        "o:officedocumentsettings", "w:worddocument"
    };

    private static HtmlSanitizerOptions BuildBaseOptions()
    {
        var opts = new HtmlSanitizerOptions();

        // Remove dangerous/interactive tags
        foreach (string tag in new[] { "script", "iframe", "frame", "frameset", "object", "embed", "applet", "form", "input", "button", "select", "textarea", "base", "meta", "link", "audio", "video", "source", "canvas", "svg", "math" })
        {
            opts.AllowedTags.Remove(tag);
        }

        // Allow safe email layout/typography attributes
        foreach (string attr in new[] { "class", "align", "valign", "bgcolor", "border", "cellpadding", "cellspacing", "width", "height", "colspan", "rowspan", "dir", "lang", "target", "rel" })
        {
            opts.AllowedAttributes.Add(attr);
        }

        // Strip CSS positioning/overlay properties to prevent UI redressing in compose/print contexts
        foreach (string prop in new[] { "position", "z-index", "top", "left", "right", "bottom", "behavior", "-moz-binding" })
        {
            opts.AllowedCssProperties.Remove(prop);
        }

        opts.AllowedSchemes.Clear();
        opts.AllowedSchemes.Add("http");
        opts.AllowedSchemes.Add("https");
        opts.AllowedSchemes.Add("mailto");
        opts.AllowedSchemes.Add("tel");
        opts.AllowedSchemes.Add("cid");
        opts.AllowedSchemes.Add("data");

        opts.AllowDataAttributes = false;
        return opts;
    }

    private static HtmlSanitizer CreateBaseSanitizer()
    {
        return new HtmlSanitizer(BaseOptions) { KeepChildNodes = true };
    }

    public (string SafeHtml, bool HasRemoteImages) Sanitize(
        string? rawHtml,
        IReadOnlyDictionary<string, string>? cidDataUris,
        bool allowRemoteImages)
    {
        if (string.IsNullOrWhiteSpace(rawHtml))
        {
            return (string.Empty, false);
        }

        bool hasRemoteImages = false;
        var sanitizer = CreateBaseSanitizer();

        sanitizer.RemovingTag += (_, e) =>
        {
            if (DropSubtreeTags.Contains(e.Tag.TagName))
            {
                e.Tag.InnerHtml = string.Empty;
            }
        };

        sanitizer.RemovingAttribute += (_, e) =>
        {
            // Keep safe inline data:image/* URIs only on <img>
            if (e.Tag.TagName.Equals("IMG", StringComparison.OrdinalIgnoreCase) &&
                e.Attribute.Name.Equals("src", StringComparison.OrdinalIgnoreCase) &&
                IsSafeImageDataUri(e.Attribute.Value))
            {
                e.Cancel = true;
            }
        };

        sanitizer.PostProcessNode += (_, e) =>
        {
            if (e.Node is not IElement el) return;

            // Block unsafe data: URIs anywhere except data:image/* on <img>
            if (!el.TagName.Equals("IMG", StringComparison.OrdinalIgnoreCase))
            {
                string? href = el.GetAttribute("href");
                if (href is not null && href.TrimStart().StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                {
                    el.RemoveAttribute("href");
                }
            }

            // Force safe link opening behavior
            if (el.TagName.Equals("A", StringComparison.OrdinalIgnoreCase) && el.HasAttribute("href"))
            {
                el.SetAttribute("target", "_blank");
                el.SetAttribute("rel", "noopener noreferrer");
            }

            // Handle inline CID images and remote image blocking
            if (el.TagName.Equals("IMG", StringComparison.OrdinalIgnoreCase))
            {
                string src = (el.GetAttribute("src") ?? string.Empty).Trim();
                if (src.StartsWith("cid:", StringComparison.OrdinalIgnoreCase))
                {
                    string rawCid = src[4..].Trim().Trim('<', '>');
                    string unescapedCid = Uri.UnescapeDataString(rawCid).Trim().Trim('<', '>');
                    if (cidDataUris is not null &&
                        (cidDataUris.TryGetValue(rawCid, out string? dataUri) ||
                         cidDataUris.TryGetValue(unescapedCid, out dataUri)))
                    {
                        el.SetAttribute("src", dataUri);
                    }
                    else
                    {
                        el.RemoveAttribute("src");
                    }
                }
                else if (src.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                         src.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                         src.StartsWith("//", StringComparison.Ordinal))
                {
                    hasRemoteImages = true;
                    if (!allowRemoteImages)
                    {
                        el.RemoveAttribute("src");
                        el.RemoveAttribute("srcset");
                        if (string.IsNullOrWhiteSpace(el.GetAttribute("alt")))
                        {
                            el.SetAttribute("alt", "[Image blocked]");
                        }
                    }
                    else if (src.StartsWith("//", StringComparison.Ordinal))
                    {
                        // Inside a sandboxed srcdoc iframe (opaque origin), protocol-relative URLs need an explicit scheme
                        el.SetAttribute("src", "https:" + src);
                    }
                }
                else if (src.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && !IsSafeImageDataUri(src))
                {
                    el.RemoveAttribute("src");
                }
            }

            // Gate external background attributes and ANY CSS url(...) (not just background-image)
            string? bg = el.GetAttribute("background");
            if (!string.IsNullOrWhiteSpace(bg))
            {
                string trimmedBg = bg.Trim();
                if (trimmedBg.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                    trimmedBg.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                    trimmedBg.StartsWith("//", StringComparison.Ordinal))
                {
                    hasRemoteImages = true;
                    if (!allowRemoteImages)
                    {
                        el.RemoveAttribute("background");
                    }
                    else if (trimmedBg.StartsWith("//", StringComparison.Ordinal))
                    {
                        el.SetAttribute("background", "https:" + trimmedBg);
                    }
                }
                else
                {
                    el.RemoveAttribute("background");
                }
            }

            if (!allowRemoteImages)
            {
                // Strip any secondary remote media attributes that could trigger passive network fetches
                if (el.HasAttribute("srcset")) { hasRemoteImages = true; el.RemoveAttribute("srcset"); }
                if (el.HasAttribute("poster")) { hasRemoteImages = true; el.RemoveAttribute("poster"); }
                if (el.HasAttribute("lowsrc")) { hasRemoteImages = true; el.RemoveAttribute("lowsrc"); }
                if (el.HasAttribute("dynsrc")) { hasRemoteImages = true; el.RemoveAttribute("dynsrc"); }
            }

            string? style = el.GetAttribute("style");
            if (!string.IsNullOrWhiteSpace(style) && ExternalCssUrlRegex().IsMatch(style))
            {
                hasRemoteImages = true;
                if (!allowRemoteImages)
                {
                    // Neutralize EVERY external url(...) regardless of CSS property (list-style-image, content, cursor, mask-image, border-image, background, etc.)
                    el.SetAttribute("style", ExternalCssUrlRegex().Replace(style, "none"));
                }
            }
        };

        string clean = sanitizer.Sanitize(rawHtml);
        return (clean, hasRemoteImages);
    }

    public static string PlainTextToSafeHtml(string? text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;

        string encoded = WebUtility.HtmlEncode(text);
        string linked = PlainUrlRegex().Replace(encoded, m =>
        {
            string url = m.Value;
            return $"<a href=\"{url}\" target=\"_blank\" rel=\"noopener noreferrer\">{url}</a>";
        });

        return $"<div style=\"white-space:pre-wrap;word-break:break-word;font-family:inherit;line-height:1.55;\">{linked}</div>";
    }

    private static bool IsSafeImageDataUri(string uri)
    {
        string u = uri.Trim();
        return u.StartsWith("data:image/png;base64,", StringComparison.OrdinalIgnoreCase) ||
               u.StartsWith("data:image/jpeg;base64,", StringComparison.OrdinalIgnoreCase) ||
               u.StartsWith("data:image/jpg;base64,", StringComparison.OrdinalIgnoreCase) ||
               u.StartsWith("data:image/gif;base64,", StringComparison.OrdinalIgnoreCase) ||
               u.StartsWith("data:image/webp;base64,", StringComparison.OrdinalIgnoreCase);
    }
}
