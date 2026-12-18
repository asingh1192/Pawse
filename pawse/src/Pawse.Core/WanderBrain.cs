namespace Pawse.Core;

/// <summary>
/// The dog's Phase 1 brain: wander along a horizontal lane, pause, sit, repeat.
/// Pure logic with no Windows APIs, so it can be unit-tested anywhere.
/// Coordinates are in device-independent pixels, X = left edge of the dog.
/// </summary>
public sealed class WanderBrain
{
    private readonly Random _random;
    private double _laneWidth;
    private double _dogWidth;
    private double _targetX;
    private double _restSecondsLeft;

    public WanderBrain(int? seed = null)
    {
        _random = seed is null ? new Random() : new Random(seed.Value);
    }

    public DogState State { get; private set; } = DogState.Idle;

    /// <summary>Left edge of the dog within the lane.</summary>
    public double X { get; private set; }

    /// <summary>+1 facing right, -1 facing left.</summary>
    public int Direction { get; private set; } = 1;

    public bool IsNapping => State == DogState.Sleep;

    /// <summary>True while the user is dragging the dog. Brain and facing freeze,
    /// so the grabbed pose never fidgets left/right.</summary>
    public bool IsHeld { get; private set; }

    public void BeginHold() => IsHeld = true;

    public void EndHold()
    {
        IsHeld = false;
        if (!IsNapping)
        {
            PickNewTarget();
        }
    }

    /// <summary>Walk speed in pixels per second. Slow enough to be relaxing, not distracting.</summary>
    public double WalkSpeed { get; set; } = 55;

    public void SetLane(double laneWidth, double dogWidth)
    {
        _laneWidth = Math.Max(0, laneWidth);
        _dogWidth = Math.Max(0, dogWidth);
        X = ClampToLane(X);
        _targetX = ClampToLane(_targetX);
    }

    /// <summary>Place the dog (e.g. after the user drops it). It will wander from there.</summary>
    public void PlaceAt(double x)
    {
        X = ClampToLane(x);
        if (!IsNapping && !IsHeld)
        {
            PickNewTarget();
        }
    }

    public void ToggleNap()
    {
        if (IsNapping)
        {
            State = DogState.Idle;
            _restSecondsLeft = 0.5;
        }
        else
        {
            State = DogState.Sleep;
        }
    }

    public void Wake()
    {
        if (IsNapping)
        {
            ToggleNap();
        }
    }

    /// <summary>Advance time. Returns the state after the update.</summary>
    public DogState Update(double deltaSeconds)
    {
        if (deltaSeconds <= 0 || IsNapping || IsHeld)
        {
            return State;
        }

        switch (State)
        {
            case DogState.Walk:
                StepTowardTarget(deltaSeconds);
                break;
            case DogState.Idle:
            case DogState.Sit:
                _restSecondsLeft -= deltaSeconds;
                if (_restSecondsLeft <= 0)
                {
                    PickNewTarget();
                }
                break;
            default:
                // Warn/Run/Slap/Grabbed are driven from outside in later phases.
                break;
        }

        return State;
    }

    private void StepTowardTarget(double deltaSeconds)
    {
        double remaining = _targetX - X;
        double step = WalkSpeed * deltaSeconds;

        if (Math.Abs(remaining) <= step)
        {
            X = _targetX;
            Rest();
            return;
        }

        Direction = Math.Sign(remaining);
        X = ClampToLane(X + Direction * step);
    }

    private void Rest()
    {
        // Mostly idle, sometimes sit and look attentive.
        State = _random.NextDouble() < 0.35 ? DogState.Sit : DogState.Idle;
        _restSecondsLeft = 2 + _random.NextDouble() * 4; // 2-6 seconds
    }

    private void PickNewTarget()
    {
        double maxX = Math.Max(0, _laneWidth - _dogWidth);
        _targetX = _random.NextDouble() * maxX;

        // Avoid pointless micro-walks.
        if (Math.Abs(_targetX - X) < 40)
        {
            _targetX = ClampToLane(X + (Direction * 120));
        }

        Direction = _targetX >= X ? 1 : -1;
        State = DogState.Walk;
    }

    private double ClampToLane(double x)
    {
        double maxX = Math.Max(0, _laneWidth - _dogWidth);
        return Math.Clamp(x, 0, maxX);
    }
}
