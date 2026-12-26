using System.Numerics;
using System.Text.Json;
using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Forms;
using SuperEditor.Records;
using SuperEditor.Scenes;

namespace SuperEditor.Live;

/// <summary>
/// The selected entity of the running game, for the form that edits its components, and what sends the edits to the game.
/// They're none of the editor's own commands, as they change no file: they're gone when the game ends, and there's
/// nothing for undo to take back. The game answers later, and only then does its form show the new value or why there's none.
/// Only the place of an entity that the open scene's file has goes the way it does when it's dragged, by <see cref="LiveMoves"/>,
/// and is saved.
/// </summary>
/// <param name="moves">What saves a place. Without it, that's only changed in the game too.</param>
public sealed class LiveEdits(LiveView live, LiveMoves? moves = null) : IFormSubject, ICommandRunner
{
    /// <summary>The schemas by their text, so that the fields of a component stay the same ones while its values change.</summary>
    private readonly Dictionary<string, FieldSchema> _schemas = new(StringComparer.Ordinal);

    /// <summary>The command that puts back what the value had before the last one that wasn't in another's place, or null before any.</summary>
    private string? _back;

    /// <summary>Whether the scene view shows what's tried from here.</summary>
    private bool _tries;

    /// <summary>The value the game refused last, or null when it has taken one since.</summary>
    private Refusal? _refused;

    public object? Shown => live.Showing ? live.Entity?.Id : null;

    public IEnumerable<(string Path, string Text, string? Fix)> Problems =>
        _refused is { } refused && refused.Entity.Equals(Shown) ? [(refused.Path, refused.Why, null)] : [];

    public CommandResult? Last { get; private set; }

    public int Revision { get; private set; }

    /// <summary>
    /// A component as a field with what's in it. The game says no more of its fields than their values, so what each
    /// can be is told from those: a number stays one, and which numbers will do is for the game to say.
    /// </summary>
    public FormField Field(string component, JsonElement value)
    {
        string text = SchemaOf(value);
        if (!_schemas.TryGetValue(text, out var schema))
        {
            _schemas[text] = schema = FieldSchema.Read(text);
        }

        return new FormField(component, component, schema, value, Required: true);
    }

    /// <summary>Whether the entity still has the component. A part of a value, such as one number of a position, has no name the game knows.</summary>
    public bool Holds(object shown, string path) => Find(shown)?.Components.ContainsKey(path.Split('.')[0]) == true;

    public JsonElement? Value(object shown, string path)
    {
        string[] names = path.Split('.');
        if (Find(shown) is not { } entity || !entity.Components.TryGetValue(names[0], out string? component))
        {
            return null;
        }

        var value = JsonFiles.Parse(component);
        foreach (string name in names.Skip(1))
        {
            if (value.ValueKind != JsonValueKind.Object || !value.TryGetProperty(name, out value))
            {
                return null;
            }
        }

        return value;
    }

    /// <summary>What sets a value, such as <c>#3.0 health.amount 5</c>. No value can be taken out, as a running game has one for every field.</summary>
    public string Command(object shown, string path, string? json) => $"{shown} {path} {json}";

    /// <summary>Sends a value to the game. That it was sent is all there's to say yet.</summary>
    public CommandResult Run(string command)
    {
        _back = command.Split(' ', 3) is [var entity, var path, _] && Value(entity, path) is { } now ? Command(entity, path, now.GetRawText()) : null;
        return Saved(command) is var (id, change) ? Noted(moves!.Set(id, change)) : Sent(command);
    }

    /// <summary>The game has no history, so this sends another value, or for null the one there was.</summary>
    public CommandResult Instead(string? command) =>
        (command ?? _back) is not { } next ? new CommandResult(true, "")
        : Saved(next) is not var (id, change) ? Sent(next)
        : Noted(command is null ? moves!.TakeBack(id, change) : moves!.Set(id, change, instead: true));

    /// <summary>A game keeps nothing of what's tried, so it gets every step of a drag.</summary>
    public bool TakesEachStep => true;

    /// <summary>A place that's saved is only written where the drag ends, as any other in a file.</summary>
    public bool TakesEachStepOf(object shown, string path) => !IsSaved((string)shown, path);

