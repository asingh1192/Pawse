using System.Windows;
using System.Windows.Controls;
using Pawse.Core;

namespace Pawse.App;

/// <summary>
/// v0.6 dashboard: paper-collage zine style (cream paper, tomato + pool
/// stickers, serif headlines, marker scribbles, slightly rotated cards)
/// so Pawse feels like the dog — cute, happy, handmade. Beginner-first:
/// status, big pause button, custom duration, custom sites, duty hours,
/// whitelist, today's counts, all in one window.
/// </summary>
public partial class DashboardWindow : Window
{
    private readonly SettingsStore _settings;
    private readonly Action _applySettings;
    private readonly Action _togglePause;
    private readonly Action _testSlap;
    private readonly Func<string> _statusText;
    private readonly Func<string?> _whitelistCurrent;
    private readonly Action<string> _removeWhitelist;
    private readonly Dictionary<string, CheckBox> _distractionBoxes = [];

    public DashboardWindow(
        SettingsStore settings,
        Action applySettings,
        Action togglePause,
        Action testSlap,
        Action petDog,
        Func<bool> startDesktopFetch,
        Func<string> statusText,
        Func<string?> whitelistCurrent,
        Action<string> removeWhitelist,
        Action reloadSprites)
    {
        InitializeComponent();
        _settings = settings;
        _applySettings = applySettings;
        _togglePause = togglePause;
        _testSlap = testSlap;
        _statusText = statusText;
        _whitelistCurrent = whitelistCurrent;
        _removeWhitelist = removeWhitelist;

        DogImage.Source = Companions.Sprite(settings.Animal ?? Companion.Dog, DogState.Sit);
        SwitchPet.Click += (_, _) =>
        {
            var picker = new CompanionWindow(settings.Animal ?? Companion.Dog)
            {
                Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner
            };
            if (picker.ShowDialog() != true || picker.Selected == settings.Animal) return;
            settings.Animal = picker.Selected;
            settings.Save();
            reloadSprites();
            DogImage.Source = Companions.Sprite(picker.Selected, DogState.Sit);
        };
        PetButton.Click += (_, _) => petDog();
        DogImage.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount % 2 == 0) petDog();
        };
        FetchButton.Click += (_, _) =>
        {
            StatusText.Text = startDesktopFetch()
                ? "Flick the desktop ball in any direction."
                : _statusText();
        };
        RefreshStatus();

        DogNameBox.Text = settings.DogName;
        DogNameText.Text = $"{settings.DogName} is on duty! ♥";
        PatienceBox.Text = settings.PatienceSeconds.ToString("0");
        WarningBox.Text = settings.WarningSeconds.ToString("0");
        SnoozeStrict.IsChecked = settings.SnoozePreset != "gentle";
        SnoozeGentle.IsChecked = settings.SnoozePreset == "gentle";

        foreach (DistractionMatcher.Rule rule in DistractionMatcher.DefaultRules)
        {
            var box = new CheckBox
            {
                Content = rule.Name,
                IsChecked = settings.EnabledDistractions.Contains(rule.Name),
                FontFamily = new System.Windows.Media.FontFamily("Georgia"),
                Margin = new Thickness(0, 2, 0, 2),
            };
            _distractionBoxes[rule.Name] = box;
            DistractionList.Children.Add(box);
        }

        foreach (string site in settings.CustomDistractions)
        {
            CustomSiteList.Items.Add(site);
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

        PauseButton.Click += (_, _) => { _togglePause(); RefreshStatus(); };
        TestSlapButton.Click += (_, _) => _testSlap();
        WhitelistCurrentButton.Click += (_, _) =>
        {
            string? title = _whitelistCurrent();
            RefreshWhitelist();
            StatusText.Text = title is null
                ? "Nothing to whitelist right now — open the distracting page first, then click this."
                : $"Whitelisted: {title} ♥";
        };
        AddSiteButton.Click += (_, _) => AddCustomSite();
        CustomSiteBox.KeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Enter)
            {
                AddCustomSite();
            }
        };
        RemoveSiteButton.Click += (_, _) =>
        {
            if (CustomSiteList.SelectedItem is string selected)
            {
                CustomSiteList.Items.Remove(selected);
            }
        };
        RemoveWhitelistButton.Click += (_, _) =>
        {
            if (WhitelistBox.SelectedItem is string selected)
            {
                _removeWhitelist(selected);
                RefreshWhitelist();
                StatusText.Text = "Removed from whitelist.";
            }
        };
        RefreshWhitelist();
        CloseButton.Click += (_, _) => Close();
        SaveButton.Click += (_, _) => Save();
    }

    private void RefreshWhitelist()
    {
        WhitelistBox.Items.Clear();
        foreach (string title in _settings.Whitelist.Select(t => t.Trim()).Distinct(StringComparer.Ordinal))
        {
            WhitelistBox.Items.Add(title);
        }
    }

    private void RefreshStatus()
    {
        RefreshWhitelist();
        StatusText.Text = _statusText();
        StatsText.Text = _settings.StatsDate == DateTime.Now.ToString("yyyy-MM-dd")
            ? $"today: {_settings.StatsWarnings} warnings\n{_settings.StatsSnoozes} snoozes · {_settings.StatsSlaps} slaps"
            : "today: no drifts yet!\ngood pet, good human";
    }

    private void AddCustomSite()
    {
        string site = CustomSiteBox.Text.Trim();
        if (site.Length < 2)
        {
            return;
        }
        if (!CustomSiteList.Items.Cast<string>()
                .Contains(site, StringComparer.OrdinalIgnoreCase))
        {
            CustomSiteList.Items.Add(site);
        }
        CustomSiteBox.Clear();
    }

    private void Save()
    {
        if (!double.TryParse(PatienceBox.Text, out double patience))
        {
            patience = 60;
        }
        if (!double.TryParse(WarningBox.Text, out double warning))
        {
            warning = 3;
        }

        string dogName = DogNameBox.Text.Trim();
        _settings.DogName = dogName.Length > 0 ? dogName : "Milo";
        DogNameText.Text = $"{_settings.DogName} is on duty! ♥";
        _settings.PatienceSeconds = Math.Clamp(patience, 5, 3600);
        _settings.WarningSeconds = Math.Clamp(warning, 1, 30);
        _settings.SnoozePreset = SnoozeGentle.IsChecked == true ? "gentle" : "strict";
        _settings.EnabledDistractions = _distractionBoxes
            .Where(pair => pair.Value.IsChecked == true)
            .Select(pair => pair.Key)
            .ToList();
        _settings.CustomDistractions = CustomSiteList.Items.Cast<string>().ToList();
        _settings.DutyHoursEnabled = DutyEnabled.IsChecked == true;
        _settings.DutyStartHour = DutyStart.SelectedIndex;
        _settings.DutyEndHour = DutyEnd.SelectedIndex;
        _settings.StartWithWindows = StartWithWindows.IsChecked == true;
        _settings.Whitelist = WhitelistBox.Items.Cast<string>().ToList();
        _settings.HasSeenWelcome = true;
        _settings.Save();
        _applySettings();
        RefreshStatus();
        StatusText.Text = $"Saved! {_settings.DogName} is guarding with your new rules. 🐾";
    }
}
