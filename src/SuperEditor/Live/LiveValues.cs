using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using SuperEditor.Files;
using SuperEditor.Forms;
using SuperEditor.Records;
using SuperEditor.Scenes;

namespace SuperEditor.Live;

/// <summary>
/// What the running game has now for the fields of the open scene's selected entity, to show beside what the file has.
/// </summary>
public sealed class LiveValues(LiveView live, SceneSession session)
{
    private readonly LivePlaces _places = new(live, session);

    /// <summary>How near one turn has to be to another to be the same, as the game turns degrees into something else and back.</summary>
    private const float SameTurn = 0.99999f;

    /// <summary>The components of each entity that was asked for, so that one is only read again when it changed.</summary>
    private readonly ConditionalWeakTable<LiveEntity, LiveComponents> _read = [];

    /// <summary>What the game has for a field of the selected entity, when that isn't what the field shows and can be said on a line, or else null.</summary>
    public InGameValue? Now(FormField field) => session.Selection.Count == 1 ? Now(session.Selected!, field) : null;

    /// <summary>The same for a field of any entity.</summary>
    /// <param name="key">The open scene's key of the entity, or of one inside a scene that it places.</param>
    public InGameValue? Now(string key, FormField field)
    {
        // Another entity goes by its id in the game, which says nothing beside a path.
        // What a value is dragged to is in the game a moment later, and that's no difference.
        if (field is { Part: not null } or { Target: not null } or { Mixed: true } or { Schema.Kind: "entity" } || field.Value is not { } saved
            || !live.Game.Linked || session.Tries)
        {
            return null;
        }

        int dot = field.Path.IndexOf('.', field.Path.LastIndexOf(ScenePath.Separator) + 1);
        if (dot < 0 || Of(key, field.Path[..dot]) is not var (id, value))
        {
            return null;
        }

        string[] names = field.Path[(dot + 1)..].Split('.');
        foreach (string name in names)
        {
            if (value.ValueKind != JsonValueKind.Object || !value.TryGetProperty(name, out value))
            {
                return null;
            }
        }

        if (saved.ValueKind == JsonValueKind.Array && value.ValueKind == JsonValueKind.Number)
        {
            // A scale that's the same along each axis is one number in the game.
            value = JsonFiles.Parse(JsonValues.List([.. Enumerable.Repeat(value.GetRawText(), saved.GetArrayLength())]));
        }

        return IsSameKind(saved, value) && Said(saved) is { } was && Said(value) is { } now
            && !string.Equals(now, was, StringComparison.OrdinalIgnoreCase) && !(names is [SceneTransform.Rotation] && IsSameTurn(saved, value))
            ? new InGameValue(now, Kept(id, ScenePath.NameOf(field.Path[..dot]), names, field.Schema, value)) : null;
    }

    /// <summary>
    /// What the file would have for a value of the game, or null when the field doesn't take it. A place is only
    /// one for the file when the entity is where the file has it, as it means nothing under another parent.
    /// </summary>
    private string? Kept(string id, string component, string[] names, FieldSchema schema, JsonElement value)
    {
        if (component != SceneTransform.Component)
        {
            return Written(schema, value);
        }

        return _places.Of(id) is { Saved: true } && Written(schema, value) is { } json
            ? names is [SceneTransform.Scale] && JsonFiles.Parse(json).EnumerateArray().Select(axis => axis.GetRawText()).Distinct().ToList() is [var all] ? all : json
            : null;
    }

