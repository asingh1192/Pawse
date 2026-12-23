using System.Text;
using System.Windows.Automation;

namespace Pawse.Windows;

/// <summary>Where the active tab's close button is, in physical screen pixels.</summary>
public sealed record TabCloseTarget(double CenterX, double CenterY, string TabName);

/// <summary>
/// Phase 4: find and invoke the active browser tab's real close button via
/// UI Automation. Safety rules (design doc §5.3): only the selected tab's own
/// close button counts; if it cannot be identified with confidence, abort —
/// never click blindly, never send a blind Ctrl+W, never close the wrong tab.
///
/// v2 (after first Windows test: button not found): browsers expose their tab
/// strip inconsistently, so identification is layered —
///   1. selected TabItem (SelectionItem pattern) and its close button;
///   2. TabItem whose name matches the foreground window title;
///   3. a lone "Close" button in the tab strip (top of window, not the
///      window's own X at the far top-right) when exactly one exists.
/// Anything ambiguous aborts. <see cref="Diagnose"/> dumps what the browser
/// actually exposes so failures can be fixed from evidence, not guesses.
/// </summary>
public static class TabCloser
{
    public static TabCloseTarget? FindCloseButton(IntPtr browserHwnd, string? windowTitle = null)
    {
        AutomationElement? button = FindButton(browserHwnd, windowTitle, out string tabName, null);
        if (button is null)
        {
            return null;
        }

        System.Windows.Rect rect = button.Current.BoundingRectangle;
        if (rect.IsEmpty || rect.Width <= 0 || rect.Height <= 0)
        {
            return null;
        }

        return new TabCloseTarget(rect.Left + rect.Width / 2, rect.Top + rect.Height / 2, tabName);
    }

    public static bool TryCloseSelectedTab(
        IntPtr browserHwnd, string? expectedTabNamePart = null, string? windowTitle = null,
        Action<TabCloseTarget>? onClosed = null)
    {
        AutomationElement? button = FindButton(browserHwnd, windowTitle, out string tabName, null);
        if (button is null)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(expectedTabNamePart)
            && !string.IsNullOrWhiteSpace(tabName)
            && !tabName.Contains(expectedTabNamePart, StringComparison.OrdinalIgnoreCase)
            && !expectedTabNamePart.Contains(tabName, StringComparison.OrdinalIgnoreCase))
        {
            return false; // tab changed under us: abort, per safety rules
        }

        if (button.TryGetCurrentPattern(InvokePattern.Pattern, out object pattern)
            && pattern is InvokePattern invoke)
        {
            // The button disappears when invoked. Capture its actual position first.
            var rect = onClosed is null ? System.Windows.Rect.Empty : button.Current.BoundingRectangle;
            invoke.Invoke();
            if (!rect.IsEmpty && rect.Width > 0 && rect.Height > 0)
                onClosed?.Invoke(new TabCloseTarget(rect.Left + rect.Width / 2, rect.Top + rect.Height / 2, tabName));
            return true;
        }

