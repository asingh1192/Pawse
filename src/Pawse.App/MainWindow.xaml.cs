using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Pawse.Core;
using Pawse.Windows;

namespace Pawse.App;

/// <summary>
/// Phase 1: a transparent full-work-area overlay. The pixel dog wanders along
/// the bottom, can be dragged, naps on click, and lives in the system tray.
/// Clicks pass through everywhere except on the dog itself.
/// Phase 2: the watcher reports the foreground app/title; the dog sits up
/// attentively when a distraction is in front, hides during fullscreen
/// non-browser apps, and a debug window shows exactly what is seen.
/// Pausing or napping stops the watcher itself, not just the dog.
/// Phase 3: the focus engine runs the strict timer — patience countdown,
/// 3-second warning in the rearing warn pose, grab-to-snooze with shrinking
/// snoozes, "not a drift" whitelist. The slap pose shows at the end;
/// Phase 4: on warning the dog runs to the tab's close button (found via
/// UI Automation), rears up, and slaps it closed — aborting safely if the
/// button cannot be found or the tab changed. The dog does not move while
/// a distraction is being judged, except that deliberate run.
/// </summary>
public partial class MainWindow : Window
{
    private const double DogWidth = 128;

    private static readonly HashSet<string> BrowserProcesses =
        new(StringComparer.OrdinalIgnoreCase)
        { "chrome", "msedge", "brave", "opera", "opera_gx", "firefox", "vivaldi", "arc", "zen" };

    private readonly WanderBrain _brain = new();
    private readonly WindowWatcher _watcher = new();
    private DistractionMatcher _matcher = new();
    private readonly SettingsStore _settings;
    private FocusEngine _focus = null!; // created in constructor from settings
    private DebugWindow? _debug;
    private ForegroundWindow _foreground = ForegroundWindow.None;
    private string? _distraction;
    private Point? _slapTarget;      // close-button centre, in overlay DIPs
    private string? _slapTargetTab;
    private double _renderX;         // where the dog is drawn (brain X, or run position)
    private bool _renderXSet;
    private FocusPhase _lastPhase = FocusPhase.Clean;
    private string? _bubbleOverride;
    private DateTime _bubbleOverrideUntil;
    private DateTime _lastDriftVerify = DateTime.MinValue;
    private DateTime _ignoredSince = DateTime.MaxValue;
    private string? _lastDistractionTitle;
    private bool _wasOffDuty;
    private readonly Dictionary<DogState, BitmapSource> _sprites = new();
    private readonly DispatcherTimer _frameTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly DispatcherTimer _cursorTimer = new() { Interval = TimeSpan.FromMilliseconds(30) };
    private readonly DispatcherTimer _pollTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private readonly DispatcherTimer _singleClickTimer = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    private System.Windows.Forms.NotifyIcon? _tray;
    private System.Windows.Forms.ToolStripMenuItem? _pauseItem;
    private IntPtr _hwnd;
    private DogState _shownState = (DogState)(-1);
    private double _dogHeight = 104;
    private double _dogY;
    private double _fallVelocity;
    private bool _paused;
    private bool _dragging;
    private bool _warningPress;
    private TimeSpan _pressTime;
    private bool _ballDragging;
    private FetchBall? _flight;
    private bool _petClick;
    private bool _fetchChasing;
    private Point _ballPosition;
    private readonly Queue<(TimeSpan Time, Point Position)> _samples = new();
    private string? _reaction;
    private DateTime _petEffectUntil;
    private TimeSpan _scratchStart;
    private Point _dragStart;
    private double _dragOffsetX;
    private double _dragOffsetY;
    private TimeSpan _lastFrame;

