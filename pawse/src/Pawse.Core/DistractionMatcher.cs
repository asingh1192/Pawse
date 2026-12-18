namespace Pawse.Core;

/// <summary>
/// Matches a window title against the user's distraction list.
/// Pure logic, unit-tested. Phase 2 uses it only to preview classification
/// in the debug window; Phase 3's focus engine will act on it.
/// </summary>
public sealed class DistractionMatcher
{
    /// <summary>One distraction: a display name plus title patterns that count as a match.</summary>
    public sealed record Rule(string Name, IReadOnlyList<string> TitlePatterns);

    /// <summary>The user's default list (17 Dec 2026), with false-positive care:
    /// "Prime Video" not bare "Prime" (Amazon shopping), Twitter/X via patterns,
    /// never a bare "X" (it appears in countless titles).</summary>
    public static IReadOnlyList<Rule> DefaultRules { get; } =
    [
        new("Instagram", ["Instagram"]),
        new("Twitter/X", ["Twitter", " / X"]),
        new("YouTube", ["YouTube"]),
        new("Netflix", ["Netflix"]),
        new("Prime Video", ["Prime Video", "Amazon Prime Video"]),
    ];

    private readonly IReadOnlyList<Rule> _rules;

    public DistractionMatcher(IReadOnlyList<Rule>? rules = null)
    {
        _rules = rules ?? DefaultRules;
    }

    /// <summary>Returns the matched distraction name, or null if the title is clean.</summary>
    public string? Match(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return null;
        }

        foreach (Rule rule in _rules)
        {
            foreach (string pattern in rule.TitlePatterns)
            {
                if (title.Contains(pattern, StringComparison.OrdinalIgnoreCase))
                {
                    return rule.Name;
                }
            }
        }

        return null;
    }
}
