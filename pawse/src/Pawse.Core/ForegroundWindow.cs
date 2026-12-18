namespace Pawse.Core;

/// <summary>
/// What the watcher sees: the foreground app and its window title.
/// Read locally, matched locally, discarded. Never logged or sent anywhere.
/// </summary>
public sealed record ForegroundWindow(
    string ProcessName,
    string Title,
    bool IsFullscreen = false,
    string WindowClass = "",
    nint Handle = 0)
{
    public static readonly ForegroundWindow None = new("", "");
}
