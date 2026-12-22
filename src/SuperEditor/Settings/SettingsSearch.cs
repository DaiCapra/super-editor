namespace SuperEditor.Settings;

/// <summary>A setting a search found, and where it is, so the window can say so.</summary>
public sealed record SettingsMatch(SettingsPage Page, SettingsSection Section, Setting Setting);

/// <summary>Finds settings on every page at once by what a person types.</summary>
public static class SettingsSearch
{
    /// <summary>
    /// The settings that have every word of <paramref name="query"/> somewhere in what they're called, what they do,
    /// their keywords, or the titles they're under, in the pages' own order. A part of a word is enough, so the list
    /// narrows as a person types. A query with no words finds nothing.
    /// </summary>
    public static IReadOnlyList<SettingsMatch> Find(IReadOnlyList<SettingsPage> pages, string query)
    {
        string[] words = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return [];
        }

        return
        [
            .. from page in pages
               from section in page.Sections
               from setting in section.Items
               let match = new SettingsMatch(page, section, setting)
               where words.All(word => Has(match, word))
               select match,
        ];
    }

    private static bool Has(SettingsMatch match, string word) =>
        Holds(match.Setting.Label, word)
        || Holds(match.Setting.Description, word)
        || match.Setting.Keywords.Any(keyword => Holds(keyword, word))
        || Holds(match.Section.Title, word)
        || Holds(match.Page.Title, word);

    private static bool Holds(string text, string word) => text.Contains(word, StringComparison.OrdinalIgnoreCase);
}
