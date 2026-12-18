using System.Windows;

namespace Pawse.App;

/// <summary>
/// Phase 2 debug view: shows exactly what the watcher sees and how it is
/// classified, so the user can verify the privacy claims with their own eyes.
/// Nothing shown here is saved to disk or sent anywhere.
/// </summary>
public partial class DebugWindow : Window
{
    private const int MaxLogLines = 50;

    public DebugWindow()
    {
        InitializeComponent();
        StatusText.Text = "Watcher starting…";
    }

    public void ShowStatus(string status, string logLine)
    {
        StatusText.Text = status;
        LogList.Items.Insert(0, $"{DateTime.Now:HH:mm:ss}  {logLine}");
        while (LogList.Items.Count > MaxLogLines)
        {
            LogList.Items.RemoveAt(LogList.Items.Count - 1);
        }
    }
}
