using System.Windows.Automation;

namespace Pawse.Windows;

/// <summary>Where the active tab's close button is, in physical screen pixels.</summary>
public sealed record TabCloseTarget(double CenterX, double CenterY, string TabName);

/// <summary>
/// Phase 4: find and invoke the active browser tab's real close button via
/// UI Automation. Safety rules (design doc §5.3): only the selected tab's own
/// close button counts; if it cannot be found, abort — never click blindly,
/// never send a blind Ctrl+W. Works across Chromium browsers and Firefox,
/// which both expose tab items with a close button in their UIA trees.
/// </summary>
public static class TabCloser
{
    /// <summary>Locate the selected tab's close button without clicking it.
    /// Used during the warning so the dog can run to the right spot.</summary>
    public static TabCloseTarget? FindCloseButton(IntPtr browserHwnd)
    {
        AutomationElement? button = FindSelectedTabCloseButton(browserHwnd, out string tabName);
        if (button is null)
        {
            return null;
        }

        System.Windows.Rect rect = button.Current.BoundingRectangle;
        if (rect.IsEmpty || rect.Width <= 0 || rect.Height <= 0)
        {
            return null;
        }

        return new TabCloseTarget(
            rect.Left + rect.Width / 2,
            rect.Top + rect.Height / 2,
            tabName);
    }

    /// <summary>
    /// Re-find and invoke the selected tab's close button.
    /// <paramref name="expectedTabNamePart"/> is a sanity check: when given,
    /// the selected tab's name must contain it, otherwise abort (the user may
    /// have switched tabs during the warning). Returns true if invoked.
    /// </summary>
    public static bool TryCloseSelectedTab(IntPtr browserHwnd, string? expectedTabNamePart = null)
    {
        AutomationElement? button = FindSelectedTabCloseButton(browserHwnd, out string tabName);
        if (button is null)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(expectedTabNamePart)
            && !tabName.Contains(expectedTabNamePart, StringComparison.OrdinalIgnoreCase)
            && !expectedTabNamePart.Contains(tabName, StringComparison.OrdinalIgnoreCase))
        {
            return false; // tab changed under us: abort, per safety rules
        }

        if (button.TryGetCurrentPattern(InvokePattern.Pattern, out object pattern)
            && pattern is InvokePattern invoke)
        {
            invoke.Invoke();
            return true;
        }

        return false;
    }

    private static AutomationElement? FindSelectedTabCloseButton(IntPtr hwnd, out string tabName)
    {
        tabName = "";
        if (hwnd == IntPtr.Zero)
        {
            return null;
        }

        AutomationElement root;
        try
        {
            root = AutomationElement.FromHandle(hwnd);
        }
        catch (Exception)
        {
            return null;
        }

        AutomationElementCollection tabs;
        try
        {
            tabs = root.FindAll(
                TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem));
        }
        catch (Exception)
        {
            return null;
        }

        foreach (AutomationElement tab in tabs)
        {
            bool selected = false;
            try
            {
                if (tab.TryGetCurrentPattern(SelectionItemPattern.Pattern, out object p)
                    && p is SelectionItemPattern selection)
                {
                    selected = selection.Current.IsSelected;
                }
            }
            catch (Exception)
            {
                // Some browsers do not expose selection; fall through.
            }

            if (!selected)
            {
                continue;
            }

            tabName = tab.Current.Name ?? "";
            AutomationElement? close = tab.FindFirst(
                TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));
            return close; // may be null: caller aborts safely
        }

        return null;
    }
}