    /// <summary>Has the scene view show a place that's saved while it's dragged.</summary>
    public void Try(object shown, string path, string? json)
    {
        if (json is not null)
        {
            _tries = Saved(Command(shown, path, json)) is var (id, change) && live.Scene.Try(id, change);
        }
        else if (_tries)
        {
            _tries = false;
            live.Scene.StopTrying();
        }
    }

    /// <summary>Whether a value is part of a place that the open scene's file has.</summary>
    private bool IsSaved(string id, string path) =>
        path.StartsWith(LiveWorld.Transform + ".", StringComparison.Ordinal) && moves?.PlaceOf(id) is { Saved: true };

    /// <summary>The place that a command sets, when that's one the file has, and else null.</summary>
    private (string Id, TransformChange Change)? Saved(string command)
    {
        if (command.Split(' ', 3) is not [var id, var path, var json] || !IsSaved(id, path) || !JsonValues.IsValue(json))
        {
            return null;
        }

        string name = path[(LiveWorld.Transform.Length + 1)..];
        var transform = JsonFiles.Parse(JsonValues.Object([(name, json)]));
        return SceneTransform.Order.Contains(name)
            && (SceneTransform.Vector(transform, name) ?? (name == SceneTransform.Scale && SceneTransform.Number(SceneTransform.Written(transform, name)) is { } all ? new Vector3(all) : null)) is { } value
                ? (id, TransformChange.Of(name, value))
                : null;
    }

    private CommandResult Sent(string command)
    {
        moves?.Forget();
        return Noted(Send(command));
    }

    private CommandResult Noted(CommandResult result)
    {
        // What was just sent goes on showing until the game has it.
        _tries = false;
        Revision++;
        return Last = result;
    }

    private CommandResult Send(string command)
    {
        if (command.Split(' ', 3) is not [var entity, var path, var json] || !JsonValues.IsValue(json))
        {
            return new CommandResult(false, "That isn't a value.");
        }

        if (!live.Game.Linked)
        {
            return new CommandResult(false, "The game isn't running any more.");
        }

        string[] names = path.Split('.');
        string fields = names.Skip(1).Reverse().Aggregate(json, (inside, name) => $"{{{JsonValues.Text(name)}:{inside}}}");
        _refused = null;
        live.Game.Set(entity, names[0], fields, why => _refused = why is null ? null : new Refusal(entity, path, why));
        return new CommandResult(true, "");
    }

    private LiveEntity? Find(object shown) => live.Game.World.Entities.GetValueOrDefault((string)shown);

    /// <summary>What a value can be changed to, going by what it is. One that says nothing, such as null, can't be edited.</summary>
    private static string SchemaOf(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Number => """{"type":"number"}""",
        JsonValueKind.True or JsonValueKind.False => """{"type":"boolean"}""",
        JsonValueKind.String when !IsStandIn(value.GetString()!) => """{"type":"string"}""",
        JsonValueKind.Array => ListSchema([.. value.EnumerateArray()]),
        JsonValueKind.Object => ObjectSchema([.. value.EnumerateObject()]),
        _ => "{}",
    };

    private static string ObjectSchema(IReadOnlyList<JsonProperty> fields) =>
        $$"""{"type":"object","properties":{{{string.Join(',', fields.Select(field => $"{JsonValues.Text(field.Name)}:{SchemaOf(field.Value)}"))}}},"required":[{{string.Join(',', fields.Select(field => JsonValues.Text(field.Name)))}}]}""";

    /// <summary>Two to four numbers are taken for ones that belong together, such as a position or a color. A list of several kinds of things can't be edited.</summary>
    private static string ListSchema(IReadOnlyList<JsonElement> items)
    {
        string[] kinds = [.. items.Select(SchemaOf).Distinct()];
        string size = kinds is ["""{"type":"number"}"""] && items.Count is >= 2 and <= 4 ? $",\"minItems\":{items.Count},\"maxItems\":{items.Count}" : "";
        return kinds is [var kind] ? $$"""{"type":"array","items":{{kind}}{{size}}}""" : "{}";
    }

    /// <summary>Whether a text stands for something the game can't write out, such as <c>&lt;Inventory&gt;</c>.</summary>
    private static bool IsStandIn(string text) => text is ['<', .., '>'];

    private sealed record Refusal(string Entity, string Path, string Why);
}
