using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Pawse.Core;

namespace Pawse.Windows;

/// <summary>
/// Watches the foreground window: app process name + window title + fullscreen.
/// Event-driven via WinEventHook (foreground changes and title changes, which
/// is how tab switches show up), with <see cref="Poll"/> as a fallback.
/// Must be created and used on a thread with a message loop (the WPF UI thread).
/// Reads titles only to hand them to the caller for local matching; stores nothing.
/// </summary>
public sealed class WindowWatcher : IDisposable
{
    private const uint EventSystemForeground = 0x0003;
    private const uint EventObjectFocus = 0x8005;
    private const uint EventObjectNameChange = 0x800C;
    private const uint WineventOutOfContext = 0x0000;
    private const int ObjidWindow = 0;

    private delegate void WinEventDelegate(
        IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild,
        uint eventThread, uint eventTime);

    [DllImport("user32.dll")]
    private static extern IntPtr SetWinEventHook(
        uint eventMin, uint eventMax, IntPtr hmodWinEventProc,
        WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool UnhookWinEvent(IntPtr hook);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

    [DllImport("user32.dll")]
    private static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder className, int maxCount);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out Rect rect);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfo info);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect Monitor;
        public Rect Work;
        public uint Flags;
    }

    private readonly WinEventDelegate _callback; // kept alive for the hook's lifetime
    private IntPtr _foregroundHook;
    private IntPtr _nameChangeHook;
    private ForegroundWindow _last = ForegroundWindow.None;
    private DateTime _emptySince = DateTime.MaxValue;

    /// <summary>Raised on the UI thread when the foreground app/title changes.</summary>
    public event Action<ForegroundWindow>? Changed;

    public bool IsRunning => _foregroundHook != IntPtr.Zero;

    public WindowWatcher()
    {
        _callback = OnWinEvent;
    }

    public void Start()
    {
        if (IsRunning)
        {
            return;
        }

        _foregroundHook = SetWinEventHook(
            EventSystemForeground, EventSystemForeground, IntPtr.Zero,
            _callback, 0, 0, WineventOutOfContext);
        _nameChangeHook = SetWinEventHook(
            EventObjectNameChange, EventObjectNameChange, IntPtr.Zero,
            _callback, 0, 0, WineventOutOfContext);

        Poll(); // report the current window immediately
    }

    public void Stop()
    {
        if (_foregroundHook != IntPtr.Zero)
        {
            UnhookWinEvent(_foregroundHook);
            _foregroundHook = IntPtr.Zero;
        }

        if (_nameChangeHook != IntPtr.Zero)
        {
            UnhookWinEvent(_nameChangeHook);
            _nameChangeHook = IntPtr.Zero;
        }
    }

    /// <summary>Forget the last reported window so the next Poll re-reports
    /// whatever is in front, even if it looks unchanged. Used after a slap,
    /// when focus is in transit between windows.</summary>
    public void Invalidate()
    {
        _last = ForegroundWindow.None;
        _emptySince = DateTime.MaxValue;
    }

    /// <summary>Fresh snapshot of the foreground window right now, bypassing
    /// the change cache. Used as a safety recheck before locating/slapping:
    /// if the title no longer matches a distraction, the slap must abort.
    /// Returns null for shell flyouts and our own windows.</summary>
    public ForegroundWindow? CurrentSnapshot()
    {
        ForegroundWindow current = ReadForeground();
        return ShellOverlays.IsIgnored(current.ProcessName, current.Title, current.WindowClass)
            ? null
            : current;
    }

    /// <summary>Raw fresh read, including shell flyouts and the empty
    /// "no foreground window" state, so callers can tell them apart.</summary>
    public ForegroundWindow CurrentSnapshotRaw() => ReadForeground();

    /// <summary>Fallback check, called several times a second by the app.
    /// Catches anything the hooks missed; raises Changed only on a real change.</summary>
    public void Poll()
    {
        if (!IsRunning)
        {
            return;
        }

        ForegroundWindow current = ReadForeground();

        // Shell panels (Start, calendar, volume, search…) float over the
        // current app without replacing it. Ignore them entirely: the last
        // real window stays "current" and the focus timer keeps running.
        if (string.IsNullOrWhiteSpace(current.ProcessName))
        {
            // No foreground window (window closing, desktop focus, lock
            // transition). Briefly ignore the flicker, but if it persists,
            // report "nothing in front" so timers pause instead of running
            // on a stale title forever.
            if (_emptySince == DateTime.MaxValue)
            {
                _emptySince = DateTime.Now;
            }
            else if ((DateTime.Now - _emptySince).TotalSeconds >= 2
                     && _last != ForegroundWindow.None)
            {
                _last = ForegroundWindow.None;
                Changed?.Invoke(ForegroundWindow.None);
            }
            return;
        }

        _emptySince = DateTime.MaxValue;

        if (ShellOverlays.IsIgnored(current.ProcessName, current.Title, current.WindowClass))
        {
            return;
        }

        if (current != _last)
        {
            _last = current;
            Changed?.Invoke(current);
        }
    }

    private void OnWinEvent(
        IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild,
        uint eventThread, uint eventTime)
    {
        if (idObject != ObjidWindow)
        {
            return;
        }

        // Only care if the event is about the window that is in front now
        // (title changes fire for background windows too).
        if (hwnd != GetForegroundWindow())
        {
            return;
        }

        Poll();
    }

    private static ForegroundWindow ReadForeground()
    {
        IntPtr hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero)
        {
            return ForegroundWindow.None;
        }

        string processName = "";
        GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid != 0)
        {
            try
            {
                using Process process = Process.GetProcessById((int)pid);
                processName = process.ProcessName;
            }
            catch (ArgumentException)
            {
                // Process exited between the event and now; treat as unknown.
            }
        }

        int length = GetWindowTextLength(hwnd);
        string title = "";
        if (length > 0)
        {
            var builder = new StringBuilder(length + 1);
            GetWindowText(hwnd, builder, builder.Capacity);
            title = builder.ToString();
        }

        var classBuilder = new StringBuilder(256);
        GetClassName(hwnd, classBuilder, classBuilder.Capacity);
        return new ForegroundWindow(processName, title, IsFullscreen(hwnd), classBuilder.ToString(), hwnd);
    }

    private static bool IsFullscreen(IntPtr hwnd)
    {
        if (!GetWindowRect(hwnd, out Rect window))
        {
            return false;
        }

        IntPtr monitor = MonitorFromWindow(hwnd, 2 /* MONITOR_DEFAULTTONEAREST */);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info))
        {
            return false;
        }

        Rect screen = info.Monitor;
        return window.Left <= screen.Left && window.Top <= screen.Top
            && window.Right >= screen.Right && window.Bottom >= screen.Bottom;
    }

    public void Dispose() => Stop();
}
