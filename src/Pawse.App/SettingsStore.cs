using System.IO;
using System.Text.Json;

namespace Pawse.App;

/// <summary>
/// Local settings in %AppData%\Pawse\settings.json.
/// No titles are stored except whitelist entries the user explicitly approved.
/// Stats are counts only, never sites.
/// </summary>
public sealed class SettingsStore
{
    public List<string> Whitelist { get; set; } = [];
    public double PatienceSeconds { get; set; } = 60;
    public List<string> EnabledDistractions { get; set; } =
        ["Instagram", "Twitter/X", "YouTube", "Netflix", "Prime Video"];
    public bool DutyHoursEnabled { get; set; }
    public int DutyStartHour { get; set; } = 9;
    public int DutyEndHour { get; set; } = 18;
    public bool StartWithWindows { get; set; }
    public List<string> CustomDistractions { get; set; } = [];
    public double WarningSeconds { get; set; } = 3;
    public string SnoozePreset { get; set; } = "strict"; // strict | gentle
    public bool HasSeenWelcome { get; set; }
    public Companion? Animal { get; set; }
    public string DogName { get; set; } = "Milo";

    // Daily stats: counts only, reset when the date changes.
    public string StatsDate { get; set; } = "";
    public int StatsWarnings { get; set; }
    public int StatsSnoozes { get; set; }
    public int StatsSlaps { get; set; }

    public void BumpStat(string kind)
    {
        string today = DateTime.Now.ToString("yyyy-MM-dd");
        if (StatsDate != today)
        {
            StatsDate = today;
            StatsWarnings = StatsSnoozes = StatsSlaps = 0;
        }
        switch (kind)
        {
            case "warning": StatsWarnings++; break;
            case "snooze": StatsSnoozes++; break;
            case "slap": StatsSlaps++; break;
        }
        Save();
    }

    public bool IsOnDuty(DateTime now)
    {
        if (!DutyHoursEnabled)
        {
            return true;
        }
        int hour = now.Hour;
        return DutyStartHour <= DutyEndHour
            ? hour >= DutyStartHour && hour < DutyEndHour
            : hour >= DutyStartHour || hour < DutyEndHour; // overnight shift
    }

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Pawse", "settings.json");

    public static SettingsStore Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                SettingsStore loaded =
                    JsonSerializer.Deserialize<SettingsStore>(File.ReadAllText(FilePath))
                    ?? new SettingsStore();
                if (loaded.Animal is { } animal && !Enum.IsDefined(animal))
                    loaded.Animal = null;
                loaded.Whitelist = loaded.Whitelist
                    .Select(t => t.Trim())
                    .Where(t => t.Length > 0)
                    .Distinct(StringComparer.Ordinal)
                    .ToList();
                return loaded;
            }
        }
        catch (Exception)
        {
            // Corrupt settings should never stop the dog. Start fresh.
        }

        return new SettingsStore();
    }

    public void Save()
    {
        Whitelist = Whitelist
            .Select(t => t.Trim())
            .Where(t => t.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath,
                JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception)
        {
            // Settings are a convenience; failing to save must not crash Pawse.
        }
    }
}
