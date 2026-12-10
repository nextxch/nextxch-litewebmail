using System.Text;
using MailKit;
using MimeKit;
using Nextxch.LiteWebmail.Services;
using Xunit;

namespace Nextxch.LiteWebmail.Tests;

public sealed class MimeAttachmentExtractionTests
{
    private readonly EmailHtmlSanitizer _sanitizer = new();

    private static readonly byte[] TinyPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+X2ZcAAAAASUVORK5CYII=");

    [Fact]
    public void AppleMailInlinePdfWithSplitHtml_ExtractsPdfAndTrailingText()
    {
        var msg = new MimeMessage();
        var mixed = new Multipart("mixed");

        // Apple Mail often emits an empty first text/html before an inline PDF and puts text after it
        mixed.Add(new TextPart("html") { Text = "<html><body><br></body></html>" });

        var pdfBytes = Encoding.ASCII.GetBytes("%PDF-1.4 fake plan content");
        var inlinePdf = new MimePart("application", "pdf")
        {
            Content = new MimeContent(new MemoryStream(pdfBytes)),
            ContentDisposition = new ContentDisposition(ContentDisposition.Inline) { FileName = "Plan.pdf" },
            ContentTransferEncoding = ContentEncoding.Base64,
            ContentId = "apple-pdf-1@icloud.com",
            FileName = "Plan.pdf"
        };
        mixed.Add(inlinePdf);

        mixed.Add(new TextPart("html") { Text = "<html><body><p>Anbei der aktuelle Plan.</p></body></html>" });
        msg.Body = mixed;

        var (safeHtml, _, _, attachments) = ImapMailService.ExtractMessageContent(msg, _sanitizer, allowRemoteImages: false);
        var downloadable = ImapMailService.GetDownloadableAttachments(msg);

        Assert.Contains("Anbei der aktuelle Plan.", safeHtml);
        Assert.Single(attachments);
        Assert.Equal("Plan.pdf", attachments[0].FileName);
        Assert.Equal("application/pdf", attachments[0].ContentType);
        Assert.True(attachments[0].SizeBytes > 0);
        Assert.Single(downloadable);
    }

    [Fact]
    public void EmptySanitizedHtml_FallsBackToPlainTextAlternative()
    {
        var msg = new MimeMessage();
        var alt = new Multipart("alternative");
        alt.Add(new TextPart("plain") { Text = "Fallback plain text content" });
        alt.Add(new TextPart("html") { Text = "<html><body><svg><rect width=\"10\" height=\"10\"/></svg></body></html>" });
        msg.Body = alt;

        var (safeHtml, plain, _, _) = ImapMailService.ExtractMessageContent(msg, _sanitizer, allowRemoteImages: false);

        Assert.Contains("Fallback plain text content", safeHtml);
        Assert.Contains("Fallback plain text content", plain);
    }

    [Fact]
    public void AppleMailObjectCidAttachment_NotHiddenByStrippedObjectTag()
    {
        var msg = new MimeMessage();
        var mixed = new Multipart("mixed");
        mixed.Add(new TextPart("html")
        {
            Text = "<html><body><object type=\"application/x-apple-msg-attachment\" data=\"cid:photo1@icloud.com\"></object></body></html>"
        });

        var inlineImg = new MimePart("image", "png")
        {
            Content = new MimeContent(new MemoryStream(TinyPng)),
            ContentDisposition = new ContentDisposition(ContentDisposition.Inline) { FileName = "Plan.png" },
            ContentTransferEncoding = ContentEncoding.Base64,
            ContentId = "photo1@icloud.com",
            FileName = "Plan.png"
        };
        mixed.Add(inlineImg);
        msg.Body = mixed;

        var (safeHtml, _, _, attachments) = ImapMailService.ExtractMessageContent(msg, _sanitizer, allowRemoteImages: false);
        var downloadable = ImapMailService.GetDownloadableAttachments(msg);

        Assert.Single(attachments);
        Assert.Equal("Plan.png", attachments[0].FileName);
        Assert.Single(downloadable);
        // Standalone inline image is also previewed inline in reader HTML
        Assert.Contains("data:image/png;base64,", safeHtml);
    }

