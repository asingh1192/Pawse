using System.Runtime.InteropServices;

namespace Pawse.Windows;

/// <summary>
/// Win32 helpers for the transparent overlay window:
/// click-through toggling, never stealing focus, hidden from Alt+Tab.
/// </summary>
public static class OverlayWindow
{
    private const int GwlExStyle = -20;
    private const int WsExTransparent = 0x00000020;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point point);

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    /// <summary>Apply the permanent overlay styles: no focus stealing, no Alt+Tab entry.</summary>
    public static void MakeOverlay(IntPtr hwnd)
    {
        int style = GetWindowLong(hwnd, GwlExStyle);
        SetWindowLong(hwnd, GwlExStyle, style | WsExToolWindow | WsExNoActivate);
    }

    /// <summary>
    /// When click-through is on, mouse clicks pass to the window underneath.
    /// We turn it off only while the cursor is over the dog itself.
    /// </summary>
    public static void SetClickThrough(IntPtr hwnd, bool clickThrough)
    {
        int style = GetWindowLong(hwnd, GwlExStyle);
        int updated = clickThrough
            ? style | WsExTransparent
            : style & ~WsExTransparent;

        if (updated != style)
        {
            SetWindowLong(hwnd, GwlExStyle, updated);
        }
    }

    /// <summary>Cursor position in physical screen pixels.</summary>
    public static (int X, int Y) CursorPosition()
    {
        return GetCursorPos(out Point p) ? (p.X, p.Y) : (0, 0);
    }
}
