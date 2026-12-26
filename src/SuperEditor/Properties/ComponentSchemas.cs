using System.Text.Json;
using SuperEditor.Records;
using SuperEditor.Scenes;

namespace SuperEditor.Properties;

/// <summary>What a component can have in it.</summary>
/// <param name="Fields">The object of its fields.</param>
/// <param name="IsShort">Whether the value of its one main field can stand for the whole component, as in <c>"model": "models/door.glb"</c>.</param>
internal sealed record ComponentSchema(FieldSchema Fields, bool IsShort)
{
    /// <summary>Whether a form can show this value as fields. Nothing but the main field's value is written without an object round it.</summary>
    public bool Fits(JsonElement written) =>
        written.ValueKind == JsonValueKind.Object || Fields.Names.Contains(SceneComponent.ValueField);
}

/// <summary>
/// The components a scene can have, from the schema the game writes for its scenes: the engine's own and the game's. It's
/// read again when its file changes.
/// </summary>
internal sealed class ComponentSchemas(RecordFolder? folder)
{
    /// <summary>What the schema's file is called after, as a catalog's is.</summary>
    private const string Catalog = "scenes";

    /// <summary>How deep to look for a component's fields, as a schema whose ways lead back to itself has no end.</summary>
    private const int Deepest = 4;

    /// <summary>The components as they are over what a placed scene gives, by that. So a field's schema stays the same object between two frames.</summary>
    private readonly Dictionary<(string Component, string Given), FieldSchema> _over = [];

    private Dictionary<string, ComponentSchema> _all = new(StringComparer.Ordinal);
    private SchemaFile? _read;

    /// <summary>The schema's file, by its path from the project's folder.</summary>
    public string File => _read?.File ?? "";

    /// <summary>Rises each time there are other components, or another reason why there are none.</summary>
    public int Revision { get; private set; }

    /// <summary>Why the components aren't known, or null when they are or there's no project to know them from.</summary>
    public string? Problem { get; private set; }

    /// <summary>The name of every component, in alphabetical order.</summary>
    public IReadOnlyList<string> Names { get; private set; } = [];

    /// <summary>What a component can have in it, or null when that isn't known. It goes by the last name in its path.</summary>
    public ComponentSchema? Of(string component) => _all.GetValueOrDefault(ScenePath.NameOf(component));

    /// <summary>A component's fields when it's written over one with these values.</summary>
    public FieldSchema Over(string component, ComponentSchema schema, JsonElement given)
    {
        var key = (ScenePath.NameOf(component), given.GetRawText());
        if (!_over.TryGetValue(key, out var over))
        {
            _over[key] = over = schema.Fields.Over(given);
        }

        return over;
    }

    /// <summary>Reads the schema when its file is another one than it was.</summary>
    public void Refresh()
    {
        // One that something else had open is tried again. One that isn't there shows by its stamp when it comes.
        var read = folder?.Schema(Catalog, retry: _read is { Problem: not (null or FileNotFoundException or DirectoryNotFoundException) });
        if (read is null || (read.Schema == _read?.Schema && read.Problem?.Message == _read?.Problem?.Message))
        {
            return;
        }

        _read = read;
        _over.Clear();
        _all = new(StringComparer.Ordinal);
        foreach (var (name, schema) in read.Schema?.Definitions("components") ?? [])
        {
            if (FieldsOf(schema) is { } fields)
            {
                _all[name] = new ComponentSchema(fields, IsShort: schema.Ways.Count > 0);
            }
        }

        Names = [.. _all.Keys.Order(StringComparer.OrdinalIgnoreCase)];
        Problem = read.Problem switch
        {
            null => null,
            FileNotFoundException or DirectoryNotFoundException => $"What components can have isn't known yet, as there's no {read.File}. Run the game from its source once, which writes it.",
            { Message: var why } => $"{read.File} can't be read, so what components can have isn't known. {why}",
        };
        Revision++;
    }

    /// <summary>The way a component is written as an object, or null when it has none, or one with any keys.</summary>
    private static FieldSchema? FieldsOf(FieldSchema schema, int deep = Deepest) =>
        schema.IsOnly("object") ? (schema.Entries is null ? schema : null)
        : deep == 0 ? null
        : schema.Ways.Select(way => FieldsOf(way, deep - 1)).FirstOrDefault(fields => fields is not null);
}
