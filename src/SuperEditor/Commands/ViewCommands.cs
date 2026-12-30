using System.Globalization;
using System.Numerics;
using SuperEditor.SceneView;

namespace SuperEditor.Commands;

/// <summary>
/// The commands that change what an open editor shows: what's selected and where the camera is. They change no file, so
/// they stay out of the history, and without a window they're refused.
/// </summary>
internal static class ViewCommands
{
    public static CommandResult Select(CommandCall call)
    {
        var (scene, entities) = Entities(call);
        View(call).Select(scene, entities);
        return new CommandResult(true, $"Selected {scene}: {Wording.Sorted(entities)}.");
    }

    public static CommandResult Frame(CommandCall call)
    {
        var (scene, entities) = Entities(call);
        return View(call).Frame(scene, entities)
            ? new CommandResult(true, $"The camera looks at {scene}: {Wording.Sorted(entities)}.")
            : throw new CommandRefused($"{scene}: {Wording.Sorted(entities)} has no place in the world, and nothing under it has, so there's nothing to look at.");
    }

    public static CommandResult LookFrom(CommandCall call)
    {
        string name = call.Arguments.Next();
        call.Arguments.End();
        var view = CameraViews.Named(name) ?? throw new CommandRefused($"There's no view {name}. The views are {string.Join(", ", CameraViews.Names)}.");
        View(call).LookFrom(view);
        return new CommandResult(true, view == CameraView.Perspective ? "The camera sees with perspective." : $"The camera looks from the {name}.");
    }

    public static CommandResult Place(CommandCall call)
    {
        string from = call.Arguments.Next();
        string to = call.Arguments.Next();
        call.Arguments.End();
        var (position, target) = Sight(from, to);
        View(call).Place(position, target);
        return new CommandResult(true, $"The camera is at {from} and looks at {to}.");
    }

    /// <summary>Where a camera is put and the point it looks at, as a command writes them.</summary>
    internal static (Vector3 Position, Vector3 Target) Sight(string from, string to)
    {
        var (position, target) = (Point(from), Point(to));
        return position != target
            ? (position, target)
            : throw new CommandRefused("The camera can't look at the point it's at. The second point is what it looks at.");
    }

    /// <summary>The scene and the entities that are named, all of which have to be there.</summary>
    private static (string Scene, IReadOnlyList<string> Entities) Entities(CommandCall call)
    {
        var tree = SceneTree.Next(call);
        var entities = call.Arguments.NextNames();
        call.Arguments.End();
        foreach (string entity in entities)
        {
            tree.Reach(entity);
        }

        return (tree.Name, entities);
    }

    private static IEditorView View(CommandCall call) =>
        call.View ?? throw new CommandRefused("There's no window here to show that in. Run it in an open editor, such as in its command palette.");

    /// <summary>A point as it's written in one word, such as <c>0,6,8</c>.</summary>
    private static Vector3 Point(string text)
    {
        string[] parts = text.TrimStart('[').TrimEnd(']').Split(',');
        var point = Vector3.Zero;
        for (int axis = 0; axis < 3; axis++)
        {
            if (parts.Length != 3 || !float.TryParse(parts[axis], NumberStyles.Float, CultureInfo.InvariantCulture, out float number) || !float.IsFinite(number))
            {
                throw new CommandRefused($"{text} isn't a point. One is written as x, y and z with commas and no spaces, such as 0,6,8.");
            }

            point[axis] = number;
        }

        return point;
    }
}
