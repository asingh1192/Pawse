namespace Pawse.Core;

// X and Y are the floor position. Gravity acts only on elevation above it.
public sealed class FetchBall(double x, double y, double vx, double vy)
{
    public const double Radius = 13;
    public double X { get; private set; } = x;
    public double Y { get; private set; } = y;
    private double _lift = Math.Clamp(235 + Math.Sqrt(vx * vx + vy * vy) * 0.16, 235, 540);
    public double Elevation { get; private set; }
    public bool Stopped => vx == 0 && vy == 0 && _lift == 0 && Elevation == 0;

    public void Advance(double seconds, double width, double height)
    {
        while (seconds > 0 && !Stopped)
        {
            double dt = Math.Min(seconds, 1.0 / 120);
            seconds -= dt;
            Bounce(dt);
            double speed = Math.Sqrt(vx * vx + vy * vy);
            if (speed == 0) continue;
            double next = Math.Max(0, speed - (470 + speed * 0.65) * dt);
            double travel = dt * (1 + next / speed) / 2;
            X = Reflect(X + vx * travel, width, ref vx);
            Y = Reflect(Y + vy * travel, height, ref vy);
            vx *= next / speed;
            vy *= next / speed;
        }
    }

    private void Bounce(double dt)
    {
        if (_lift == 0 && Elevation == 0) return;
        const double gravity = 1800;
        Elevation += _lift * dt - gravity * dt * dt / 2;
        _lift -= gravity * dt;
        if (Elevation > 0) return;

        Elevation = 0;
        _lift *= -0.58;
        if (_lift < 75) _lift = 0;
    }

    private static double Reflect(double position, double length, ref double velocity)
    {
        double edge = Math.Clamp(position, Radius, length - Radius);
        if (position == edge) return position;
        velocity *= -0.78;
        return edge + (edge - position) * 0.78;
    }
}
