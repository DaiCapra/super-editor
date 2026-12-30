using System.Text;
using System.Text.Json;
using SuperEditor.Files;

namespace SuperEditor.Scenes;

/// <summary>Something wrong in a scene file, and the line it's on, from 1.</summary>
/// <param name="Entity">The path of the entity it's in, or null when it's in none the scene has.</param>
public sealed record SceneProblem(int Line, string Message, string? Entity = null);

/// <summary>
/// What reading a scene file gave: the scene, or null when the file isn't JSON a scene can be read from, and everything
/// that was wrong with it. A scene with problems is still a scene: the parts that were wrong are left out.
/// </summary>
public sealed record SceneReading(Scene? Scene, IReadOnlyList<SceneProblem> Problems);

/// <summary>
/// Reads a scene file: JSON, with comments and trailing commas, whose <c>entities</c> are keyed by name. In an entity,
/// <c>children</c> holds more entities, <c>scene</c> names a scene placed there and <c>prefab</c> a prefab, and every other key is a component. A
/// game reads none of a file that has a mistake in it, and this reads what it can and says what's wrong.
/// </summary>
/// <remarks>
/// Whether a component is one the game has, and its values fit, is for the game's own check to say: only the game knows its
/// components.
/// </remarks>
public static class SceneReader
{
    internal const string EntitiesKey = "entities";
    internal const string ChildrenKey = "children";
    internal const string SceneKey = "scene";
    internal const string PrefabKey = "prefab";

    private const string SchemaKey = "$schema";
    private const string HalfLetter = "A name or a text here has a \\u escape for half a letter, with the other half missing.";

    /// <summary>Whether a key in an entity is one of the format's own and not a component.</summary>
    internal static bool IsOwnKey(string key) => key is ChildrenKey || IsPlacing(key);

    /// <summary>Whether a key in an entity names what's placed there.</summary>
    internal static bool IsPlacing(string key) => key is SceneKey or PrefabKey;

    public static SceneReading Read(string text) => Read(Encoding.UTF8.GetBytes(text));

    public static SceneReading Read(ReadOnlySpan<byte> utf8)
    {
        utf8 = TextFiles.WithoutByteOrderMark(utf8);
        var found = new Found(utf8);
        var reader = new Utf8JsonReader(utf8, JsonFiles.ReaderOptions);
        try
        {
            if (reader.Read() && reader.TokenType == JsonTokenType.StartObject)
            {
                var scene = new Scene(ReadTop(ref reader, found));

                // Anything after the object is a mistake, and reading on is what finds it.
                reader.Read();
                return new SceneReading(scene, found.Problems);
            }

            found.Problem(reader, $"A scene file is an object with its entities under \"{EntitiesKey}\".");
        }
        catch (JsonException e)
        {
            found.Problems.Add(new SceneProblem((int)(e.LineNumber ?? 0) + 1, JsonFiles.Problem(e)));
        }
        catch (InvalidOperationException)
        {
            // The reader takes an escape for half of a letter that needs two, such as \ud800 alone, and only finds out
            // that the other half is missing when the text is asked for.
            found.Problem(reader, HalfLetter);
        }

        return new SceneReading(null, found.Problems);
    }

    /// <summary>Reads the file's own object, with the reader on its opening brace. Only the entities and <c>$schema</c> belong in it.</summary>
    private static List<SceneEntity> ReadTop(ref Utf8JsonReader reader, Found found)
    {
        List<SceneEntity>? entities = null;
        bool schema = false;
        int opened = found.LineOf(reader);
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            string key = reader.GetString()!;
            int line = found.LineOf(reader);
            reader.Read();
            if (key == EntitiesKey && entities is null)
            {
                entities = ReadEntities(ref reader, null, found);
                continue;
            }

            if (key == SchemaKey && !schema)
            {
                schema = true;
            }
            else
            {
                found.Problems.Add(new SceneProblem(line, key is EntitiesKey or SchemaKey
                    ? $"The file has \"{key}\" twice. Only the first is read."
                    : $"\"{key}\" isn't something a scene has. Its entities go under \"{EntitiesKey}\"."));
            }

            reader.Skip();
        }

        if (entities is null)
        {
            found.Problems.Add(new SceneProblem(opened, $"The file has no \"{EntitiesKey}\", which is where a scene has its entities."));
        }

