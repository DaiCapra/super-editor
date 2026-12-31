using System.Text.Json;
using SuperEditor.Files;

namespace SuperEditor.Live;

/// <summary>An entity of the running game, as the game last told of it.</summary>
/// <param name="id">What the game's link calls it, such as <c>#12.0</c>.</param>
/// <param name="scene">The scene file it's from, or null for one the game made itself.</param>
/// <param name="path">Its path in that scene.</param>
/// <param name="placed">Whether the game's code placed that scene, and didn't just go to it.</param>
public sealed class LiveEntity(string id, string? scene, string? path, bool placed = false)
{
    private readonly SortedDictionary<string, string> _components = new(StringComparer.Ordinal);

    public string Id { get; } = id;

    public string? Scene { get; } = scene;

    public string? Path { get; } = path;

    /// <summary>
    /// Whether it's from a copy of its scene that the game's code placed. A game made with an older Super doesn't say, and
    /// then it's false.
    /// </summary>
    public bool Placed { get; } = placed;

    /// <summary>The first number of its id, which later entities have a higher one of, unless they took over a free one.</summary>
    public int Number { get; } = int.TryParse(id.AsSpan(1, Math.Max(id.IndexOf('.') - 1, 0)), out int number) ? number : 0;

    /// <summary>Its components by name, each with its value as JSON.</summary>
    public IReadOnlyDictionary<string, string> Components => _components;

    /// <summary>Its transform and its model as JSON, as among its components, for whoever looks at all entities on every tick.</summary>
    internal string? TransformText { get; private set; }

    internal string? ModelText { get; private set; }

    /// <summary>Whether physics moves it: it falls, and keeps its speed when it's put elsewhere.</summary>
    public bool IsDynamic { get; private set; }

    /// <summary>The id of the entity it's under, or null at the top.</summary>
    public string? Parent { get; private set; }

    /// <summary>Rises with every change to a component.</summary>
    public int Revision { get; private set; }

    /// <summary>Rises with every change to a component but its transform, which is the one that changes when a thing moves.</summary>
    internal int Rest { get; private set; }

    /// <summary>Rises when a component came or went.</summary>
    internal int Kinds { get; private set; }

    /// <summary>
    /// What to call it: its name in the scene file, else the model it shows, else its first component, which for one the
    /// game made says most about it.
    /// </summary>
    public string Name => Path is { } path ? path[(path.LastIndexOf('/') + 1)..]
        : ModelName() ?? _components.Keys.FirstOrDefault(name => name is not (LiveWorld.Parent or LiveWorld.Transform)) ?? "entity";

    /// <summary>Gives a component a value, or takes it away with null. Returns whether the tree may look different now.</summary>
    internal bool Set(string component, string? value)
    {
        bool cameOrWent = _components.ContainsKey(component) != value is not null;
        if (value is null)
        {
            _components.Remove(component);
        }
        else
        {
            _components[component] = value;
        }

        Revision++;
        Rest += component == LiveWorld.Transform ? 0 : 1;
        Kinds += cameOrWent ? 1 : 0;
        switch (component)
        {
            case LiveWorld.Parent:
                Parent = Value(value);
                break;
            case LiveWorld.Transform:
                TransformText = value;
                break;
            case LiveWorld.Model:
                ModelText = value;
                break;
            case LiveWorld.Body:
                IsDynamic = value is not null && JsonFiles.Parse(value) is { ValueKind: JsonValueKind.Object } body
                    && body.TryGetProperty("kind", out var kind) && JsonValues.TextOf(kind) == "dynamic";
                break;
        }

        return component is LiveWorld.Parent or LiveWorld.Model || cameOrWent;
    }

    private string? ModelName() => Value(_components.GetValueOrDefault(LiveWorld.Model)) is { Length: > 0 } file
        ? System.IO.Path.GetFileNameWithoutExtension(file)
        : null;

    /// <summary>The text in a component that has only a value, such as a model.</summary>
    private static string? Value(string? json) =>
        json is not null && JsonFiles.Parse(json) is { ValueKind: JsonValueKind.Object } parts && parts.TryGetProperty("value", out var value)
            ? JsonValues.TextOf(value)
            : null;
}

/// <summary>The entities of the running game, kept up to date from the lines its link sends.</summary>
public sealed class LiveWorld
{
    public const string Parent = "parent";
    public const string Model = "model";
    public const string Transform = "transform";
    public const string Body = "body";

