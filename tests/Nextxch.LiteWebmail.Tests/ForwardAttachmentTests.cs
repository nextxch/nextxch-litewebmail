using Nextxch.LiteWebmail.Services;
using Xunit;

namespace Nextxch.LiteWebmail.Tests;

public sealed class ForwardAttachmentTests
{
    [Fact]
    public void ParseAttachmentIndices_ParsesAndDeduplicatesValidIndices()
    {
        var parsed = ImapMailService.ParseAttachmentIndices("0, 2, 2, 5, 1");
        Assert.Equal([0, 2, 5, 1], parsed);
    }

    [Fact]
    public void ParseAttachmentIndices_IgnoresInvalidNegativeAndOutOfRangeValues()
    {
        var parsed = ImapMailService.ParseAttachmentIndices("-1, abc, , 1000, 99999, 3, 0");
        Assert.Equal([3, 0], parsed);
    }

    [Fact]
    public void ParseAttachmentIndices_CapsAtHundredAndHandlesEmpty()
    {
        Assert.Empty(ImapMailService.ParseAttachmentIndices(null));
        Assert.Empty(ImapMailService.ParseAttachmentIndices("   "));

        string big = string.Join(",", Enumerable.Range(0, 150));
        var parsed = ImapMailService.ParseAttachmentIndices(big);
        Assert.Equal(100, parsed.Count);
        Assert.Equal(0, parsed[0]);
        Assert.Equal(99, parsed[99]);
    }
}