        return entities ?? [];
    }

    /// <summary>Reads an object of entities by name, with the reader on its first token.</summary>
    /// <param name="parent">The path of the entity they're under, or null at the top.</param>
    private static List<SceneEntity> ReadEntities(ref Utf8JsonReader reader, string? parent, Found found)
    {
        var entities = new List<SceneEntity>();
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            found.Problem(reader, "Entities are written as an object, with each entity under its name.", parent);
            reader.Skip();
            return entities;
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            string name = reader.GetString()!;
            int line = found.LineOf(reader);
            reader.Read();
            string? wrong = name switch
            {
                "" => "An entity needs a name.",
                _ when name.Contains(ScenePath.Separator) => $"The name \"{name}\" has a slash in it, which paths use between names.",
                _ when reader.TokenType != JsonTokenType.StartObject => $"The entity \"{name}\" must be an object of components.",
                _ when !names.Add(name) => $"Two entities here are named \"{name}\". Only the first is read.",
                _ => null,
            };
            if (wrong is not null)
            {
                found.Problems.Add(new SceneProblem(line, wrong, parent));
                reader.Skip();
                continue;
            }

            entities.Add(ReadEntity(ref reader, name, ScenePath.Join(parent ?? string.Empty, name), line, found));
        }

        return entities;
    }

    /// <summary>Reads one entity's object, with the reader on its opening brace.</summary>
    private static SceneEntity ReadEntity(ref Utf8JsonReader reader, string name, string path, int line, Found found)
    {
        var components = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        var lines = new Dictionary<string, int>(StringComparer.Ordinal);
        List<SceneEntity>? children = null;
        string? placed = null;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            string key = reader.GetString()!;
            int keyLine = found.LineOf(reader);
            lines.TryAdd(key, keyLine);
            reader.Read();
            if (key == ChildrenKey && children is null)
            {
                children = ReadEntities(ref reader, path, found);
            }
            else if (IsPlacing(key) && placed is null && reader.TokenType == JsonTokenType.String && !SceneNames.IsPrefab(reader.GetString()!))
            {
                placed = key == PrefabKey ? reader.GetString() + SceneNames.PrefabExtension : reader.GetString();
            }
            else if (!IsOwnKey(key) && !components.ContainsKey(key))
            {
                var value = reader;
                components.Add(key, JsonElement.ParseValue(ref value));
                CheckValue(ref reader, key, name, path, found);
            }
            else
            {
                string example = key == PrefabKey ? "props/torch" : "rooms/hall";
                string extended = key == PrefabKey ? " with no extension" : $", and that's a prefab. Place it with \"{PrefabKey}\" and no extension";
                string wrong = IsPlacing(key) && placed is null
                    ? $"\"{key}\" names the {key} placed here{(reader.TokenType == JsonTokenType.String ? $"{extended}." : $", such as \"{example}\".")}"
                    : IsPlacing(key) && key != SceneNames.WordFor(placed!)
                    ? $"The entity \"{name}\" has both \"{SceneKey}\" and \"{PrefabKey}\", and can only place one. Only the first is read."
                    : $"The entity \"{name}\" has \"{key}\" twice. Only the first is read.";
                found.Problems.Add(new SceneProblem(keyLine, wrong, path));
                reader.Skip();
            }
        }

        return new SceneEntity
        {
            Name = name,
            Path = path,
            Line = line,
            Lines = lines,
            Components = components,
            PlacedScene = placed,
            Children = children ?? [],
        };
    }

    /// <summary>
    /// Goes through a component's value, or one in it, for the mistakes that can be told without knowing the component. The
    /// reader is on its first token, and ends on its last.
    /// </summary>
    private static void CheckValue(ref Utf8JsonReader reader, string component, string entity, string path, Found found)
    {
        if (reader.TokenType == JsonTokenType.String && reader.ValueIsEscaped && !IsText(reader))
        {
            found.Problem(reader, HalfLetter, path);
        }

        if (reader.TokenType is not (JsonTokenType.StartObject or JsonTokenType.StartArray))
        {
            return;
        }

        HashSet<string>? keys = null;
        while (reader.Read() && reader.TokenType is not (JsonTokenType.EndObject or JsonTokenType.EndArray))
        {
            if (reader.TokenType == JsonTokenType.PropertyName)
            {
                string key = reader.GetString()!;
                if (!(keys ??= new HashSet<string>(StringComparer.Ordinal)).Add(key))
                {
                    found.Problem(reader, $"The entity \"{entity}\" has \"{key}\" twice in \"{component}\". Only the last is read.", path);
                }

                reader.Read();
            }

            CheckValue(ref reader, component, entity, path, found);
        }
    }

    /// <summary>Whether the text the reader is on can be read, which one with half a letter in it can't.</summary>
    private static bool IsText(in Utf8JsonReader reader)
    {
        try
        {
            reader.GetString();
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>The problems found so far, and which line of the file each byte is on.</summary>
    private sealed class Found
    {
        private readonly List<long> _lineStarts = [];

        public Found(ReadOnlySpan<byte> utf8)
        {
            foreach (var line in utf8.Split((byte)'\n'))
            {
                _lineStarts.Add(line.Start.Value);
            }
        }

        public List<SceneProblem> Problems { get; } = [];

        /// <summary>The line the reader's token starts on, from 1.</summary>
        public int LineOf(in Utf8JsonReader reader)
        {
            int index = _lineStarts.BinarySearch(reader.TokenStartIndex);
            return index >= 0 ? index + 1 : ~index;
        }

        public void Problem(in Utf8JsonReader reader, string message, string? entity = null) => Problems.Add(new SceneProblem(LineOf(reader), message, entity));
    }
}
