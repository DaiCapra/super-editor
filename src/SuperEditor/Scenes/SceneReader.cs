using System.Text;
using System.Text.Json;
using SuperEditor.Files;

namespace SuperEditor.Scenes;

/// <summary>Something wrong in a scene file, and the line it's on, from 1.</summary>
public sealed record SceneProblem(int Line, string Message);

/// <summary>
/// What reading a scene file gave: the scene, or null when the file isn't JSON a scene can be read from, and everything
/// that was wrong with it. A scene with problems is still a scene: the parts that were wrong are left out.
/// </summary>
public sealed record SceneReading(Scene? Scene, IReadOnlyList<SceneProblem> Problems);

/// <summary>
/// Reads a scene file: JSON, with comments and trailing commas, whose <c>entities</c> are keyed by name. In an entity,
/// <c>children</c> holds more entities, <c>scene</c> names a scene placed there, and every other key is a component.
/// </summary>
public static class SceneReader
{
    internal const string EntitiesKey = "entities";
    internal const string ChildrenKey = "children";
    internal const string SceneKey = "scene";

    public static SceneReading Read(string text) => Read(Encoding.UTF8.GetBytes(text));

    public static SceneReading Read(ReadOnlySpan<byte> utf8)
    {
        utf8 = TextFiles.WithoutByteOrderMark(utf8);
        var found = new Found(utf8);
        var reader = new Utf8JsonReader(utf8, JsonFiles.ReaderOptions);
        try
        {
            if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
            {
                found.Problem(reader, $"A scene file is an object with its entities under \"{EntitiesKey}\".");
                return new SceneReading(null, found.Problems);
            }

            var scene = new Scene(ReadTop(ref reader, found));

            // Anything after the object is a mistake, and reading on is what finds it.
            reader.Read();
            return new SceneReading(scene, found.Problems);
        }
        catch (JsonException e)
        {
            found.Problems.Add(new SceneProblem((int)(e.LineNumber ?? 0) + 1, JsonFiles.Problem(e)));
            return new SceneReading(null, found.Problems);
        }
        catch (InvalidOperationException)
        {
            // The reader takes an escape for half of a letter that needs two, such as \ud800 alone, and only finds out
            // that the other half is missing when the text is asked for.
            found.Problem(reader, "A name or a text here has a \\u escape for half a letter, with the other half missing.");
            return new SceneReading(null, found.Problems);
        }
    }

    /// <summary>Reads the file's own object. Keys other than the entities, such as <c>$schema</c>, are passed over.</summary>
    private static List<SceneEntity> ReadTop(ref Utf8JsonReader reader, Found found)
    {
        List<SceneEntity>? entities = null;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            bool isEntities = reader.ValueTextEquals(EntitiesKey);
            int line = found.LineOf(reader);
            reader.Read();
            if (!isEntities)
            {
                reader.Skip();
            }
            else if (entities is not null)
            {
                found.Problems.Add(new SceneProblem(line, $"The file has \"{EntitiesKey}\" twice. Only the first is read."));
                reader.Skip();
            }
            else
            {
                entities = ReadEntities(ref reader, string.Empty, found);
            }
        }

        return entities ?? [];
    }

    /// <summary>Reads an object of entities by name, with the reader on its first token.</summary>
    private static List<SceneEntity> ReadEntities(ref Utf8JsonReader reader, string parent, Found found)
    {
        var entities = new List<SceneEntity>();
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            found.Problem(reader, "Entities are written as an object, with each entity under its name.");
            reader.Skip();
            return entities;
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            string name = reader.GetString()!;
            int line = found.LineOf(reader);
            reader.Read();
            string? wrong = NameProblem(name)
                ?? (reader.TokenType != JsonTokenType.StartObject ? $"The entity \"{name}\" must be an object of components." : null)
                ?? (names.Add(name) ? null : $"Two entities here are named \"{name}\". Only the first is read.");
            if (wrong is not null)
            {
                found.Problems.Add(new SceneProblem(line, wrong));
                reader.Skip();
                continue;
            }

            entities.Add(ReadEntity(ref reader, name, ScenePath.Join(parent, name), line, found));
        }

        return entities;
    }

    /// <summary>Reads one entity's object, with the reader on its opening brace.</summary>
    private static SceneEntity ReadEntity(ref Utf8JsonReader reader, string name, string path, int line, Found found)
    {
        var components = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        List<SceneEntity>? children = null;
        string? placed = null;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            string key = reader.GetString()!;
            int keyLine = found.LineOf(reader);
            reader.Read();
            if (key == ChildrenKey && children is null)
            {
                children = ReadEntities(ref reader, path, found);
            }
            else if (key == SceneKey && placed is null && reader.TokenType == JsonTokenType.String)
            {
                placed = reader.GetString();
            }
            else if (key == SceneKey && placed is null)
            {
                found.Problems.Add(new SceneProblem(keyLine, $"\"{SceneKey}\" names the scene placed here, such as \"props/torch\"."));
                reader.Skip();
            }
            else if (key is ChildrenKey or SceneKey || !components.TryAdd(key, JsonElement.ParseValue(ref reader)))
            {
                found.Problems.Add(new SceneProblem(keyLine, $"The entity \"{name}\" has \"{key}\" twice. Only the first is read."));
                reader.Skip();
            }
        }

        return new SceneEntity
        {
            Name = name,
            Path = path,
            Line = line,
            Components = components,
            PlacedScene = placed,
            Children = children ?? [],
        };
    }

    /// <summary>What's wrong with a name, or null for one an entity can have. A slash would make its path mean another entity.</summary>
    private static string? NameProblem(string name)
    {
        if (name.Length == 0)
        {
            return "An entity needs a name.";
        }

        return name.Contains(ScenePath.Separator) ? $"The name \"{name}\" has a slash in it, which paths use between names." : null;
    }

    /// <summary>The problems found so far, and which line of the file each byte is on.</summary>
    private sealed class Found
    {
        private readonly List<long> _lineStarts = [0];

        public Found(ReadOnlySpan<byte> utf8)
        {
            for (int i = 0; i < utf8.Length; i++)
            {
                if (utf8[i] == (byte)'\n')
                {
                    _lineStarts.Add(i + 1);
                }
            }
        }

        public List<SceneProblem> Problems { get; } = [];

        /// <summary>The line the reader's token starts on, from 1.</summary>
        public int LineOf(in Utf8JsonReader reader)
        {
            int index = _lineStarts.BinarySearch(reader.TokenStartIndex);
            return index >= 0 ? index + 1 : ~index;
        }

        public void Problem(in Utf8JsonReader reader, string message) => Problems.Add(new SceneProblem(LineOf(reader), message));
    }
}
