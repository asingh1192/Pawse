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
/// </summary>
public partial class MainWindow : Window
{
    private const double DogWidth = 128;

    private static readonly HashSet<string> BrowserProcesses =
        new(StringComparer.OrdinalIgnoreCase)
        { "chrome", "msedge", "brave", "opera", "opera_gx", "firefox", "vivaldi", "arc", "zen" };

    private readonly WanderBrain _brain = new();
    private readonly WindowWatcher _watcher = new();
    private readonly DistractionMatcher _matcher = new();
    private DebugWindow? _debug;
    private ForegroundWindow _foreground = ForegroundWindow.None;
    private string? _distraction;
    private readonly Dictionary<DogState, BitmapImage> _sprites = new();
    private readonly DispatcherTimer _frameTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly DispatcherTimer _cursorTimer = new() { Interval = TimeSpan.FromMilliseconds(30) };
    private readonly DispatcherTimer _pollTimer = new() { Interval = TimeSpan.FromSeconds(1) };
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
    private bool _dragMoved;
    private Point _dragStart;
    private double _dragOffsetX;
    private double _dragOffsetY;
    private TimeSpan _lastFrame;

    public MainWindow()
    {
        InitializeComponent();
        LoadSprites();
        FitToWorkArea();
        BuildTrayIcon();

        Dog.MouseLeftButtonDown += OnDogMouseDown;
        Dog.MouseMove += OnDogMouseMove;
        Dog.MouseLeftButtonUp += OnDogMouseUp;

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
            string name = state.ToString().ToLowerInvariant();
            var image = new BitmapImage(new Uri($"pack://application:,,,/Assets/{name}.png"));
            image.Freeze();
            _sprites[state] = image;
        }
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        TimeSpan now = _clock.Elapsed;
        double dt = Math.Min(0.05, (now - _lastFrame).TotalSeconds);
        _lastFrame = now;

        if (!_paused && !_dragging)
        {
            _brain.Update(dt);
            FallBackToLane(dt);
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
            : _paused ? DogState.Sleep
            : _distraction is not null && !_brain.IsNapping ? DogState.Sit
            : _brain.State;

        if (state != _shownState)
        {
            _shownState = state;
            BitmapImage sprite = _sprites[state];
            Dog.Source = sprite;
            _dogHeight = DogWidth * sprite.PixelHeight / sprite.PixelWidth;
            Dog.Height = _dogHeight;
            if (!_dragging && _dogY > LaneY())
            {
                _dogY = LaneY();
            }
        }

        // Walk bob: a tiny hop makes one walk frame feel alive.
        double bob = state == DogState.Walk
            ? Math.Abs(Math.Sin(timeSeconds * 9)) * 4
            : 0;

        Canvas.SetLeft(Dog, _brain.X);
        Canvas.SetTop(Dog, _dogY - bob);
        DogFlip.CenterX = DogWidth / 2;
        DogFlip.ScaleX = _brain.Direction;
    }

    private void OnCursorPoll(object? sender, EventArgs e)
    {
        if (_hwnd == IntPtr.Zero)
        {
            return;
        }

        if (_dragging)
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
            x >= Left + _brain.X && x <= Left + _brain.X + DogWidth &&
            y >= Top + _dogY && y <= Top + _dogY + _dogHeight;

        OverlayWindow.SetClickThrough(_hwnd, clickThrough: !overDog);
    }

    private void OnDogMouseDown(object sender, MouseButtonEventArgs e)
    {
        _dragging = true;
        _dragMoved = false;
        _dragStart = e.GetPosition(this);
        _dragOffsetX = _dragStart.X - _brain.X;
        _dragOffsetY = _dragStart.Y - _dogY;
        Dog.CaptureMouse();
    }

    private void OnDogMouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragging)
        {
            return;
        }

        Point pos = e.GetPosition(this);
        if (Math.Abs(pos.X - _dragStart.X) + Math.Abs(pos.Y - _dragStart.Y) > 5)
        {
            _dragMoved = true;
        }

        if (_dragMoved)
        {
            _brain.PlaceAt(pos.X - _dragOffsetX);
            _dogY = Math.Clamp(pos.Y - _dragOffsetY, 0, Math.Max(0, Height - _dogHeight));
            _fallVelocity = 0;
        }
    }

    private void OnDogMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_dragging)
        {
            return;
        }

        _dragging = false;
        Dog.ReleaseMouseCapture();

        if (!_dragMoved && !_paused)
        {
            _brain.ToggleNap(); // a plain click: nap / wake
            UpdateWatcher();
        }
    }

    /// <summary>Pause and nap both stop the watcher itself (design doc §6).</summary>
    private void UpdateWatcher()
    {
        bool shouldWatch = !_paused && !_brain.IsNapping;
        if (shouldWatch && !_watcher.IsRunning)
        {
            _watcher.Start();
        }
        else if (!shouldWatch && _watcher.IsRunning)
        {
            _watcher.Stop();
            _distraction = null;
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
                      ? $"Classification: DISTRACTION ({_distraction}) — Phase 3 will start the strict timer here."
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

    private void BuildTrayIcon()
    {
        _pauseItem = new System.Windows.Forms.ToolStripMenuItem("Pause", null, (_, _) => TogglePause());
        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add(_pauseItem);
        menu.Items.Add(new System.Windows.Forms.ToolStripMenuItem(
            "Watcher debug…", null, (_, _) => ToggleDebugWindow()));
        menu.Items.Add(new System.Windows.Forms.ToolStripMenuItem("Quit Pawse", null, (_, _) =>
        {
            _tray?.Dispose();
            Application.Current.Shutdown();
        }));

        _tray = new System.Windows.Forms.NotifyIcon
        {
            Icon = LoadTrayIcon(),
            Text = "Pawse — click the dog to nap, drag to move",
            Visible = true,
            ContextMenuStrip = menu,
        };
        _tray.DoubleClick += (_, _) =>
        {
            _paused = false;
            _brain.Wake();
            UpdatePauseLabel();
            UpdateWatcher();
        };
    }

    private void TogglePause()
    {
        _paused = !_paused;
        UpdatePauseLabel();
        UpdateWatcher();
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
        var uri = new Uri("pack://application:,,,/Assets/idle.png");
        using var stream = Application.GetResourceStream(uri)!.Stream;
        using var bitmap = new System.Drawing.Bitmap(stream);
        return System.Drawing.Icon.FromHandle(bitmap.GetHicon());
    }
}
