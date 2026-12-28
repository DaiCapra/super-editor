using System.Globalization;
using System.Numerics;
using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Live;

/// <summary>
/// Reads the transforms that a running game tells of. There can be thousands on every tick, and all are written the same
/// way, so that way is read straight from the text, which takes a small part of the time that reading any JSON does.
/// </summary>
internal static class LinkTransform
{
    /// <summary>The numbers of a transform. Whatever isn't written as the link does is read as a scene file is.</summary>
    public static TransformValues Read(string json) => Quick(json) ?? SceneTransform.Values(JsonFiles.Parse(json));

    /// <summary>
    /// The numbers of a transform, given those of the last one and its text. Most things that move don't turn or grow on
    /// every tick, and then only the position is read.
    /// </summary>
    public static TransformValues Read(string json, string? lastJson, TransformValues? last)
    {
        const string start = "{\"position\":";
        ReadOnlySpan<char> left = json;
        if (last is { } known && Skip(ref left, start) && Vector(ref left, out var position)
            && lastJson!.StartsWith(start, StringComparison.Ordinal) && lastJson.IndexOf(']') is > 0 and var end && left.SequenceEqual(lastJson.AsSpan(end + 1)))
        {
            return known with { Position = position };
        }

        return Read(json);
    }

    /// <summary>One such as <c>{"position":[1,2,3],"rotation":[0,90,0],"scale":2}</c>, or null when it's written any other way.</summary>
    private static TransformValues? Quick(ReadOnlySpan<char> left)
    {
        if (!Skip(ref left, "{\"position\":") || !Vector(ref left, out var position)
            || !Skip(ref left, ",\"rotation\":") || !Vector(ref left, out var rotation)
            || !Skip(ref left, ",\"scale\":"))
        {
            return null;
        }

        if (!left.StartsWith("["))
        {
            return Number(ref left, '}', out float all) && left.IsEmpty ? new TransformValues(position, rotation, new Vector3(all)) : null;
        }

        return Vector(ref left, out var scale) && left is "}" ? new TransformValues(position, rotation, scale) : null;
    }

    private static bool Skip(ref ReadOnlySpan<char> left, string expected)
    {
        if (!left.StartsWith(expected))
        {
            return false;
        }

        left = left[expected.Length..];
        return true;
    }

    private static bool Vector(ref ReadOnlySpan<char> left, out Vector3 value)
    {
        value = default;
        return Skip(ref left, "[") && Number(ref left, ',', out value.X) && Number(ref left, ',', out value.Y) && Number(ref left, ']', out value.Z);
    }

    /// <summary>The number up to this letter, which is taken off as well. One that's written as a text, as those that are none are, isn't one.</summary>
    private static bool Number(ref ReadOnlySpan<char> left, char end, out float value)
    {
        value = 0f;
        int at = left.IndexOf(end);
        if (at < 0 || !float.TryParse(left[..at], NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out value) || !float.IsFinite(value))
        {
            return false;
        }

        left = left[(at + 1)..];
        return true;
    }
}
