using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using SuperEditor.Files;
using SuperEditor.Forms;
using SuperEditor.Scenes;

namespace SuperEditor.Live;

/// <summary>
/// What the running game has now for the fields of the open scene's selected entity, to show beside what the file has.
/// </summary>
public sealed class LiveValues(LiveView live, SceneSession session)
{
    /// <summary>How near one turn has to be to another to be the same, as the game turns degrees into something else and back.</summary>
    private const float SameTurn = 0.99999f;

    /// <summary>The components of each entity that was asked for, so that one is only read again when it changed.</summary>
    private readonly ConditionalWeakTable<LiveEntity, LiveComponents> _read = [];

    /// <summary>What the game has for a field, when that isn't what the field shows and can be said on a line, or else null.</summary>
    public string? Now(FormField field)
    {
        // Another entity goes by its id in the game, which says nothing beside a path.
        // What a place is dragged to is in the game a moment later, and that's no difference.
        if (field is { Part: not null } or { Target: not null } or { Mixed: true } or { Schema.Kind: "entity" } || field.Value is not { } saved
            || !live.Game.Linked || session.Selection.Count != 1 || session.Tried is not null)
        {
            return null;
        }

        int dot = field.Path.IndexOf('.', field.Path.LastIndexOf(ScenePath.Separator) + 1);
        if (dot < 0 || Of(field.Path[..dot]) is not { } value)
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
            && !string.Equals(now, was, StringComparison.OrdinalIgnoreCase) && !(names is [SceneTransform.Rotation] && IsSameTurn(saved, value)) ? now : null;
    }

    /// <summary>A component of the selected entity in the game, or of one inside the scene it places, such as <c>flame/pointLight</c>.</summary>
    private JsonElement? Of(string component)
    {
        string owner = WholeScene.OwnerOf(session.Selected!);
        var ids = ScenePath.ParentOf(component) is { } inside ? live.Origins.IdsInside(owner, inside) : live.Origins.IdsOf(owner);
        string? id = live.Selected is { } selected && ids.Contains(selected) ? selected : ids.FirstOrDefault();
        return id is not null && live.Game.World.Entities.TryGetValue(id, out var entity)
            && _read.GetValue(entity, found => new LiveComponents(found)).TryGetValue(ScenePath.NameOf(component), out var value) ? value : null;
    }

    /// <summary>A value in a few words. It's null for one with more in it, whose parts have fields of their own, and for one the game can't write.</summary>
    private static string? Said(JsonElement value) => value.ValueKind switch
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
