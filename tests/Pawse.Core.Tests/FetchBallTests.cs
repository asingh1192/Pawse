using Xunit;

namespace Pawse.Core.Tests;

public class FetchBallTests
{
    [Fact]
    public void DropInPlaceFinishesItsHopsBeforeTheDogCanChase()
    {
        var ball = new FetchBall(310, 240, 0, 0);
        ball.Advance(0.1, 800, 600);
        Assert.False(ball.Stopped);
        double first = ball.Elevation;
        ball.Advance(0.17, 800, 600);
        double contact = ball.Elevation;
        ball.Advance(0.06, 800, 600);
        Assert.True(contact < ball.Elevation && ball.Elevation < first);
        ball.Advance(1, 800, 600);
        Assert.True(ball.Stopped);
        Assert.Equal(0, ball.Elevation);
        Assert.Equal(310, ball.X);
        Assert.Equal(240, ball.Y);
    }

    [Fact]
    public void WallReflectionDuringHopDoesNotResetBounceOrPullBallDownscreen()
    {
        var nearWall = new FetchBall(760, 120, 1200, 0);
        var unobstructed = new FetchBall(100, 120, 1200, 0);
        nearWall.Advance(0.1, 800, 600);
        unobstructed.Advance(0.1, 800, 600);
        Assert.True(nearWall.X < 760);
        Assert.True(nearWall.Elevation > 0);
        Assert.Equal(unobstructed.Elevation, nearWall.Elevation);
        nearWall.Advance(4, 800, 600);
        Assert.True(nearWall.Stopped);
        Assert.Equal(120, nearWall.Y);
    }

    [Fact]
    public void SidewaysFlickKeepsHeightAndHarderThrowTravelsFarther()
    {
        var gentle = new FetchBall(100, 270, 240, 0);
        var hard = new FetchBall(100, 270, 900, 0);
        gentle.Advance(4, 1600, 900);
        hard.Advance(4, 1600, 900);
        Assert.True(gentle.Stopped && hard.Stopped);
        Assert.True(hard.X > gentle.X && gentle.X > 100);
        Assert.Equal(270, hard.Y);
    }

    [Fact]
    public void DiagonalThrowMaintainsAngleUntilImpact()
    {
        var ball = new FetchBall(100, 400, 800, -400);
        ball.Advance(0.2, 1200, 800);
        Assert.True(ball.Y < 400);
        Assert.Equal(ball.X - 100, 2 * (400 - ball.Y), 6);
    }

    [Theory]
    [InlineData(-1600, -1600)]
    [InlineData(1600, -1600)]
    [InlineData(-1600, 1600)]
    [InlineData(1600, 1600)]
    public void CornerReboundsStayInsideAndSettle(double vx, double vy)
    {
        var ball = new FetchBall(160, 160, vx, vy);
        ball.Advance(0.1, 320, 320);
        double x = ball.X, y = ball.Y;
        ball.Advance(0.05, 320, 320);
        Assert.True((ball.X - x) * vx < 0 && (ball.Y - y) * vy < 0);
        for (int i = 0; i < 100; i++)
        {
            ball.Advance(0.05, 320, 320);
            Assert.InRange(ball.X, 13, 307);
            Assert.InRange(ball.Y, 13, 307);
        }
        Assert.True(ball.Stopped);
    }
}
