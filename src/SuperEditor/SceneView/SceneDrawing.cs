using Rendition;
using SuperEditor.Remembering;

namespace SuperEditor.SceneView;

/// <summary>A way the scene view draws what's in the scene.</summary>
public enum DrawMode
{
    /// <summary>Solid and lit by the editor's sun and sky, with the shadows and shading the settings have on.</summary>
    Shaded,

    /// <summary>Only the edges of every triangle of things, in their own colours, so what's behind one shows through it.</summary>
    Wireframe,

    /// <summary>As <see cref="Shaded"/>, with the edges of the box round each thing drawn over it.</summary>
    ShadedWireframe,

    /// <summary>Solid in each thing's own colours and pictures, with no light, shadows or shading.</summary>
    Unlit,
}

/// <summary>How the scene view drew and which handle it had, kept between runs.</summary>
public sealed class KeptDrawing
{
    /// <summary>The mode by its name, such as <c>shaded-wireframe</c>, so a mode added later moves none.</summary>
    public string Mode { get; set; } = SceneDrawing.NameOf(DrawMode.Shaded);

    /// <summary>The handle that was picked, by its name, such as <c>rotate</c>.</summary>
    public string Tool { get; set; } = SceneDrawing.NameOf(HandleTool.Move);
}

/// <summary>
/// How the scene view draws just now and which handle it has, which its toolbar changes and the game inside it follows.
/// It's the same object for as long as the editor runs. The next run starts with the mode and the handle this one left.
/// </summary>
/// <param name="kept">How it drew before. Without it, it starts shaded and nothing is kept.</param>
public sealed class SceneDrawing(Remembered<KeptDrawing>? kept = null)
{
    private readonly Remembered<KeptDrawing> _kept = kept ?? new Remembered<KeptDrawing>();

    /// <summary>The mode it draws in. It's shaded when no mode has the name that was kept.</summary>
    public DrawMode Mode
    {
        get => Named(_kept.Value.Mode) ?? DrawMode.Shaded;
        set
        {
            if (Mode != value)
            {
                _kept.Change(drawing => drawing.Mode = NameOf(value));
            }
        }
    }

    /// <summary>Which handle the selected entity has. It's the one that moves it when none has the name that was kept.</summary>
    public HandleTool Tool
    {
        get => ToolNamed(_kept.Value.Tool) ?? HandleTool.Move;
        set
        {
            if (Tool != value)
            {
                _kept.Change(drawing => drawing.Tool = NameOf(value));
            }
        }
    }

    /// <summary>Whether things are lit in this mode, so that shadows and shading show.</summary>
    public static bool IsLit(DrawMode mode) => mode is DrawMode.Shaded or DrawMode.ShadedWireframe;

    /// <summary>Which of Super's own views of a frame the mode is, which is none for the lit ones.</summary>
    public static DebugView ViewOf(DrawMode mode) => mode switch
    {
        DrawMode.Wireframe => DebugView.Wireframe,
        DrawMode.Unlit => DebugView.Unlit,
        _ => DebugView.None,
    };

    /// <summary>
    /// The mode by the name the command line has for it, such as <c>shaded-wireframe</c>, or null for a name that's
    /// none.
    /// </summary>
    public static DrawMode? Named(string? name) => name switch
    {
        "shaded" => DrawMode.Shaded,
        "wireframe" => DrawMode.Wireframe,
        "shaded-wireframe" => DrawMode.ShadedWireframe,
        "unlit" => DrawMode.Unlit,
        _ => null,
    };

    /// <summary>The name <see cref="Named"/> knows the mode by.</summary>
    public static string NameOf(DrawMode mode) => mode switch
    {
        DrawMode.Wireframe => "wireframe",
        DrawMode.ShadedWireframe => "shaded-wireframe",
        DrawMode.Unlit => "unlit",
        _ => "shaded",
    };

    /// <summary>The handle by its name: <c>move</c>, <c>rotate</c> or <c>scale</c>. It's null for a name that's none.</summary>
    public static HandleTool? ToolNamed(string? name) => name switch
    {
        "move" => HandleTool.Move,
        "rotate" => HandleTool.Rotate,
        "scale" => HandleTool.Scale,
        _ => null,
    };

    /// <summary>The name <see cref="ToolNamed"/> knows the handle by.</summary>
    public static string NameOf(HandleTool tool) => tool switch
    {
        HandleTool.Rotate => "rotate",
        HandleTool.Scale => "scale",
        _ => "move",
    };
}