    [Fact]
    public void ReferencedInlineCidLogo_RendersInHtmlAndStaysOutOfAttachmentBar()
    {
        var msg = new MimeMessage();
        var related = new Multipart("related");
        related.Add(new TextPart("html")
        {
            Text = "<html><body><p>Hello</p><img src=\"cid:logo%40brand.com\" alt=\"Logo\"></body></html>"
        });
        related.Add(new MimePart("image", "png")
        {
            Content = new MimeContent(new MemoryStream(TinyPng)),
            ContentDisposition = new ContentDisposition(ContentDisposition.Inline) { FileName = "logo.png" },
            ContentTransferEncoding = ContentEncoding.Base64,
            ContentId = "logo@brand.com",
            FileName = "logo.png"
        });
        msg.Body = related;

        var (safeHtml, _, _, attachments) = ImapMailService.ExtractMessageContent(msg, _sanitizer, allowRemoteImages: false);
        var downloadable = ImapMailService.GetDownloadableAttachments(msg);

        Assert.Contains("data:image/png;base64,", safeHtml);
        Assert.Empty(attachments);
        Assert.Empty(downloadable);
    }

    [Fact]
    public void AppleDoubleMultipart_SkipsAppleFileForkAndKeepsRealAttachment()
    {
        var msg = new MimeMessage();
        var mixed = new Multipart("mixed");
        mixed.Add(new TextPart("plain") { Text = "See attached" });

        var appleDouble = new Multipart("appledouble");
        appleDouble.Add(new MimePart("application", "applefile")
        {
            Content = new MimeContent(new MemoryStream([1, 2, 3, 4])),
            FileName = "._Plan.pdf"
        });
        appleDouble.Add(new MimePart("application", "pdf")
        {
            Content = new MimeContent(new MemoryStream(Encoding.ASCII.GetBytes("%PDF-1.4"))),
            ContentDisposition = new ContentDisposition(ContentDisposition.Inline) { FileName = "Plan.pdf" },
            FileName = "Plan.pdf"
        });
        mixed.Add(appleDouble);
        msg.Body = mixed;

        var (_, _, _, attachments) = ImapMailService.ExtractMessageContent(msg, _sanitizer, allowRemoteImages: false);
        Assert.Single(attachments);
        Assert.Equal("Plan.pdf", attachments[0].FileName);
    }

    [Fact]
    public void HasAttachments_DetectsInlinePdfAndIgnoresRelatedCidImage()
    {
        var appleMixed = new BodyPartMultipart(new ContentType("multipart", "mixed"), string.Empty);
        appleMixed.BodyParts.Add(new BodyPartText(new ContentType("text", "html"), "1"));
        appleMixed.BodyParts.Add(new BodyPartBasic(new ContentType("application", "pdf"), "2")
        {
            ContentId = "<apple-pdf@icloud.com>",
            ContentDisposition = new ContentDisposition(ContentDisposition.Inline) { FileName = "Plan.pdf" }
        });
        Assert.True(ImapMailService.HasAttachments(appleMixed));

        var relatedOnly = new BodyPartMultipart(new ContentType("multipart", "related"), string.Empty);
        relatedOnly.BodyParts.Add(new BodyPartText(new ContentType("text", "html"), "1"));
        relatedOnly.BodyParts.Add(new BodyPartBasic(new ContentType("image", "png"), "2")
        {
            ContentId = "<logo@brand.com>",
            ContentDisposition = new ContentDisposition(ContentDisposition.Inline) { FileName = "logo.png" }
        });
        Assert.False(ImapMailService.HasAttachments(relatedOnly));
    }
}