    /// <summary>A value as a file has it, or null when that's nothing the field can be.</summary>
    private static string? Written(FieldSchema schema, JsonElement value)
    {
        if (schema.Choices is { Count: > 0 } choices)
        {
            return choices.Where(choice => string.Equals(choice.ToString(), value.ToString(), StringComparison.OrdinalIgnoreCase)).Select(choice => choice.GetRawText()).FirstOrDefault();
        }

        if (schema.Ways.Count > 0)
        {
            return schema.Ways.Select(way => Written(way, value)).FirstOrDefault(json => json is not null);
        }

        switch (value.ValueKind)
        {
            case JsonValueKind.Null:
                return schema.AllowsNull ? "null" : null;
            case JsonValueKind.True or JsonValueKind.False:
                return schema.IsOnly("boolean") ? value.GetRawText() : null;
            case JsonValueKind.String:
                return schema.IsOnly("string") ? JsonValues.Text(value.GetString()!) : null;
            case JsonValueKind.Number:
                bool whole = schema.IsOnly("integer");
                double number = whole ? value.GetDouble() : Short(value.GetDouble());
                return schema.IsOnly("integer", "number") && NumberEditor.Kept(number, schema) == number && (!whole || number == Math.Truncate(number))
                    ? whole ? value.GetRawText() : number.ToString(CultureInfo.InvariantCulture) : null;
            case JsonValueKind.Array when schema.Items is { } items && value.GetArrayLength() >= schema.MinItems && value.GetArrayLength() <= (schema.MaxItems ?? int.MaxValue):
                string?[] each = [.. value.EnumerateArray().Select(item => Written(items, item))];
                return each.Contains(null) ? null : JsonValues.List(each!);
            default:
                return null;
        }
    }

    /// <summary>A number without the digits that are only there because the game counts in floats, such as those of 5.1260004.</summary>
    private static double Short(double number) =>
        Math.Abs(number) < 1e-6 ? 0d : double.Parse(number.ToString("G6", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

    /// <summary>
    /// A component of an entity in the game, or of one inside the scene it places, such as <c>flame/pointLight</c>, with the id of
    /// what has it there.
    /// </summary>
    private (string Id, JsonElement Value)? Of(string key, string component)
    {
        string owner = WholeScene.OwnerOf(key);
        var ids = ScenePath.ParentOf(component) is { } inside ? live.Origins.IdsInside(owner, inside) : live.Origins.IdsOf(owner);
        string? id = live.Selected is { } selected && ids.Contains(selected) ? selected : ids.FirstOrDefault();
        return id is not null && live.Game.World.Entities.TryGetValue(id, out var entity)
            && _read.GetValue(entity, found => new LiveComponents(found)).TryGetValue(ScenePath.NameOf(component), out var value) ? (id, value) : null;
    }

    /// <summary>A value in a few words. It's null for one with more in it, whose parts have fields of their own, and for one the game can't write.</summary>
    internal static string? Said(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Number => Number(value),
        JsonValueKind.True => "on",
        JsonValueKind.False => "off",
        JsonValueKind.Null => FieldLook.None,
        JsonValueKind.String when value.GetString()! is var text => text.Length == 0 ? FieldLook.None : text.StartsWith('<') ? null : text,
        JsonValueKind.Array when value.GetArrayLength() is > 0 and <= 4 && value.EnumerateArray().All(item => item.ValueKind == JsonValueKind.Number) =>
            string.Join(", ", value.EnumerateArray().Select(Number)),
        _ => null,
    };

    /// <summary>Whether two values are written alike. A colour can be a text in a file and numbers in the game, and nobody can tell those apart by reading them.</summary>
    private static bool IsSameKind(JsonElement saved, JsonElement now) =>
        saved.ValueKind == now.ValueKind || saved.ValueKind == JsonValueKind.Null || (IsYesOrNo(saved) && IsYesOrNo(now));

    private static bool IsYesOrNo(JsonElement value) => value.ValueKind is JsonValueKind.True or JsonValueKind.False;

    /// <summary>A number with no more after the point than matters. Adding zero takes the sign off a zero.</summary>
    private static string Number(JsonElement value) =>
        value.GetDouble() is var number ? (Math.Round(number, Math.Abs(number) < 1d ? 3 : 2) + 0d).ToString(CultureInfo.InvariantCulture) : "";

    private static bool IsSameTurn(JsonElement saved, JsonElement now) =>
        MathF.Abs(Quaternion.Dot(Turn(saved), Turn(now))) > SameTurn;

    private static Quaternion Turn(JsonElement degrees) =>
        SceneTransform.Of(TransformValues.Unchanged with { Rotation = SceneTransform.Vector(JsonFiles.Parse(JsonValues.Object([(SceneTransform.Rotation, degrees.GetRawText())])), SceneTransform.Rotation) ?? Vector3.Zero }).Rotation;
}
