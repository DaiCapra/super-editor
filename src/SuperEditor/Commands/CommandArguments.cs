using System.Text;
using System.Text.Json;
using SuperEditor.Files;

namespace SuperEditor.Commands;

/// <summary>
/// The text after a command's name, taken one argument at a time. Spaces go between arguments, and one that has a space
/// in it is written in double quotes, as a JSON string is.
/// </summary>
/// <param name="command">The command they're for, which a refusal says how to write.</param>
public sealed class CommandArguments(IEditorCommand command, string text)
{
    private string _left = text.Trim();

    /// <summary>
    /// A name as a command takes it for one argument: as it is, or in quotes when it has a space in it. Whatever puts
    /// a command together out of names, such as an entity's path, writes them with this.
    /// </summary>
    public static string Written(string name) =>
        name.Length == 0 || name[0] == '"' || name.Any(char.IsWhiteSpace) ? JsonValues.Text(name) : name;

    /// <summary>Whether there's anything left, for a command whose last argument can be left out.</summary>
    public bool Any => _left.Length > 0;

    /// <summary>The next argument. A command that has none left is refused.</summary>
    public string Next()
    {
        if (_left.Length == 0)
        {
            throw Missing();
        }

        int end = _left[0] == '"' ? QuotedLength(_left) : 0;
        while (end < _left.Length && !char.IsWhiteSpace(_left[end]))
        {
            end++;
        }

        string argument = _left[..end];
        _left = _left[end..].TrimStart();
        return argument[0] == '"' ? Unquoted(argument) : argument;
    }

    /// <summary>
    /// The next argument as one name, or as several written in a JSON list, such as <c>["items/axe", "items/torch"]</c>.
    /// </summary>
    public IReadOnlyList<string> NextNames()
    {
        if (!_left.StartsWith('['))
        {
            return [Next()];
        }

        try
        {
            var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(_left));
            using var list = JsonDocument.ParseValue(ref reader);
            string[] names = [.. list.RootElement.EnumerateArray().Select(name => name.GetString()!).Distinct()];
            if (names.Length > 0 && !names.Contains(null))
            {
                _left = Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(_left).AsSpan((int)reader.BytesConsumed)).TrimStart();
                return names;
            }
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            // What's wrong with it is said below.
        }

        throw new CommandRefused("That isn't a list of names. Several are written like [\"items/axe\", \"items/torch\"].");
    }

    /// <summary>Several names as <see cref="NextNames"/> takes them, and one as it is.</summary>
    public static string Written(IReadOnlyList<string> names) =>
        names.Count == 1 ? Written(names[0]) : JsonValues.List(names.Select(JsonValues.Text));

    /// <summary>Everything that's left, spaces and all. A command that has nothing left is refused.</summary>
    public string Rest()
    {
        if (_left.Length == 0)
        {
            throw Missing();
        }

        string rest = _left;
        _left = "";
        return rest;
    }

    /// <summary>Everything that's left as the one JSON value it has to be. Anything else is refused.</summary>
    public string Json()
    {
        string json = Rest();
        return JsonValues.IsValue(json)
            ? json
            : throw new CommandRefused($"{json} isn't one JSON value. Text goes in double quotes, such as \"lever\", and three numbers are written [1, 0, 2].");
    }

    /// <summary>Refuses a command that has more after it than it takes.</summary>
    public void End()
    {
        if (_left.Length > 0)
        {
            throw new CommandRefused(command.Arguments.Length == 0
                ? $"{command.Name} takes nothing after it, and this has {_left}."
                : $"{command.Name} doesn't take {_left} at its end. It's written {command.Usage}, such as {command.Example}.");
        }
    }

    private CommandRefused Missing() =>
        new($"{command.Name} needs more after it. It's written {command.Usage}, such as {command.Example}.");

    /// <summary>How long the quoted text at the start is with both its quotes, or all of it when the last quote is missing.</summary>
    private static int QuotedLength(string text)
    {
        for (int i = 1; i < text.Length; i++)
        {
            if (text[i] == '\\')
            {
                i++;
            }
            else if (text[i] == '"')
            {
                return i + 1;
            }
        }

        return text.Length;
    }

    private static string Unquoted(string argument)
    {
        try
        {
            return JsonSerializer.Deserialize<string>(argument)!;
        }
        catch (JsonException)
        {
            throw new CommandRefused($"{argument} isn't a name in quotes. A name with a space in it is written like \"big door\".");
        }
    }
}
