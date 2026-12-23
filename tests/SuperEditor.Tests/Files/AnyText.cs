using System.Text;

namespace SuperEditor.Tests.Files;

/// <summary>JSON texts written every way they can be, picked by chance and the same for the same seed.</summary>
internal sealed class AnyText(int seed)
{
    private static readonly string[] Keys = ["a", "b", "tür", "日本", "🚪", "e \" f"];
    private readonly Random _random = new(seed);
    private readonly string _break = seed % 3 == 0 ? "\r\n" : "\n";

    public string Object(int depth)
    {
        string[] keys = Shuffled()[.._random.Next(5)];
        var text = new StringBuilder("{").Append(Space());
        for (int i = 0; i < keys.Length; i++)
        {
            text.Append('"').Append(keys[i].Replace("\"", "\\\"")).Append('"').Append(Blank()).Append(':').Append(Space()).Append(Value(depth - 1)).Append(Space());
            if (i < keys.Length - 1 || _random.Next(2) == 0)
            {
                text.Append(',').Append(Space());
            }
        }

        return text.Append('}').ToString();
    }

    public string[] Path() => [.. Enumerable.Range(0, _random.Next(1, 4)).Select(_ => Keys[_random.Next(Keys.Length)])];

    public string[] Shuffled()
    {
        string[] keys = [.. Keys];
        _random.Shuffle(keys);
        return keys;
    }

    private string Value(int depth) => _random.Next(depth > 0 ? 7 : 4) switch
    {
        0 => "-1.5e3",
        1 => "\"// 🚪 \\\" , }\"",
        2 => "[ 1, /* , */ { \"a\": 2, }, ]",
        3 => "null",
        _ => Object(depth),
    };

    /// <summary>What can stand in front of a colon, where the reader of these files takes no comment.</summary>
    private string Blank() => _random.Next(8) switch
    {
        0 => _break,
        1 => "\t ",
        _ => string.Empty,
    };

    private string Space() => _random.Next(12) switch
    {
        0 or 1 or 2 or 3 => " ",
        4 or 5 => _break + "  ",
        6 => _break + _break + "\t",
        7 => " /* größe , \" */ ",
        8 => " // 🚪 } it's" + _break,
        9 => "/* one" + _break + " two */",
        _ => string.Empty,
    };
}
