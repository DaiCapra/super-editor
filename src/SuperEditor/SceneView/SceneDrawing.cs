using SuperEditor.Remembering;

namespace SuperEditor.SceneView;

/// <summary>A way the scene view draws what's in the scene.</summary>
public enum DrawMode
{
    /// <summary>Solid and lit by the editor's sun and sky, with the shadows and shading the settings have on.</summary>
    Shaded,

    /// <summary>Only the edges of things, so what's behind one shows through it.</summary>
    Wireframe,

    /// <summary>As <see cref="Shaded"/>, with the edges drawn over it.</summary>
    ShadedWireframe,

    /// <summary>Solid in each thing's own colour, the same from every side, with no sun, shadows or shading.</summary>
    Unlit,
}

/// <summary>How the scene view drew, kept between runs.</summary>
public sealed class KeptDrawing
{
    /// <summary>The mode by its name, such as <c>shaded-wireframe</c>, so a mode added later moves none.</summary>
    public string Mode { get; set; } = SceneDrawing.NameOf(DrawMode.Shaded);
}

/// <summary>
/// How the scene view draws just now, which its toolbar changes and the game inside it follows. It's the same object
/// for as long as the editor runs. The next run starts with the mode this one left.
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

    /// <summary>Whether things are drawn solid in this mode.</summary>
    public static bool IsSolid(DrawMode mode) => mode != DrawMode.Wireframe;

    /// <summary>Whether the edges of things are drawn in this mode.</summary>
    public static bool HasEdges(DrawMode mode) => mode is DrawMode.Wireframe or DrawMode.ShadedWireframe;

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
}
