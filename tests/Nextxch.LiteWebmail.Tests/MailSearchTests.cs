using Nextxch.LiteWebmail.Services;
using Xunit;

namespace Nextxch.LiteWebmail.Tests;

public sealed class MailSearchTests
{
    [Fact]
    public void ParseSearchTerms_SplitsWhitespaceAndRespectsQuotedPhrases()
    {
        var terms = ImapMailService.ParseSearchTerms("amazon \"sonos sub 4\" rechnung");
        Assert.Equal(["amazon", "sonos sub 4", "rechnung"], terms);
    }

    [Fact]
    public void ParseSearchTerms_DeduplicatesAndCapsAtSixTerms()
    {
        var terms = ImapMailService.ParseSearchTerms("one ONE two three four five six seven eight");
        Assert.Equal(6, terms.Count);
        Assert.Equal("one", terms[0]);
        Assert.Equal("six", terms[5]);
    }

    [Fact]
    public void ParseSearchTerms_ReturnsEmptyForWhitespace()
    {
        Assert.Empty(ImapMailService.ParseSearchTerms("   \"\"   "));
    }
}
