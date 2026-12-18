using System.IO;
using System.Text.Json;

namespace Pawse.App;

/// <summary>
/// Local settings in %AppData%\Pawse\settings.json. Phase 3 stores the
/// whitelist and the patience choice; Phase 5 grows this into full settings.
/// No titles are stored except whitelist entries the user explicitly approved.
/// </summary>
public sealed class SettingsStore
{
    public List<string> Whitelist { get; set; } = [];
    public double PatienceSeconds { get; set; } = 60;

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Pawse", "settings.json");

    public static SettingsStore Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                return JsonSerializer.Deserialize<SettingsStore>(File.ReadAllText(FilePath))
                       ?? new SettingsStore();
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
