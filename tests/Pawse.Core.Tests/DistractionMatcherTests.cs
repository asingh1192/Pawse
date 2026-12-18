using Pawse.Core;
using Xunit;

namespace Pawse.Core.Tests;

public class DistractionMatcherTests
{
    private readonly DistractionMatcher _matcher = new();

    [Theory]
    [InlineData("Lo-fi beats to study to - YouTube - Google Chrome", "YouTube")]
    [InlineData("Instagram - Google Chrome", "Instagram")]
    [InlineData("Home / X - Mozilla Firefox", "Twitter/X")]
    [InlineData("Twitter - Microsoft Edge", "Twitter/X")]
    [InlineData("Netflix - Google Chrome", "Netflix")]
    [InlineData("Prime Video - Google Chrome", "Prime Video")]
    public void MatchesDefaultDistractions(string title, string expected)
    {
        Assert.Equal(expected, _matcher.Match(title));
    }

    [Theory]
    [InlineData("Amazon.in: Buy shoes online - Google Chrome")] // bare "Prime" must not match
    [InlineData("Xylophone lessons - YouTube Music")] // contains YouTube, so this DOES match; see below
    [InlineData("Program.cs - Visual Studio Code")]
    [InlineData("Inbox (3) - Gmail - Google Chrome")]
    [InlineData("")]
    [InlineData(null)]
    public void CleanTitlesDoNotMatch(string? title)
    {
        if (title is not null && title.Contains("YouTube"))
        {
            Assert.Equal("YouTube", _matcher.Match(title));
            return;
        }

        Assert.Null(_matcher.Match(title));
    }

    [Fact]
    public void BareXDoesNotMatch()
    {
        Assert.Null(_matcher.Match("Project X report.docx - Word"));
        Assert.Null(_matcher.Match("Xbox Game Bar"));
    }
}

public class ExclusionsTests
{
    [Theory]
    [InlineData("1Password", true)]
    [InlineData("bitwarden.exe", true)]
    [InlineData("KeePassXC", true)]
    [InlineData("chrome", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void DefaultExclusions(string? process, bool expected)
    {
        Assert.Equal(expected, Exclusions.IsExcluded(process));
    }
}