    public MainWindow(SettingsStore settings, bool smokeTest = false)
    {
        _settings = settings;
        InitializeComponent();
        RebuildMatcher();
        _focus = new FocusEngine(CurrentFocusSettings());
        _focus.LoadWhitelist(_settings.Whitelist);
        _focus.SlapDue += OnSlapDue;
        LoadSprites();
        FitToWorkArea();
        if (smokeTest)
        {
            Closed += (_, _) => _watcher.Dispose();
            return;
        }
        BuildTrayIcon();

        Dog.MouseLeftButtonDown += OnDogMouseDown;
        Dog.MouseMove += OnDogMouseMove;
        Dog.MouseLeftButtonUp += OnDogMouseUp;
        Dog.LostMouseCapture += (_, _) =>
        {
            if (!_dragging) return;
            _dragging = false;
            _brain.EndHold();
            ReevaluateForeground();
        };
        _singleClickTimer.Tick += (_, _) =>
        {
            _singleClickTimer.Stop();
            ToggleDogNap();
        };
        DesktopBall.MouseLeftButtonDown += (_, e) =>
        {
            _ballDragging = DesktopBall.CaptureMouse();
            _samples.Clear();
            RecordBall(e.GetPosition(Stage));
            e.Handled = true;
        };
        DesktopBall.MouseMove += (_, e) =>
        {
            if (_ballDragging) RecordBall(e.GetPosition(Stage));
        };
        DesktopBall.MouseLeftButtonUp += (_, e) =>
        {
            if (!_ballDragging) return;
            RecordBall(e.GetPosition(Stage));
            _ballDragging = false;
            DesktopBall.ReleaseMouseCapture();
            var first = _samples.Peek();
            double seconds = Math.Max(0.016, (_clock.Elapsed - first.Time).TotalSeconds);
            Vector velocity = (_ballPosition - first.Position) / seconds;
            if (velocity.Length > 2400) velocity *= 2400 / velocity.Length;
            _flight = new FetchBall(_ballPosition.X, _ballPosition.Y, velocity.X, velocity.Y);
            DesktopBall.IsHitTestVisible = false;
            _bubbleOverrideUntil = DateTime.MinValue;
            e.Handled = true;
        };

        DesktopBall.LostMouseCapture += (_, _) => _ballDragging = false;
        _frameTimer.Tick += OnFrame;
        _cursorTimer.Tick += OnCursorPoll;
        _pollTimer.Tick += (_, _) => _watcher.Poll();
        _watcher.Changed += OnForegroundChanged;
        Loaded += (_, _) =>
        {
            _lastFrame = _clock.Elapsed;
            _frameTimer.Start();
            _cursorTimer.Start();
            _pollTimer.Start();
            UpdateWatcher();
            if (!_settings.HasSeenWelcome)
            {
                OpenDashboard();
            }
        };
        Closed += (_, _) =>
        {
            _watcher.Dispose();
            _tray?.Dispose();
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        OverlayWindow.MakeOverlay(_hwnd);
        OverlayWindow.SetClickThrough(_hwnd, clickThrough: true);
    }

    private void FitToWorkArea()
    {
        // Phase 1 lives on the primary monitor's work area (above the taskbar).
        Rect work = SystemParameters.WorkArea;
        Left = work.Left;
        Top = work.Top;
        Width = work.Width;
        Height = work.Height;
        _brain.SetLane(work.Width, DogWidth);
        _brain.PlaceAt(work.Width * 0.4);
        _dogY = LaneY();
    }

    private double LaneY() => Height - _dogHeight - 4;

    private void LoadSprites()
    {
        foreach (DogState state in Enum.GetValues<DogState>())
        {
            _sprites[state] = Companions.Sprite(_settings.Animal ?? Companion.Dog, state);
        }
        _shownState = (DogState)(-1);
        _petEffectUntil = DateTime.MinValue;
        ClawFlash.Visibility = Visibility.Collapsed;
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        TimeSpan now = _clock.Elapsed;
        double dt = Math.Min(0.05, (now - _lastFrame).TotalSeconds);
        _lastFrame = now;

        if (!_paused && !_brain.IsNapping)
        {
            _focus.Update(dt);
        }

        if (OffDuty != _wasOffDuty)
        {
            _wasOffDuty = OffDuty;
            UpdateWatcher();
        }

        VerifyDriftStillReal();
        if (!CanFetch)
        {
            CancelFetchForGuard();
        }
        else if (_flight is { } ball)
        {
            ball.Advance(dt, Width, Height);
            var next = new Point(ball.X, ball.Y);
            Vector travel = next - _ballPosition;
            BallSpin.Angle += (travel.X + travel.Y * 0.5) * 180 / (Math.PI * FetchBall.Radius);
            PositionBall(next, ball.Elevation);
            if (ball.Stopped)
            {
                _flight = null;
                _fetchChasing = true;
            }
        }

        if (_focus.Phase != _lastPhase)
        {
            if (_focus.Phase != FocusPhase.Clean)
            {
                _petEffectUntil = DateTime.MinValue;
            }
            if (_focus.Phase == FocusPhase.Warning)
            {
                _settings.BumpStat("warning");
                LocateTabCloseAsync();
            }
            if (_focus.Phase == FocusPhase.Clean)
            {
                _slapTarget = null;
                if (_renderXSet)
                {
                    _brain.PlaceAt(_renderX); // wander from wherever he ended up
                    _renderXSet = false;
                }
            }
            _lastPhase = _focus.Phase;
        }

        if (!_renderXSet)
        {
            _renderX = _brain.X;
        }

        if (!_dragging)
        {
            // While a distraction is being judged the dog stays put:
            // sitting/warning poses must never slide across the screen.
            // The one deliberate exception is the Phase 4 run to the tab.
            if (_fetchChasing && _focus.Phase == FocusPhase.Clean)
            {
                _renderXSet = true;
                double targetX = Math.Clamp(_ballPosition.X - DogWidth / 2, 0, Width - DogWidth);
                double targetY = Math.Clamp(_ballPosition.Y - _dogHeight / 2, 0, LaneY());
                double dx = targetX - _renderX;
                double dy = targetY - _dogY;
                double distance = Math.Sqrt(dx * dx + dy * dy);
                double fraction = Math.Min(1, 740 * dt / Math.Max(1, distance));
                _renderX += dx * fraction;
                _dogY += dy * fraction;
                if (Math.Abs(dx) < 5 && Math.Abs(dy) < 5)
                {
                    _fetchChasing = false;
                    DesktopBall.Visibility = Visibility.Collapsed;
                    _brain.PlaceAt(_renderX);
                    _renderXSet = false;
                    React("Got it! ♥");
                }
            }
            else if (Reacting || DesktopBall.Visibility == Visibility.Visible)
            {
                // Hold the pose at the catch until the reaction finishes.
            }
            else if (!_paused && _focus.Phase == FocusPhase.Clean && !Dog.IsMouseCaptured && !_singleClickTimer.IsEnabled)
            {
                _brain.Update(dt);
                _renderX = _brain.X;
                FallBackToLane(dt);
            }
            else if (!_paused && _focus.Phase == FocusPhase.Warning && _slapTarget is not null)
            {
                RunTowardSlapTarget(dt);
            }
            else
            {
                // Gravity always applies when dropped — paused, napping,
                // watching or snoozed, he falls back to the bottom lane
                // instead of freezing mid-air where he was left.
                FallBackToLane(dt);
            }
        }

        Render(now.TotalSeconds);
    }

    private void FallBackToLane(double dt)
    {
        double laneY = LaneY();
        if (_dogY < laneY)
        {
            _fallVelocity += 1800 * dt; // gentle gravity, px/s^2
            _dogY = Math.Min(laneY, _dogY + _fallVelocity * dt);
            if (_dogY >= laneY)
            {
                _fallVelocity = 0;
            }
        }
        else
        {
            _dogY = laneY;
            _fallVelocity = 0;
        }
    }

    private void Render(double timeSeconds)
    {
        DogState state = _dragging
            ? DogState.Grabbed
            : Reacting ? DogState.Happy
            : _paused || OffDuty ? DogState.Sleep
            : _brain.IsNapping ? DogState.Sleep
            : _focus.Phase switch
            {
                FocusPhase.Warning when _slapTarget is not null && DistanceToSlapTarget() > 40
                    => DogState.Run,
                FocusPhase.Warning => DogState.Warn,
                FocusPhase.Slapped => DogState.Slap,
                FocusPhase.Watching or FocusPhase.Snoozed => DogState.Sit,
                _ => _fetchChasing ? DogState.Run : DesktopBall.IsVisible ? DogState.Sit : _brain.State,
            };

        if (state != _shownState)
        {
            bool grounded = _dogY >= LaneY();
            _shownState = state;
            BitmapSource sprite = _sprites[state];
            Dog.Source = sprite;
            _dogHeight = DogWidth * sprite.PixelHeight / sprite.PixelWidth;
            Dog.Height = _dogHeight;
            if (grounded || _dogY > LaneY())
            {
                _dogY = LaneY();
            }
        }

        // Walk bob: a tiny hop makes one walk frame feel alive.
        double remaining = (_petEffectUntil - DateTime.Now).TotalSeconds;
        PetTilt.CenterY = _dogHeight * 0.7;
        PetTilt.Angle = state != DogState.Happy ? 0 : _settings.Animal switch
        {
            Companion.Cat => 6 * Math.Sin(remaining * 8),
            Companion.Panda => 2.5 * Math.Sin(remaining * 17),
            _ => 0,
        };
        double bob = state switch
        {
            DogState.Walk => Math.Abs(Math.Sin(timeSeconds * 9)) * 4,
            DogState.Run => Math.Abs(Math.Sin(timeSeconds * 16)) * 5,
            DogState.Happy when _settings.Animal == Companion.Cat => 5,
            DogState.Happy when _settings.Animal == Companion.Panda => 2 * Math.Abs(Math.Sin(remaining * 9)),
            DogState.Happy => Math.Abs(Math.Sin(remaining * 7)) * 4,
            _ => 0,
        };

        Canvas.SetLeft(Dog, _renderX);
        Canvas.SetTop(Dog, _dogY - bob);
        if (state == DogState.Happy && Dog.IsVisible)
        {
            double progress = Math.Clamp(1 - (_petEffectUntil - DateTime.Now).TotalSeconds / 2, 0, 1);
            PetHearts.Visibility = Visibility.Visible;
            PetHearts.Opacity = Math.Min(1, 2 * (1 - progress));
            Canvas.SetLeft(PetHearts, _renderX + 51 + Math.Sin(progress * 9) * 9);
            Canvas.SetTop(PetHearts, Math.Max(0, _dogY + 8 - progress * 54));
        }
        else PetHearts.Visibility = Visibility.Collapsed;
        if (ClawFlash.Visibility == Visibility.Visible)
        {
            // The paw strikes first. Draw downward, then leave just the three cuts.
            double age = (_clock.Elapsed - _scratchStart).TotalSeconds;
            double sweep = Math.Clamp((age - 0.05) / 0.15, 0, 1);
            ScratchReveal.Rect = new Rect(-3, -3, 70, 64 * sweep);
            Canvas.SetTop(ClawIcon, 1 + 24 * sweep);
            ClawIcon.Opacity = Math.Clamp((0.36 - age) / 0.16, 0, 1);
            ClawFlash.Opacity = Math.Clamp((1.25 - age) / 0.42, 0, 1);
            if (age >= 1.25 || !Dog.IsVisible) ClawFlash.Visibility = Visibility.Collapsed;
        }
        RenderBubble();
        DogFlip.CenterX = DogWidth / 2;
        DogFlip.ScaleX = _focus.Phase == FocusPhase.Warning && _slapTarget is not null
            ? Math.Sign(_slapTarget.Value.X - (_renderX + DogWidth / 2)) is var sign && sign != 0 ? sign : 1
            : _fetchChasing ? Math.Sign(_ballPosition.X - (_renderX + DogWidth / 2)) is var fetchSign && fetchSign != 0 ? fetchSign : 1
            : _brain.Direction;
    }

    private void RenderBubble()
    {
        string? text = Reacting ? _reaction : DateTime.Now < _bubbleOverrideUntil ? _bubbleOverride
            : (_paused || _brain.IsNapping) ? null : _focus.Phase switch
        {
            FocusPhase.Watching =>
                $"{_focus.CurrentDistraction} · {Math.Ceiling(_focus.SecondsLeft):0}s",
            FocusPhase.Warning when _focus.SnoozesLeft > 0 =>
                $"Grab me! {Math.Ceiling(_focus.SecondsLeft):0}…",
            FocusPhase.Warning => "No snoozes left!",
            FocusPhase.Snoozed =>
                $"{Math.Ceiling(_focus.SecondsLeft):0}s · {_focus.SnoozesLeft} snooze{(_focus.SnoozesLeft == 1 ? "" : "s")} left",
            FocusPhase.Slapped => "SLAP!",
            _ => null,
        };

        if (text is null || Dog.Visibility != Visibility.Visible)
        {
            Bubble.Visibility = Visibility.Collapsed;
            return;
        }

        BubbleText.Text = text;
        Bubble.Visibility = Visibility.Visible;
        Bubble.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double x = Math.Clamp(_renderX + DogWidth / 2 - Bubble.DesiredSize.Width / 2,
            0, Math.Max(0, Width - Bubble.DesiredSize.Width));
        double y = _dogY - Bubble.DesiredSize.Height - (Reacting ? 50 : 8);
        if (y < 0) y = _dogY + _dogHeight + 4;
        Canvas.SetLeft(Bubble, x);
        Canvas.SetTop(Bubble, y);
    }

    private void OnCursorPoll(object? sender, EventArgs e)
    {
        if (_hwnd == IntPtr.Zero)
        {
            return;
        }

        if (Dog.IsMouseCaptured)
        {
            OverlayWindow.SetClickThrough(_hwnd, clickThrough: false);
            return;
        }

        // Cursor is in physical pixels; the dog rect is in DIPs. Convert.
        double scale = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
        var (cursorX, cursorY) = OverlayWindow.CursorPosition();
        double x = cursorX / scale;
        double y = cursorY / scale;

        bool overDog =
            x >= Left + _renderX && x <= Left + _renderX + DogWidth &&
            y >= Top + _dogY && y <= Top + _dogY + _dogHeight;

        bool overBall = DesktopBall.IsVisible && DesktopBall.IsHitTestVisible
            && x >= Left + _ballPosition.X - 13 && x <= Left + _ballPosition.X + 13
            && y >= Top + _ballPosition.Y - 13 && y <= Top + _ballPosition.Y + 13;
        OverlayWindow.SetClickThrough(_hwnd, clickThrough: !(overDog || overBall || _ballDragging));
    }

    private void OnDogMouseDown(object sender, MouseButtonEventArgs e)
    {
        // WPF reports the click count on press. Cancel a pending nap before release.
        _petClick = _singleClickTimer.IsEnabled && e.ClickCount >= 2;
        _singleClickTimer.Stop();
        _pressTime = _clock.Elapsed;
        _warningPress = _focus.Phase == FocusPhase.Warning;
        // Grabbing during the warning buys a (shrinking) snooze.
        if (_focus.GrabDog())
        {
            _settings.BumpStat("snooze");
        }
        _dragStart = e.GetPosition(this);
        _dragOffsetX = _dragStart.X - _renderX;
        _dragOffsetY = _dragStart.Y - _dogY;
        Dog.CaptureMouse();
    }

    private void OnDogMouseMove(object sender, MouseEventArgs e)
    {
        if (!Dog.IsMouseCaptured || e.LeftButton != MouseButtonState.Pressed) return;

        Point pos = e.GetPosition(this);
        if (!_dragging)
        {
            // A click must never enter the hold/release cycle, which picks a new walk target.
            if (Math.Abs(pos.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(pos.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            _dragging = true;
            _brain.BeginHold();
        }

        _brain.PlaceAt(pos.X - _dragOffsetX);
        _renderX = _brain.X;
        _renderXSet = true;
        _dogY = Math.Clamp(pos.Y - _dragOffsetY, 0, Math.Max(0, Height - _dogHeight));
        _fallVelocity = 0;
    }

    private void OnDogMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!Dog.IsMouseCaptured) return;
        bool dragged = _dragging;
        Dog.ReleaseMouseCapture();
        if (dragged || _warningPress) return;
        if (_petClick)
        {
            PetDog();
            return;
        }
        if (_paused) return;

        // Windows measures double clicks from the first press, not the release.
        var window = TimeSpan.FromMilliseconds(System.Windows.Forms.SystemInformation.DoubleClickTime);
        var remaining = window - (_clock.Elapsed - _pressTime);
        if (remaining <= TimeSpan.Zero) ToggleDogNap();
        else
        {
            _singleClickTimer.Interval = remaining;
            _singleClickTimer.Start();
        }
    }

    private void ToggleDogNap()
    {
        if (_paused || _focus.Phase == FocusPhase.Warning) return;
        _petEffectUntil = DateTime.MinValue;
        _brain.ToggleNap();
        UpdateWatcher();
        ReevaluateForeground();
    }

    /// <summary>Re-read the real foreground window and resume any paused
    /// drift. Needed after grabbing/dropping the dog or closing the
    /// dashboard: the browser never lost foreground, so no watcher event
    /// fires to resume the snooze/countdown on its own.</summary>
    private void ReevaluateForeground()
    {
        if (_paused || _brain.IsNapping || OffDuty)
        {
            return;
        }
        ForegroundWindow now = _watcher.CurrentSnapshotRaw();
        if (string.IsNullOrWhiteSpace(now.ProcessName)
            || ShellOverlays.IsIgnored(now.ProcessName, now.Title, now.WindowClass))
        {
            return;
        }
        OnForegroundChanged(now);
    }

    /// <summary>Pause and nap both stop the watcher itself (design doc §6).</summary>
    private bool OffDuty => !_settings.IsOnDuty(DateTime.Now);

    private void RebuildMatcher()
    {
        var rules = DistractionMatcher.DefaultRules
            .Where(rule => _settings.EnabledDistractions.Contains(rule.Name))
            .ToList();
        rules.AddRange(_settings.CustomDistractions
            .Where(site => site.Trim().Length >= 2)
            .Select(site => new DistractionMatcher.Rule(site.Trim(), [site.Trim()])));
        _matcher = new DistractionMatcher(rules);
    }

    private FocusSettings CurrentFocusSettings() => new()
    {
        PatienceSeconds = _settings.PatienceSeconds,
        WarningSeconds = _settings.WarningSeconds,
        SnoozeSeconds = _settings.SnoozePreset == "gentle"
            ? [300, 120, 60]
            : [70, 30, 10],
    };

    private void ApplySettings()
    {
        RebuildMatcher();
        _focus = new FocusEngine(CurrentFocusSettings());
        _focus.LoadWhitelist(_settings.Whitelist);
        _focus.SlapDue += OnSlapDue;
        ApplyStartWithWindows();
        UpdateWatcher();
        _watcher.Invalidate();
        _watcher.Poll();
    }

    private void ApplyStartWithWindows()
    {
        try
        {
            using Microsoft.Win32.RegistryKey? key = Microsoft.Win32.Registry.CurrentUser
                .OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", writable: true);
            if (_settings.StartWithWindows)
            {
                string exe = Environment.ProcessPath ?? "";
                if (exe.Length > 0)
                {
                    key?.SetValue("Pawse", $"\"{exe}\"");
                }
            }
            else
            {
                key?.DeleteValue("Pawse", throwOnMissingValue: false);
            }
        }
        catch (Exception)
        {
            // Registry is best-effort; never crash the dog over autostart.
        }
    }

    private DashboardWindow? _dashboard;

    private string StatusText() =>
        _paused ? $"{_settings.DogName} is paused. Watcher is off — your tabs are safe from him."
        : OffDuty ? "Off duty right now. He'll guard again during duty hours."
        : _brain.IsNapping ? $"{_settings.DogName} is napping. Click him to wake him up."
        : _focus.Phase switch
        {
            FocusPhase.Watching => $"Watching {_focus.CurrentDistraction}… {_focus.SecondsLeft:0}s of patience left.",
            FocusPhase.Warning => "Warning! Grab him to snooze, or the tab gets slapped.",
            FocusPhase.Snoozed => $"Snoozed. {_focus.SecondsLeft:0}s left, {_focus.SnoozesLeft} snoozes remaining.",
            _ => $"{_settings.DogName} is on duty! Guarding happily.",
        };

    private void OpenDashboard()
    {
        if (_dashboard is { IsVisible: true })
        {
            _dashboard.Activate();
            return;
        }
        _dashboard = new DashboardWindow(
            _settings, ApplySettings, TogglePause, TestCloseCurrentTab, PetDog, StartDesktopFetch, StatusText, WhitelistCurrent, RemoveWhitelist, LoadSprites);
        _dashboard.Closed += (_, _) => ReevaluateForeground();
        _dashboard.Show();
    }

    private void OpenSettings() => OpenDashboard();

    private bool CanFetch => _focus.Phase == FocusPhase.Clean && !_paused && !OffDuty
        && !_brain.IsNapping && Dog.Visibility == Visibility.Visible;

    private bool Reacting => _focus.Phase == FocusPhase.Clean && DateTime.Now < _petEffectUntil;

    private void React(string message)
    {
        _reaction = message;
        _petEffectUntil = DateTime.Now.AddSeconds(2);
    }

    private void PetDog()
    {
        _singleClickTimer.Stop();
        if (_focus.Phase == FocusPhase.Clean) React(PetMessages.Next(_settings.Animal ?? Companion.Dog));
    }

    private bool StartDesktopFetch()
    {
        if (!CanFetch) return false;
        CancelFetchForGuard();
        _singleClickTimer.Stop();
        _petEffectUntil = DateTime.MinValue;
        DesktopBall.IsHitTestVisible = true;
        DesktopBall.Visibility = Visibility.Visible;
        PositionBall(new Point(_renderX + 180 < Width - 13 ? _renderX + 180 : _renderX - 52, Height - 32));
        _bubbleOverride = "Drag and throw the ball!";
        _bubbleOverrideUntil = DateTime.Now.AddSeconds(2);
        return true;
    }

    private void CancelFetchForGuard()
    {
        if (DesktopBall.Visibility != Visibility.Visible) return;
        _fetchChasing = false;
        _flight = null;
        _ballDragging = false;
        DesktopBall.ReleaseMouseCapture();
        DesktopBall.Visibility = Visibility.Collapsed;
        _brain.PlaceAt(_renderX);
        _renderXSet = false;
        _dogY = LaneY();
        _fallVelocity = 0;
        _bubbleOverride = null;
        _bubbleOverrideUntil = DateTime.MinValue;
    }

    private void PositionBall(Point point, double elevation = 0)
    {
        const double radius = FetchBall.Radius;
        double x = Math.Clamp(point.X, radius, Width - radius);
        double y = Math.Clamp(point.Y, radius, Height - radius);
        _ballPosition = new Point(x, y);

        // Project the hop toward the viewer. Keep the shadow and chase target on the floor.
        double rise = Math.Min(1, elevation / 80);
        double scale = 1 + 0.3 * rise;
        double inset = radius * scale;
        BallScale.ScaleX = BallScale.ScaleY = scale;
        Canvas.SetLeft(DesktopBall, Math.Clamp(x, inset, Width - inset) - radius);
        Canvas.SetTop(DesktopBall, Math.Clamp(y - elevation * 0.72, inset, Height - inset) - radius);
        Canvas.SetLeft(BallShadow, x - radius);
        Canvas.SetTop(BallShadow, y + 5);
        BallShadow.Opacity = 0.52 - 0.34 * rise;
        ShadowScale.ScaleX = ShadowScale.ScaleY = 1 - 0.38 * rise;
    }

    private void RecordBall(Point point)
    {
        PositionBall(point);
        var now = _clock.Elapsed;
        _samples.Enqueue((now, _ballPosition));
        while ((now - _samples.Peek().Time).TotalMilliseconds > 100)
            _samples.Dequeue();
    }

    private void UpdateWatcher()
    {
        bool shouldWatch = !_paused && !_brain.IsNapping && !OffDuty;
        if (shouldWatch && !_watcher.IsRunning)
        {
            _watcher.Start();
        }
        else if (!shouldWatch && _watcher.IsRunning)
        {
            _watcher.Stop();
            _distraction = null;
            _focus.OnForeground(null, null); // pause drift, keep snoozes
            Dog.Visibility = Visibility.Visible;
            _debug?.ShowStatus("Watcher OFF (paused or napping). Pawse sees nothing.",
                "watcher stopped");
        }
    }

    private void OnForegroundChanged(ForegroundWindow window)
    {
        _foreground = window;

        bool excluded = Exclusions.IsExcluded(window.ProcessName);
        // Excluded app: title is discarded, never matched or shown.
        _distraction = excluded ? null : _matcher.Match(window.Title);
        if (_distraction is not null)
        {
            _lastDistractionTitle = window.Title;
        }
        _focus.OnForeground(_distraction, excluded ? null : window.Title);

        bool hideForFullscreen = window.IsFullscreen
            && !BrowserProcesses.Contains(window.ProcessName)
            && !string.Equals(window.ProcessName, "explorer", StringComparison.OrdinalIgnoreCase);
        Dog.Visibility = hideForFullscreen ? Visibility.Collapsed : Visibility.Visible;

        if (_debug is not null)
        {
            string status = excluded
                ? $"App: {window.ProcessName}\nEXCLUDED — title discarded, not looked at."
                : $"App: {window.ProcessName}{(window.IsFullscreen ? " (fullscreen)" : "")}\n" +
                  $"Title: {window.Title}\n" +
                  (_distraction is not null
                      ? $"Classification: DISTRACTION ({_distraction}) · focus: {_focus.Phase}, {_focus.SecondsLeft:0}s left, {_focus.SnoozesLeft} snoozes left"
                      : "Classification: clean.");
            string log = excluded
                ? $"{window.ProcessName} [excluded]"
                : $"{window.ProcessName} | {window.Title}" +
                  (_distraction is not null ? $"  => {_distraction}" : "");
            _debug.ShowStatus(status, log);
        }
    }

    private void ToggleDebugWindow()
    {
        if (_debug is null)
        {
            _debug = new DebugWindow();
            _debug.Closed += (_, _) => _debug = null;
            _debug.Show();
            // Show the current state immediately.
            if (_watcher.IsRunning)
            {
                OnForegroundChanged(_foreground);
            }
            else
            {
                _debug.ShowStatus("Watcher OFF (paused or napping). Pawse sees nothing.", "debug opened");
            }
        }
        else
        {
            _debug.Close();
        }
    }

    private double DistanceToSlapTarget()
    {
        if (_slapTarget is null)
        {
            return 0;
        }

        double dx = _slapTarget.Value.X - (_renderX + DogWidth * 0.75);
        double dy = _slapTarget.Value.Y - (_dogY + _dogHeight * 0.25);
        return Math.Sqrt(dx * dx + dy * dy);
    }

    private void RunTowardSlapTarget(double dt)
    {
        if (_slapTarget is null)
        {
            return;
        }

        _renderXSet = true;
        double targetX = _slapTarget.Value.X - DogWidth * 0.75;
        double targetY = Math.Max(0, _slapTarget.Value.Y - _dogHeight * 0.25);
        double dx = targetX - _renderX;
        double dy = targetY - _dogY;
        double distance = Math.Sqrt(dx * dx + dy * dy);
        double step = 780 * dt; // run speed, px/s

        if (distance <= step || distance < 2)
        {
            _renderX = targetX;
            _dogY = targetY;
            return;
        }

        _renderX += dx / distance * step;
        _dogY += dy / distance * step;
    }

    /// <summary>While a drift is active, re-verify twice a second that a
    /// distraction really is in front. Event hooks can miss transitions when
    /// windows close and focus jumps; this catches a ghost countdown within
    /// half a second instead of letting it run to a warning. Shell flyouts
    /// keep the timer running (user's rule), but an ignored window that
    /// persists — our own overlay after a window closes, a stuck tray —
    /// eventually pauses the drift rather than haunting it.</summary>
    private void VerifyDriftStillReal()
    {
        if (_paused || _brain.IsNapping || _focus.Phase == FocusPhase.Clean
            || (DateTime.Now - _lastDriftVerify).TotalMilliseconds < 500)
        {
            return;
        }
        _lastDriftVerify = DateTime.Now;

        ForegroundWindow now = _watcher.CurrentSnapshotRaw();
        if (string.IsNullOrWhiteSpace(now.ProcessName))
        {
            return; // transient; watcher empty-timeout handles persistence
        }

        if (ShellOverlays.IsIgnored(now.ProcessName, now.Title, now.WindowClass))
        {
            if (_ignoredSince == DateTime.MaxValue)
            {
                _ignoredSince = DateTime.Now;
            }
            bool ownWindow = now.ProcessName.Equals("Pawse", StringComparison.OrdinalIgnoreCase);
            double limit = ownWindow ? 1 : 15;
            if ((DateTime.Now - _ignoredSince).TotalSeconds >= limit)
            {
                _ignoredSince = DateTime.MaxValue;
                _distraction = null;
                _focus.OnForeground(null, null);
                if (!ownWindow)
                {
                    _focus.ClearPausedDrift();
                }
                _debug?.ShowStatus(
                    "Ignored window persisted; drift cleared instead of running on a stale title.",
                    "ignored-window timeout");
            }
            return;
        }

        _ignoredSince = DateTime.MaxValue;
        string? match = Exclusions.IsExcluded(now.ProcessName)
            || _settings.Whitelist.Contains(now.Title.Trim())
            ? null
            : _matcher.Match(now.Title);
        if (match is null)
        {
            // Genuine clean window the events missed: pause the drift.
            _foreground = now;
            _distraction = null;
            _focus.OnForeground(null, now.Title);
        }
        else
        {
            _foreground = now;
            _distraction = match;
        }
    }

    /// <summary>During the warning, find the tab close button in the background
    /// so the dog can run to it. Failure is fine: he warns in place and the
    /// slap aborts safely.</summary>
    /// <summary>Safety recheck with a fresh read: the foreground title must
    /// still match a distraction right now. Guards against stale titles when
    /// windows open/close and focus returns to a previous window.</summary>
    private bool StillDistracted()
    {
        ForegroundWindow now = _watcher.CurrentSnapshotRaw();
        if (string.IsNullOrWhiteSpace(now.ProcessName))
        {
            // No foreground window at all: we cannot prove a distraction is
            // in front, so the slap must not happen.
            _distraction = null;
            _focus.OnForeground(null, null);
            _focus.ClearPausedDrift();
            _debug?.ShowStatus(
                "Safety recheck: no foreground window. Timer paused, slap cancelled.",
                "safety recheck: no foreground");
            return false;
        }

        if (ShellOverlays.IsIgnored(now.ProcessName, now.Title, now.WindowClass))
        {
            return true; // shell flyout over the distraction: still drifting
        }

        string? match = Exclusions.IsExcluded(now.ProcessName)
            || _settings.Whitelist.Contains(now.Title.Trim())
            ? null
            : _matcher.Match(now.Title);
        if (match is null)
        {
            _foreground = now;
            _distraction = null;
            _focus.OnForeground(null, now.Title);
            _focus.ClearPausedDrift();
            _debug?.ShowStatus(
                $"Safety recheck: \"{now.Title}\" is not a distraction. Timer paused, slap cancelled.",
                "safety recheck cancelled slap");
            return false;
        }

        _foreground = now;
        _distraction = match;
        return true;
    }

    private async void LocateTabCloseAsync()
    {
        _slapTarget = null;
        _slapTargetTab = null;
        if (!StillDistracted())
        {
            _bubbleOverride = "Not a distraction anymore — slap cancelled";
            _bubbleOverrideUntil = DateTime.Now.AddSeconds(2.5);
            return;
        }
        IntPtr hwnd = _foreground.Handle;
        if (hwnd == IntPtr.Zero || !BrowserProcesses.Contains(_foreground.ProcessName))
        {
            return;
        }

        string title = _foreground.Title;
        TabCloseTarget? target = await Task.Run(() => TabCloser.FindCloseButton(hwnd, title));
        if (target is null || _focus.Phase != FocusPhase.Warning)
        {
            _debug?.ShowStatus(
                "Warning: tab close button not found — slap will abort safely.",
                "close button not found");
            return;
        }

        double scale = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
        _slapTarget = new Point(target.CenterX / scale - Left, target.CenterY / scale - Top);
        _slapTargetTab = target.TabName;
        _debug?.ShowStatus(
            $"Warning: close button located for tab \"{target.TabName}\". Dog is running to it.",
            $"close button at {target.CenterX:0},{target.CenterY:0}");
    }

    private void ShowClaws(TabCloseTarget target)
    {
        if (_settings.Animal != Companion.Cat || !Dog.IsVisible) return;
        Point hit = Stage.PointFromScreen(new Point(target.CenterX, target.CenterY));
        if (!new Rect(Stage.RenderSize).Contains(hit)) return;
        Canvas.SetLeft(ClawFlash, Math.Clamp(hit.X - 32, 0, Width - 64));
        Canvas.SetTop(ClawFlash, Math.Clamp(hit.Y - 29, 0, Height - 58));
        Canvas.SetLeft(ClawIcon, hit.X > Width - 75 ? -34 : 63);
        _scratchStart = _clock.Elapsed;
        ScratchReveal.Rect = Rect.Empty;
        ClawIcon.Opacity = 1;
        ClawFlash.Opacity = 1;
        ClawFlash.Visibility = Visibility.Visible;
    }

    private async Task<bool> CloseTabAsync(IntPtr hwnd, string? tab = null, string? title = null)
    {
        TabCloseTarget? impact = null;
        Action<TabCloseTarget>? capture = _settings.Animal == Companion.Cat ? hit => impact = hit : null;
        bool closed = await Task.Run(() => TabCloser.TryCloseSelectedTab(hwnd, tab, title, capture));
        if (closed && impact != null) ShowClaws(impact);
        return closed;
    }

    private async void OnSlapDue(string distraction)
    {
        if (!StillDistracted())
        {
            _bubbleOverride = "Not a distraction anymore — slap cancelled";
            _bubbleOverrideUntil = DateTime.Now.AddSeconds(2.5);
            _slapTarget = null;
            _slapTargetTab = null;
            return;
        }
        IntPtr hwnd = _foreground.Handle;
        string? expectedTab = _slapTargetTab;
        bool closed = hwnd != IntPtr.Zero
            && BrowserProcesses.Contains(_foreground.ProcessName)
            && await CloseTabAsync(hwnd, expectedTab, _foreground.Title);

        if (closed)
        {
            _settings.BumpStat("slap");
        }
        _bubbleOverride = closed
            ? "SLAP! Ctrl+Shift+T brings it back"
            : "Couldn't find the tab close — aborted";
        _bubbleOverrideUntil = DateTime.Now.AddSeconds(2.5);
        _debug?.ShowStatus(
            closed
                ? $"Slapped the {distraction} tab closed."
                : $"Slap for {distraction} aborted: close button not found or tab changed.",
            closed ? $"tab closed: {distraction}" : $"slap aborted: {distraction}");
        _slapTarget = null;
        _slapTargetTab = null;
        _watcher.Invalidate();
        _watcher.Poll();
    }

    private async void TestCloseCurrentTab()
    {
        IntPtr hwnd = _foreground.Handle;
        bool closed = hwnd != IntPtr.Zero
            && await CloseTabAsync(hwnd);
        _bubbleOverride = closed
            ? "Test slap worked! Ctrl+Shift+T restores"
            : "Test: close button not found here";
        _bubbleOverrideUntil = DateTime.Now.AddSeconds(2.5);
    }

    /// <summary>Dump what the current browser exposes to UI Automation, so a
    /// failed slap can be fixed from evidence. Saved next to settings.</summary>
    private async void DiagnoseTabClose()
    {
        IntPtr hwnd = _foreground.Handle;
        string title = _foreground.Title;
        string process = _foreground.ProcessName;
        string report = hwnd == IntPtr.Zero
            ? "No foreground window."
            : await Task.Run(() => TabCloser.Diagnose(hwnd, title));
        string path = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Pawse", "tabclose-diagnostics.txt");
        try
        {
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
            System.IO.File.WriteAllText(path, $"Process: {process}\n{report}");
        }
        catch (Exception)
        {
            // Diagnostics are best-effort.
        }

        _bubbleOverride = report.Contains("RESULT: close button identified")
            ? "Diagnosis: close button found!"
            : "Diagnosis saved — slap would abort";
        _bubbleOverrideUntil = DateTime.Now.AddSeconds(3);
        if (_debug is null || !_debug.IsVisible)
        {
            ToggleDebugWindow();
        }
        _debug?.ShowStatus(report, $"diagnostics saved to {path}");
    }

    private void BuildTrayIcon()
    {
        // Simple tray (user's call, v0.6): the dashboard is the control
        // room now, so the tray keeps only the essentials.
        _pauseItem = new System.Windows.Forms.ToolStripMenuItem("Pause", null, (_, _) => TogglePause());
        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add(new System.Windows.Forms.ToolStripMenuItem(
            "Open dashboard", null, (_, _) => OpenDashboard()));
        menu.Items.Add(new System.Windows.Forms.ToolStripMenuItem(
            "Whitelist this page", null, (_, _) => WhitelistCurrent()));
        menu.Items.Add(_pauseItem);
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add(new System.Windows.Forms.ToolStripMenuItem("Quit Pawse", null, (_, _) =>
        {
            _tray?.Dispose();
            Application.Current.Shutdown();
        }));

        _tray = new System.Windows.Forms.NotifyIcon
        {
            Icon = LoadTrayIcon(),
            Text = "Pawse — click to nap, double-click to pet, drag to move",
            Visible = true,
            ContextMenuStrip = menu,
        };
        _tray.DoubleClick += (_, _) => OpenDashboard();
    }

    private string? WhitelistCurrent()
    {
        string? title = _focus.CurrentDistraction is not null
            ? _focus.CurrentTitle
            : _lastDistractionTitle;
        if (_focus.WhitelistTitle(title))
        {
            _settings.Whitelist = _focus.Whitelist.ToList();
            _settings.Save();
            _distraction = null;
            _bubbleOverride = "Whitelisted ♥";
            _bubbleOverrideUntil = DateTime.Now.AddSeconds(3);
            return title;
        }
        _bubbleOverride = "Nothing to whitelist — open the page first.";
        _bubbleOverrideUntil = DateTime.Now.AddSeconds(3);
        return null;
    }

    private void RemoveWhitelist(string title)
    {
        _focus.RemoveWhitelist(title);
        _settings.Whitelist = _focus.Whitelist.ToList();
        _settings.Save();
    }

    private void TogglePause()
    {
        _paused = !_paused;
        UpdatePauseLabel();
        UpdateWatcher();
        ReevaluateForeground();
    }

    private void UpdatePauseLabel()
    {
        if (_pauseItem is not null)
        {
            _pauseItem.Text = _paused ? "Resume" : "Pause";
        }
    }

    private static System.Drawing.Icon LoadTrayIcon()
    {
        var uri = new Uri("pack://application:,,,/Assets/pawse.ico");
        using var stream = Application.GetResourceStream(uri)!.Stream;
        return new System.Drawing.Icon(stream);
    }
}
