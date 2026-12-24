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
        return
        [
            .. from page in pages
               from section in page.Sections
               from setting in section.Items
               let texts = (string[])[setting.Label, setting.Description, .. setting.Keywords, section.Title, page.Title]
               where words.Length > 0 && words.All(word => texts.Any(text => text.Contains(word, StringComparison.OrdinalIgnoreCase)))
               select new SettingsMatch(page, section, setting),
        ];
    }
}
