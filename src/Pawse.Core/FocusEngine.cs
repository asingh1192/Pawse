namespace Pawse.Core;

public enum FocusPhase
{
    /// <summary>No distraction in front. Dog wanders.</summary>
    Clean,

    /// <summary>Distraction in front, patience timer counting down. Dog sits, stationary.</summary>
    Watching,

    /// <summary>Patience ran out. Short warning; grab the dog to snooze.</summary>
    Warning,

    /// <summary>Grabbed in time. Shrinking snooze counting down.</summary>
    Snoozed,

    /// <summary>Warning expired. Phase 3 shows the slap; Phase 4 closes the tab.</summary>
    Slapped,
}

/// <summary>Strict-mode numbers (design doc §5.2). Patience is adjustable for testing.</summary>
public sealed class FocusSettings
{
    public double PatienceSeconds { get; set; } = 60;
    public double WarningSeconds { get; set; } = 3;
    public IReadOnlyList<double> SnoozeSeconds { get; set; } = [70, 30, 10];
    public double SnoozeResetAwaySeconds { get; set; } = 600;
}

/// <summary>
/// The Phase 3 brain: patience timer, strict warning, shrinking snoozes,
/// whitelist. Pure logic — the app feeds it foreground changes and time,
/// and renders whatever phase it reports. It never closes anything itself;
/// it raises <see cref="SlapDue"/> and Phase 4's tab closer will act on it.
///
/// Drift pause (user's rule, 18 Dec 2026): leaving a distraction pauses the
/// drift session instead of resetting it, so tab-switching cannot farm a
/// fresh timer. Returning within the reset window (10 min) resumes exactly
/// where it left off; away longer than that, everything resets fresh.
/// </summary>
public sealed class FocusEngine
{
    private readonly FocusSettings _settings;
    private readonly HashSet<string> _whitelist = new(StringComparer.OrdinalIgnoreCase);
    private double _secondsLeft;
    private double _awaySeconds;
    private string? _currentTitle;
    private FocusPhase? _pausedPhase;
    private double _pausedSeconds;

    public FocusEngine(FocusSettings? settings = null)
    {
        _settings = settings ?? new FocusSettings();
    }

    public FocusPhase Phase { get; private set; } = FocusPhase.Clean;
    public string? CurrentDistraction { get; private set; }
    public string? CurrentTitle => _currentTitle;
    public double SecondsLeft => Math.Max(0, _secondsLeft);
    public int SnoozesUsed { get; private set; }
    public int SnoozesLeft => Math.Max(0, _settings.SnoozeSeconds.Count - SnoozesUsed);
    public IReadOnlyCollection<string> Whitelist => _whitelist;

    /// <summary>Raised once when a warning expires. Argument is the distraction name.</summary>
    public event Action<string>? SlapDue;

    public void RemoveWhitelist(string title) => _whitelist.Remove(title.Trim());

    public void LoadWhitelist(IEnumerable<string> titles)
    {
        foreach (string title in titles)
        {
            _whitelist.Add(title.Trim());
        }
    }

    /// <summary>Feed every foreground change. Pass the matched distraction name
    /// (or null when clean/excluded) and the raw title for whitelist checks.</summary>
    public void OnForeground(string? distraction, string? title)
    {
        _currentTitle = title;
        if (title is not null && _whitelist.Contains(title.Trim()))
        {
            // Whitelisted page is clean in every phase — including right
            // after a slap, when the browser lands on this tab. Clear any
            // drift instead of pausing it, so it can never resume here.
            _pausedPhase = null;
            Phase = FocusPhase.Clean;
            CurrentDistraction = null;
            return;
        }

        if (distraction is null)
        {
            if (Phase is FocusPhase.Watching or FocusPhase.Warning or FocusPhase.Snoozed)
            {
                // Pause the drift, do not reset it.
                _pausedPhase = Phase;
                _pausedSeconds = _secondsLeft;
                Phase = FocusPhase.Clean;
                CurrentDistraction = null;
            }
            return;
        }

        _awaySeconds = 0;
        bool sameDrift = CurrentDistraction == distraction;
        CurrentDistraction = distraction;

        switch (Phase)
        {
            case FocusPhase.Clean when _pausedPhase is not null:
                // Resume the paused drift exactly where it left off.
                // A paused warning restarts its short countdown, so the dog
                // never slaps the instant the user lands back on the tab.
                Phase = _pausedPhase.Value;
                _secondsLeft = Phase == FocusPhase.Warning
                    ? _settings.WarningSeconds
                    : _pausedSeconds;
                _pausedPhase = null;
                break;
            case FocusPhase.Clean:
                StartWatching();
                break;
            case FocusPhase.Watching when !sameDrift:
                StartWatching(); // a different distraction gets its own patience
                break;
            // Warning/Snoozed/Slapped continue regardless of which distraction.
        }
    }

