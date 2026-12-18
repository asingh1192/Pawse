using Pawse.Core;
using Xunit;

namespace Pawse.Core.Tests;

public class ShellOverlaysTests
{
    [Theory]
    [InlineData("ShellExperienceHost", "Quick settings", true)]
    [InlineData("ShellExperienceHost", "Calendar", true)]
    [InlineData("StartMenuExperienceHost", "Start", true)]
    [InlineData("SearchHost", "Search", true)]
    [InlineData("TextInputHost", "", true)]
    [InlineData("explorer", "Start", true)]
    [InlineData("explorer", "Task Switching", true)]
    [InlineData("Pawse", "Pawse — watcher debug", true)]
    [InlineData("explorer", "Downloads - File Explorer", false)] // real folder window counts
    [InlineData("chrome", "video - YouTube - Google Chrome", false)]
    [InlineData("Code", "Program.cs - Visual Studio Code", false)]
    public void ShellPanelsAreIgnoredRealAppsAreNot(string process, string title, bool expected)
    {
        Assert.Equal(expected, ShellOverlays.IsIgnored(process, title));
    }

    [Fact]
    public void HeldDogDoesNotFidget()
    {
        var brain = new WanderBrain(seed: 7);
        brain.SetLane(1000, 128);
        brain.PlaceAt(400);
        brain.BeginHold();
        int direction = brain.Direction;

        for (int i = 0; i < 50; i++)
        {
            brain.PlaceAt(400 + i * 5); // user dragging right
            brain.Update(1.0 / 60);
            Assert.Equal(direction, brain.Direction); // facing never flips while held
        }

        brain.EndHold();
        Assert.False(brain.IsHeld);
    }
}
