using Nextxch.LiteWebmail.Services;
using Xunit;

namespace Nextxch.LiteWebmail.Tests;

public sealed class BulkUidGroupingTests
{
    [Fact]
    public void DescendingContiguousUidsBecomeSingleAscendingRange()
    {
        var ranges = ImapMailService.GroupContiguousUidRanges([95724u, 95723u, 95722u, 95721u]);

        Assert.Single(ranges);
        Assert.Equal(95721u, ranges[0].Start.Id);
        Assert.Equal(95724u, ranges[0].End.Id);
        Assert.DoesNotContain(',', ranges[0].ToString());
    }

    [Fact]
    public void NonContiguousUidsSplitIntoAscendingCommaFreeRanges()
    {
        var ranges = ImapMailService.GroupContiguousUidRanges([95724u, 95722u, 95721u, 95710u, 95722u, 0u]);

        Assert.Equal(3, ranges.Count);
        Assert.Equal((95710u, 95710u), (ranges[0].Start.Id, ranges[0].End.Id));
        Assert.Equal((95721u, 95722u), (ranges[1].Start.Id, ranges[1].End.Id));
        Assert.Equal((95724u, 95724u), (ranges[2].Start.Id, ranges[2].End.Id));
        Assert.All(ranges, r =>
        {
            Assert.True(r.Start.Id <= r.End.Id);
            Assert.DoesNotContain(',', r.ToString());
        });
    }

    [Fact]
    public void LargeContiguousSelectionChunksAtBatchLimit()
    {
        var input = Enumerable.Range(1000, 60).Select(x => (uint)x).Reverse().ToArray();
        var ranges = ImapMailService.GroupContiguousUidRanges(input, maxTotal: 500, maxBatch: 25);

        Assert.Equal(3, ranges.Count);
        Assert.Equal((1000u, 1024u), (ranges[0].Start.Id, ranges[0].End.Id));
        Assert.Equal((1025u, 1049u), (ranges[1].Start.Id, ranges[1].End.Id));
        Assert.Equal((1050u, 1059u), (ranges[2].Start.Id, ranges[2].End.Id));
    }
}
