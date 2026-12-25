namespace SuperEditor.Settings;

/// <summary>Finds settings on every page at once by what a person types.</summary>
public static class SettingsSearch
{
    /// <summary>
    /// The settings that have every word of <paramref name="query"/> somewhere in what they're called, what they do,
    /// their keywords, or the titles they're under, by the page they're on and in the pages' own order. A part of a word
    /// is enough, so the list narrows as a person types. A query with no words finds nothing.
    /// </summary>
    public static ILookup<SettingsPage, Setting> Find(IReadOnlyList<SettingsPage> pages, string query)
    {
        string[] words = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var found =
            from page in pages
            from section in page.Sections
            from setting in section.Items
            let texts = (string[])[setting.Label, setting.Description, .. setting.Keywords, section.Title, page.Title]
            where words.Length > 0 && words.All(word => texts.Any(text => text.Contains(word, StringComparison.OrdinalIgnoreCase)))
            select (page, setting);
        return found.ToLookup(match => match.page, match => match.setting);
    }
}
