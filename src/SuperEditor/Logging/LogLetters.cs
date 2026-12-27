namespace SuperEditor.Logging;

/// <summary>
/// How wide the letters of the log's lines are, to tell which one the mouse is on and where a selection's ends are. Super
/// says how big a text is and not where its letters are, so <see cref="LogText"/> has it measure each pair of letters
/// once, as the room a letter takes depends on the one before it.
/// </summary>
internal sealed class LogLetters
{
    /// <summary>How many letters of a line are measured, which is more than the widest screen has room for.</summary>
    private const int Most = 2000;

    /// <summary>What stands for the letter before the first.</summary>
    private const char Start = '\0';

    private readonly Dictionary<(char Before, char Letter), float> _widths = [];

    /// <summary>Forgets every width, for when the interface's scale changes: letters are a whole number of pixels tall.</summary>
    public void Forget() => _widths.Clear();

    /// <summary>The texts that have to be measured before places in these lines can be told.</summary>
    public IReadOnlyList<string> Missing(IEnumerable<string> lines)
    {
        var missing = new HashSet<string>();
        foreach (string line in lines)
        {
            char before = Start;
            foreach (char letter in line.AsSpan(0, Math.Min(line.Length, Most)))
            {
                if (!_widths.ContainsKey((before, letter)))
                {
                    // A pair is measured less its first letter, so that has to be known by itself too.
                    if (before != Start && !_widths.ContainsKey((Start, before)))
                    {
                        missing.Add(before.ToString());
                    }

                    missing.Add(before == Start ? letter.ToString() : $"{before}{letter}");
                }

                before = letter;
            }
        }

        // The single letters first, as the pairs count on them.
        return [.. missing.OrderBy(text => text.Length)];
    }

    /// <summary>Notes how wide one of the <see cref="Missing"/> texts is.</summary>
    public void Learn(string text, float width)
    {
        if (text.Length == 1)
        {
            _widths[(Start, text[0])] = width;
        }
        else
        {
            _widths[(text[0], text[1])] = width - _widths.GetValueOrDefault((Start, text[0]));
        }
    }

    /// <summary>How far into the line this letter begins.</summary>
    public float PlaceOf(string line, int index)
    {
        float width = 0f;
        char before = Start;
        for (int i = 0; i < Math.Min(Math.Min(line.Length, Most), index); i++)
        {
            width += _widths.GetValueOrDefault((before, line[i]));
            before = line[i];
        }

        return width;
    }

    /// <summary>The gap between two letters that's nearest to this far into the line, as the number of letters before it.</summary>
    public int IndexAt(string line, float place)
    {
        float width = 0f;
        char before = Start;
        for (int i = 0; i < Math.Min(line.Length, Most); i++)
        {
            float letter = _widths.GetValueOrDefault((before, line[i]));
            if (place < width + letter / 2f)
            {
                // A character outside the first 65536 is two letters here, and stays whole.
                return i > 0 && char.IsSurrogatePair(line[i - 1], line[i]) ? i - 1 : i;
            }

            width += letter;
            before = line[i];
        }

        return line.Length;
    }
}
