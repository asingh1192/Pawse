namespace Pawse.Core;

/// <summary>
/// Apps Pawse never looks at. When an excluded app is in front, its title is
/// discarded immediately and never matched, shown, or stored.
/// </summary>
public static class Exclusions
{
    /// <summary>Default excluded process names (without .exe), compared case-insensitively.
    /// Password managers first; the user can extend this in settings (Phase 5).</summary>
    public static IReadOnlySet<string> DefaultProcesses { get; } =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "1Password",
            "Bitwarden",
            "KeePass",
            "KeePassXC",
            "LastPass",
            "Dashlane",
            "NordPass",
            "ProtonPass",
        };

    public static bool IsExcluded(string? processName, IReadOnlySet<string>? processes = null)
    {
        if (string.IsNullOrWhiteSpace(processName))
        {
            return false;
        }

        string name = processName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? processName[..^4]
            : processName;
        return (processes ?? DefaultProcesses).Contains(name);
    }
}