    public void Update(double deltaSeconds)
    {
        if (deltaSeconds <= 0)
        {
            return;
        }

        switch (Phase)
        {
            case FocusPhase.Clean:
                _awaySeconds += deltaSeconds;
                if (_awaySeconds >= _settings.SnoozeResetAwaySeconds)
                {
                    SnoozesUsed = 0;
                    _pausedPhase = null; // away long enough: fully fresh session
                    _awaySeconds = 0;
                }
                break;

            case FocusPhase.Watching:
            case FocusPhase.Warning:
            case FocusPhase.Snoozed:
            case FocusPhase.Slapped:
                _secondsLeft -= deltaSeconds;
                if (_secondsLeft <= 0)
                {
                    Advance();
                }
                break;
        }
    }

    /// <summary>The user grabbed the dog. During Warning this buys a snooze
    /// if any are left. Returns true when a snooze was granted.</summary>
    public bool GrabDog()
    {
        if (Phase != FocusPhase.Warning || SnoozesLeft == 0)
        {
            return false;
        }

        _secondsLeft = _settings.SnoozeSeconds[SnoozesUsed];
        SnoozesUsed++;
        Phase = FocusPhase.Snoozed;
        return true;
    }

    /// <summary>"Not a drift": whitelist the exact current page title forever.</summary>
    public bool WhitelistCurrent()
    {
        if (CurrentDistraction is null || string.IsNullOrWhiteSpace(_currentTitle))
        {
            return false;
        }

        _whitelist.Add(_currentTitle.Trim());
        _pausedPhase = null;
        Phase = FocusPhase.Clean;
        CurrentDistraction = null;
        return true;
    }

    /// <summary>Whitelist an exact title even when it is no longer the
    /// current foreground page (e.g. the dashboard is in front of it).</summary>
    public bool WhitelistTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return false;
        }
        _whitelist.Add(title.Trim());
        if (string.Equals(_currentTitle, title, StringComparison.Ordinal))
        {
            _pausedPhase = null;
            Phase = FocusPhase.Clean;
            CurrentDistraction = null;
        }
        return true;
    }

    /// <summary>Forget any paused drift without touching snooze count.
    /// Used when a safety recheck proves the countdown was running on a
    /// stale title: the user must not resume into an instant warning.</summary>
    public void ClearPausedDrift()
    {
        _pausedPhase = null;
        if (Phase != FocusPhase.Clean)
        {
            Phase = FocusPhase.Clean;
            CurrentDistraction = null;
        }
    }

    /// <summary>Pause/nap: forget the current drift. Snooze count is kept,
    /// so pausing cannot be used to farm fresh snoozes.</summary>
    public void Reset()
    {
        _pausedPhase = null;
        Phase = FocusPhase.Clean;
        CurrentDistraction = null;
        _secondsLeft = 0;
    }

    private void StartWatching()
    {
        Phase = FocusPhase.Watching;
        _secondsLeft = _settings.PatienceSeconds;
    }

    private void Advance()
    {
        switch (Phase)
        {
            case FocusPhase.Watching:
                Phase = FocusPhase.Warning;
                _secondsLeft = _settings.WarningSeconds;
                break;

            case FocusPhase.Snoozed:
                // Snooze over and still drifting: straight back to warning.
                Phase = FocusPhase.Warning;
                _secondsLeft = _settings.WarningSeconds;
                break;

            case FocusPhase.Warning:
                Phase = FocusPhase.Slapped;
                _secondsLeft = 2; // hold the slap pose
                if (CurrentDistraction is not null)
                {
                    SlapDue?.Invoke(CurrentDistraction);
                }
                break;

            case FocusPhase.Slapped:
                if (_currentTitle is not null && _whitelist.Contains(_currentTitle.Trim()))
                {
                    _pausedPhase = null;
                    Phase = FocusPhase.Clean;
                    CurrentDistraction = null;
                }
                else if (CurrentDistraction is not null)
                {
                    StartWatching(); // still drifting: fresh patience, same snooze count
                }
                else
                {
                    Phase = FocusPhase.Clean;
                }
                break;
        }
    }
}