        return false;
    }

    /// <summary>Human-readable dump of what this window exposes to UI Automation
    /// around its tab strip. Safe: reads names/types/positions only.</summary>
    public static string Diagnose(IntPtr hwnd, string? windowTitle = null)
    {
        var log = new StringBuilder();
        log.AppendLine($"Window title: {windowTitle}");
        AutomationElement? button = FindButton(hwnd, windowTitle, out string tabName, log);
        log.AppendLine(button is null
            ? "RESULT: no close button identified (slap would abort)."
            : $"RESULT: close button identified for tab \"{tabName}\" at {button.Current.BoundingRectangle}.");
        return log.ToString();
    }

    private static AutomationElement? FindButton(
        IntPtr hwnd, string? windowTitle, out string tabName, StringBuilder? log)
    {
        tabName = "";
        if (hwnd == IntPtr.Zero)
        {
            log?.AppendLine("No window handle.");
            return null;
        }

        AutomationElement root;
        try
        {
            root = AutomationElement.FromHandle(hwnd);
        }
        catch (Exception ex)
        {
            log?.AppendLine($"FromHandle failed: {ex.GetType().Name}: {ex.Message}");
            return null;
        }

        System.Windows.Rect rootRect = root.Current.BoundingRectangle;
        log?.AppendLine($"Root: name=\"{root.Current.Name}\" class=\"{root.Current.ClassName}\" rect={rootRect}");

        List<AutomationElement> tabs = FindAll(root, ControlType.TabItem);
        log?.AppendLine($"TabItems found: {tabs.Count}");

        AutomationElement? chosenTab = null;
        foreach (AutomationElement tab in tabs)
        {
            bool selected = IsSelected(tab);
            string name = SafeName(tab);
            log?.AppendLine(
                $"  tab name=\"{name}\" selected={selected} rect={tab.Current.BoundingRectangle}");
            if (selected)
            {
                chosenTab = tab;
            }
        }

        if (chosenTab is null && windowTitle is not null)
        {
            // The active tab's name is normally the start of the window title.
            chosenTab = tabs.FirstOrDefault(tab =>
            {
                string name = SafeName(tab);
                return name.Length > 2
                       && windowTitle.Contains(name, StringComparison.OrdinalIgnoreCase);
            });
            if (chosenTab is not null)
            {
                log?.AppendLine($"Chose tab by title match: \"{SafeName(chosenTab)}\"");
            }
        }

        if (chosenTab is null && tabs.Count == 1)
        {
            chosenTab = tabs[0];
            log?.AppendLine("Only one tab; chose it.");
        }

        if (chosenTab is not null)
        {
            tabName = SafeName(chosenTab);
            List<AutomationElement> buttons = FindAll(chosenTab, ControlType.Button);
            log?.AppendLine($"Buttons inside chosen tab: {buttons.Count}");
            foreach (AutomationElement b in buttons)
            {
                log?.AppendLine($"  button name=\"{SafeName(b)}\" rect={b.Current.BoundingRectangle}");
            }

            AutomationElement? close = buttons.FirstOrDefault(b =>
                    SafeName(b).Contains("close", StringComparison.OrdinalIgnoreCase))
                ?? (buttons.Count == 1 ? buttons[0] : null);
            if (close is not null)
            {
                return close;
            }
        }

        // Fallback: "Close" buttons in the tab strip. The window's own X sits
        // at the far top-right; tab close buttons sit left of it. Only trust
        // this when exactly one candidate remains — otherwise we might close
        // the wrong tab, so abort.
        List<AutomationElement> allButtons = FindAll(root, ControlType.Button);
        var candidates = allButtons.Where(b =>
        {
            string name = SafeName(b);
            System.Windows.Rect r = b.Current.BoundingRectangle;
            return (name.Equals("Close", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("Close tab", StringComparison.OrdinalIgnoreCase))
                   && !r.IsEmpty
                   && r.Top >= rootRect.Top - 2
                   && r.Top <= rootRect.Top + 90
                   && r.Right <= rootRect.Right - 40;
        }).ToList();

        log?.AppendLine($"Tab-strip Close-button candidates: {candidates.Count}");
        foreach (AutomationElement c in candidates)
        {
            log?.AppendLine($"  candidate rect={c.Current.BoundingRectangle}");
        }

        if (candidates.Count == 1)
        {
            tabName = windowTitle ?? "";
            return candidates[0];
        }

        return null;
    }

    private static List<AutomationElement> FindAll(AutomationElement root, ControlType type)
    {
        try
        {
            AutomationElementCollection found = root.FindAll(
                TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty, type));
            return found.Cast<AutomationElement>().ToList();
        }
        catch (Exception)
        {
            return [];
        }
    }

    private static bool IsSelected(AutomationElement tab)
    {
        try
        {
            return tab.TryGetCurrentPattern(SelectionItemPattern.Pattern, out object p)
                   && p is SelectionItemPattern selection
                   && selection.Current.IsSelected;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static string SafeName(AutomationElement element)
    {
        try
        {
            return element.Current.Name ?? "";
        }
        catch (Exception)
        {
            return "";
        }
    }
}