    private readonly Dictionary<string, LiveEntity> _entities = new(StringComparer.Ordinal);

    /// <summary>The components' names, so that each is one text however often the game says it.</summary>
    private readonly HashSet<string> _names = new(StringComparer.Ordinal);
    private bool _reshaped;

    /// <summary>The entities by id.</summary>
    public IReadOnlyDictionary<string, LiveEntity> Entities => _entities;

    /// <summary>The tick the game was at when it last told of them, or null before it has.</summary>
    public long? Tick { get; private set; }

    /// <summary>Rises when entities came, went, moved in the tree or may be called something else.</summary>
    public int Shape { get; private set; }

    /// <summary>Rises each time a tick has been told in full, and when everything is forgotten.</summary>
    public int Revision { get; private set; }

    /// <summary>Takes in one line, which is of the entities, and skips what it doesn't know.</summary>
    public void Read(string line)
    {
        if (!ReadSet(line))
        {
            Read(new LinkWords(line));
        }
    }

    /// <summary>
    /// Takes in a component's new value, which is nearly all a game says and can be thousands of lines a tick. So it only
    /// makes a text of the value. It's false for any other line, and for one with quotes round its words.
    /// </summary>
    private bool ReadSet(string line)
    {
        const string set = "set ";
        if (!line.StartsWith(set, StringComparison.Ordinal))
        {
            return false;
        }

        var left = line.AsSpan(set.Length);
        int afterId = left.IndexOf(' ');
        int afterName = afterId < 0 ? -1 : left[(afterId + 1)..].IndexOf(' ');
        if (afterId <= 0 || afterName <= 0 || left[0] == '"' || left[afterId + 1] == '"')
        {
            return false;
        }

        if (_entities.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(left[..afterId], out var entity))
        {
            var said = left.Slice(afterId + 1, afterName);
            var names = _names.GetAlternateLookup<ReadOnlySpan<char>>();
            if (!names.TryGetValue(said, out string? name))
            {
                _names.Add(name = said.ToString());
            }

            _reshaped |= entity.Set(name, line[(set.Length + afterId + afterName + 2)..]);
        }

        return true;
    }

    public void Read(LinkWords line)
    {
        switch (line.Take())
        {
            case "spawn" when line.Take() is { } id:
                _entities[id] = new LiveEntity(id, line.Take(), line.Take(), line.Take() == "placed");
                _reshaped = true;
                break;
            case "destroy" when line.Take() is { } id:
                _reshaped |= _entities.Remove(id);
                break;
            case "set" when line.Take() is { } id && line.Take() is { } component && _entities.TryGetValue(id, out var entity):
                _reshaped |= entity.Set(component, line.Rest);
                break;
            case "unset" when line.Take() is { } id && line.Take() is { } component && _entities.TryGetValue(id, out var entity):
                _reshaped |= entity.Set(component, null);
                break;
            case "tick" when long.TryParse(line.Take(), out long tick):
                Tick = tick;
                Settle();
                break;
        }
    }

    /// <summary>Forgets everything, before the game tells of it all anew.</summary>
    public void Clear()
    {
        _entities.Clear();
        Tick = null;
        _reshaped = true;
        Settle();
    }

    /// <summary>The tree is only another one once a tick is whole, so nothing shows halfway through one.</summary>
    private void Settle()
    {
        Revision++;
        if (_reshaped)
        {
            _reshaped = false;
            Shape++;
        }
    }
}

/// <summary>The words of one line of the game's link, taken one after another.</summary>
public sealed class LinkWords(string line)
{
    private int _at;

    /// <summary>What's left of the line, as it is.</summary>
    public string Rest => line[_at..];

    /// <summary>The next word, without the quotes it may have, or null when there are no more.</summary>
    public string? Take()
    {
        while (_at < line.Length && line[_at] == ' ')
        {
            _at++;
        }

        if (_at == line.Length)
        {
            return null;
        }

        int start = _at;
        bool quoted = line[_at] == '"';
        for (_at++; _at < line.Length && (quoted || line[_at] != ' '); _at++)
        {
            if (quoted && line[_at] == '\\')
            {
                _at++;
            }
            else if (quoted && line[_at] == '"')
            {
                quoted = false;
            }
        }

        _at = Math.Min(_at, line.Length);
        string word = line[start.._at];
        if (_at < line.Length)
        {
            _at++;
        }

        return word[0] == '"' && JsonValues.IsValue(word) ? JsonValues.TextOf(word) ?? word : word;
    }
}
