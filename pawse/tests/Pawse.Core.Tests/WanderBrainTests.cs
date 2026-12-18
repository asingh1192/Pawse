using Pawse.Core;
using Xunit;

namespace Pawse.Core.Tests;

public class WanderBrainTests
{
    private static WanderBrain BrainInLane(double laneWidth = 1000, double dogWidth = 128)
    {
        var brain = new WanderBrain(seed: 42);
        brain.SetLane(laneWidth, dogWidth);
        brain.PlaceAt(400);
        return brain;
    }

    [Fact]
    public void DogStaysInsideTheLane()
    {
        var brain = BrainInLane();
        for (int i = 0; i < 60 * 120; i++) // two simulated minutes at 60fps
        {
            brain.Update(1.0 / 60);
            Assert.InRange(brain.X, 0, 1000 - 128);
        }
    }

    [Fact]
    public void DogWalksAndRests()
    {
        var brain = BrainInLane();
        var seen = new HashSet<DogState>();
        double startX = brain.X;
        bool moved = false;

        for (int i = 0; i < 60 * 60; i++)
        {
            seen.Add(brain.Update(1.0 / 60));
            moved |= Math.Abs(brain.X - startX) > 50;
        }

        Assert.True(moved, "dog should wander away from its start");
        Assert.Contains(DogState.Walk, seen);
        Assert.True(seen.Contains(DogState.Idle) || seen.Contains(DogState.Sit),
            "dog should rest between walks");
    }

    [Fact]
    public void NapStopsMovementAndWakeResumes()
    {
        var brain = BrainInLane();
        brain.Update(0.1);
        brain.ToggleNap();
        Assert.Equal(DogState.Sleep, brain.State);

        double x = brain.X;
        for (int i = 0; i < 600; i++)
        {
            brain.Update(1.0 / 60);
        }
        Assert.Equal(x, brain.X);

        brain.ToggleNap();
        Assert.NotEqual(DogState.Sleep, brain.State);
    }

    [Fact]
    public void PlaceAtClampsToLane()
    {
        var brain = BrainInLane();
        brain.PlaceAt(-500);
        Assert.Equal(0, brain.X);
        brain.PlaceAt(99999);
        Assert.Equal(1000 - 128, brain.X);
    }

    [Fact]
    public void DirectionMatchesTravel()
    {
        var brain = BrainInLane();
        brain.PlaceAt(0); // target will be to the right or a rest first
        for (int i = 0; i < 60 * 30 && brain.State != DogState.Walk; i++)
        {
            brain.Update(1.0 / 60);
        }

        double before = brain.X;
        brain.Update(0.5);
        if (brain.State == DogState.Walk)
        {
            Assert.Equal(Math.Sign(brain.X - before), brain.Direction);
        }
    }
}
