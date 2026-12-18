using Pawse.Core;
using Xunit;

namespace Pawse.Core.Tests;

public class FocusEngineTests
{
    private static FocusEngine Engine(double patience = 60)
    {
        return new FocusEngine(new FocusSettings { PatienceSeconds = patience });
    }

    private static void Tick(FocusEngine engine, double seconds)
    {
        for (double t = 0; t < seconds; t += 0.1)
        {
            engine.Update(0.1);
        }
    }

    [Fact]
    public void WatchingThenWarningThenSlap()
    {
        var engine = Engine(patience: 10);
        string? slapped = null;
        engine.SlapDue += name => slapped = name;

        engine.OnForeground("YouTube", "video - YouTube - Chrome");
        Assert.Equal(FocusPhase.Watching, engine.Phase);

        Tick(engine, 10.2);
        Assert.Equal(FocusPhase.Warning, engine.Phase);

        Tick(engine, 3.2);
        Assert.Equal(FocusPhase.Slapped, engine.Phase);
        Assert.Equal("YouTube", slapped);
    }

    [Fact]
    public void LeavingPausesTheDriftAndReturningResumesIt()
    {
        var engine = Engine(patience: 10);
        engine.OnForeground("YouTube", "video - YouTube - Chrome");
        Tick(engine, 9); // 1s of patience left
        engine.OnForeground(null, "Program.cs - VS Code");
        Assert.Equal(FocusPhase.Clean, engine.Phase);
        Tick(engine, 60); // away a minute: still paused, not reset

        engine.OnForeground("YouTube", "video - YouTube - Chrome");
        Assert.Equal(FocusPhase.Watching, engine.Phase);
        Tick(engine, 1.2); // only the remaining ~1s, not a fresh 10
        Assert.Equal(FocusPhase.Warning, engine.Phase);
    }

    [Fact]
    public void SnoozeSurvivesTabSwitchAndResumes()
    {
        var engine = Engine(patience: 1);
        engine.OnForeground("YouTube", "video - YouTube - Chrome");
        Tick(engine, 1.2);
        Assert.True(engine.GrabDog()); // 70s snooze
        Tick(engine, 20); // 50s left
        engine.OnForeground(null, "notes - Word");
        Tick(engine, 120);
        engine.OnForeground("YouTube", "video - YouTube - Chrome");
        Assert.Equal(FocusPhase.Snoozed, engine.Phase);
        Assert.Equal(50, engine.SecondsLeft, precision: 0);
    }

    [Fact]
    public void AwayOverTenMinutesResetsEverything()
    {
        var engine = Engine(patience: 10);
        engine.OnForeground("YouTube", "video - YouTube - Chrome");
        Tick(engine, 9);
        engine.OnForeground(null, "Program.cs - VS Code");
        Tick(engine, 601);
        engine.OnForeground("YouTube", "video - YouTube - Chrome");
        Tick(engine, 9);
        Assert.Equal(FocusPhase.Watching, engine.Phase); // fresh patience
    }

    [Fact]
    public void GrabBuysShrinkingSnoozesThenRunsOut()
    {
        var engine = Engine(patience: 1);

        double[] snoozes = [70, 30, 10];
        for (int i = 0; i < 3; i++)
        {
            engine.OnForeground("Instagram", "Instagram - Chrome");
            Tick(engine, 1.2); // patience (1s) -> warning
            Assert.Equal(FocusPhase.Warning, engine.Phase);
            Assert.True(engine.GrabDog());
            Assert.Equal(FocusPhase.Snoozed, engine.Phase);
            Assert.Equal(snoozes[i], engine.SecondsLeft, precision: 0);
            Tick(engine, snoozes[i] + 0.2); // burn exactly this snooze -> warning again
        }

        Assert.Equal(0, engine.SnoozesLeft);
        Assert.False(engine.GrabDog()); // no snoozes left: slap is coming
    }

    [Fact]
    public void SnoozesResetAfterTenMinutesAway()
    {
        var engine = Engine(patience: 1);
        engine.OnForeground("Netflix", "Netflix - Chrome");
        Tick(engine, 1.2);
        Assert.True(engine.GrabDog());
        Assert.Equal(2, engine.SnoozesLeft);

        engine.OnForeground(null, "notes - Word");
        Tick(engine, 601);
        Assert.Equal(3, engine.SnoozesLeft);
    }

    [Fact]
    public void WhitelistMakesExactTitleClean()
    {
        var engine = Engine(patience: 1);
        engine.OnForeground("YouTube", "DSA lecture 12 - YouTube - Chrome");
        Assert.True(engine.WhitelistCurrent());
        Assert.Equal(FocusPhase.Clean, engine.Phase);

        engine.OnForeground("YouTube", "DSA lecture 12 - YouTube - Chrome");
        Assert.Equal(FocusPhase.Clean, engine.Phase);

        // A different video is still a distraction.
        engine.OnForeground("YouTube", "funny cats - YouTube - Chrome");
        Assert.Equal(FocusPhase.Watching, engine.Phase);
    }
}
