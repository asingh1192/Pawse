using System.Windows;
using System.Windows.Controls;
using Pawse.Core;

namespace Pawse.App;

/// <summary>Phase 5 settings: patience, distraction toggles, duty hours,
/// start-with-Windows, whitelist management, today's counts.</summary>
public partial class SettingsWindow : Window
{
    private readonly SettingsStore _settings;
    private readonly Dictionary<string, CheckBox> _distractionBoxes = [];

    public SettingsWindow(SettingsStore settings)
    {
        InitializeComponent();
        _settings = settings;

        Patience10.IsChecked = Math.Abs(settings.PatienceSeconds - 10) < 0.1;
        Patience300.IsChecked = Math.Abs(settings.PatienceSeconds - 300) < 0.1;
        Patience60.IsChecked = Patience10.IsChecked != true && Patience300.IsChecked != true;

        foreach (DistractionMatcher.Rule rule in DistractionMatcher.DefaultRules)
        {
            var box = new CheckBox
            {
                Content = rule.Name,
                IsChecked = settings.EnabledDistractions.Contains(rule.Name),
                Margin = new Thickness(0, 2, 0, 2),
            };
            _distractionBoxes[rule.Name] = box;
            DistractionList.Children.Add(box);
        }

        for (int hour = 0; hour < 24; hour++)
        {
            DutyStart.Items.Add($"{hour:00}:00");
            DutyEnd.Items.Add($"{hour:00}:00");
        }
        DutyEnabled.IsChecked = settings.DutyHoursEnabled;
        DutyStart.SelectedIndex = Math.Clamp(settings.DutyStartHour, 0, 23);
        DutyEnd.SelectedIndex = Math.Clamp(settings.DutyEndHour, 0, 23);
        StartWithWindows.IsChecked = settings.StartWithWindows;

        foreach (string title in settings.Whitelist)
        {
            WhitelistBox.Items.Add(title);
        }

        StatsText.Text = settings.StatsDate == DateTime.Now.ToString("yyyy-MM-dd")
            ? $"{settings.StatsWarnings} warnings · {settings.StatsSnoozes} snoozes · {settings.StatsSlaps} slaps"
            : "No drifts yet today. Good dog, good human.";

        RemoveWhitelist.Click += (_, _) =>
        {
            if (WhitelistBox.SelectedItem is string selected)
            {
                WhitelistBox.Items.Remove(selected);
            }
        };
        CancelButton.Click += (_, _) => { DialogResult = false; Close(); };
        SaveButton.Click += (_, _) =>
        {
            _settings.PatienceSeconds =
                Patience10.IsChecked == true ? 10 :
                Patience300.IsChecked == true ? 300 : 60;
            _settings.EnabledDistractions = _distractionBoxes
                .Where(pair => pair.Value.IsChecked == true)
                .Select(pair => pair.Key)
                .ToList();
            _settings.DutyHoursEnabled = DutyEnabled.IsChecked == true;
            _settings.DutyStartHour = DutyStart.SelectedIndex;
            _settings.DutyEndHour = DutyEnd.SelectedIndex;
            _settings.StartWithWindows = StartWithWindows.IsChecked == true;
            _settings.Whitelist = WhitelistBox.Items.Cast<string>().ToList();
            _settings.Save();
            DialogResult = true;
            Close();
        };
    }
}
