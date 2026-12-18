namespace Pawse.Core;

/// <summary>
/// Windows shell panels that float over the current app without replacing it:
/// Start menu, search, calendar/notification centre, quick settings (volume,
/// network, battery), widgets, task switching, tray overflow.
/// Opening one does not mean the user left their distraction, so the watcher
/// ignores these completely — the focus timer keeps running (user's call,
/// 18 Dec 2026). Opening a real app still counts as leaving.
/// Pawse's own windows are ignored too, so opening the debug window or
/// clicking the dog never resets a timer.
/// </summary>
public static class ShellOverlays
{
    /// <summary>Processes whose windows are always shell panels, never real apps.</summary>
    private static readonly HashSet<string> ShellProcesses =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "ShellExperienceHost",   // quick settings, calendar, notifications
            "StartMenuExperienceHost",
            "SearchHost",
            "SearchApp",
            "TextInputHost",         // emoji / clipboard / voice panels
            "Widgets",
            "WidgetService",
            "Pawse",                 // our own overlay + debug window
        };

    /// <summary>Explorer also hosts real File Explorer windows, so for explorer
    /// only specific panel titles/classes are ignored.</summary>
    private static readonly HashSet<string> ExplorerPanelTitles =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "Start",
            "Search",
            "Task View",
            "Task Switching",
            "Notification Center",
            "Calendar",
            "Quick settings",
            "Volume",
            "Network",
            "Battery",
            "Widgets",
            "Copilot",
        };

    private static readonly HashSet<string> ShellWindowClasses =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "Shell_TrayWnd",
            "Shell_SecondaryTrayWnd",
            "NotifyIconOverflowWindow",
            "TopLevelWindowForOverflowXamlIsland",
        };

    public static bool IsIgnored(string? processName, string? title, string? windowClass = null)
    {
        if (string.IsNullOrWhiteSpace(processName))
        {
            return true; // transient: no foreground window right now
        }

        string name = processName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? processName[..^4]
            : processName;

        if (ShellProcesses.Contains(name))
        {
            return true;
        }

        if (windowClass is not null && ShellWindowClasses.Contains(windowClass))
        {
            return true;
        }

        return string.Equals(name, "explorer", StringComparison.OrdinalIgnoreCase)
               && title is not null
               && ExplorerPanelTitles.Contains(title.Trim());
    }
}
