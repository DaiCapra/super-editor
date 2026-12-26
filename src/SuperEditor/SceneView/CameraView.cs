namespace SuperEditor.SceneView;

/// <summary>A side the scene view's camera looks from.</summary>
public enum CameraView
{
    /// <summary>From anywhere, with things smaller the further away they are.</summary>
    Perspective,

    /// <summary>Straight down, with x to the right and z down the picture.</summary>
    Top,

    /// <summary>Straight up, with x to the right.</summary>
    Bottom,

    /// <summary>From the +z side, with x to the right.</summary>
    Front,

    /// <summary>From the -z side, with x to the left.</summary>
    Back,

    /// <summary>From the +x side, with z to the left.</summary>
    Right,

    /// <summary>From the -x side, with z to the right.</summary>
    Left,
}

/// <summary>The views by the names a command and the command line have for them, and which way each looks.</summary>
public static class CameraViews
{
    private const float Quarter = MathF.PI / 2f;

    /// <summary>All of them, in the order they're offered in.</summary>
    public static IReadOnlyList<CameraView> All { get; } =
        [CameraView.Perspective, CameraView.Top, CameraView.Front, CameraView.Right, CameraView.Left, CameraView.Back, CameraView.Bottom];

    /// <summary>The name of every view, such as <c>top</c>, in the same order.</summary>
    public static IReadOnlyList<string> Names { get; } = [.. All.Select(NameOf)];

    /// <summary>The view with this name, or null when there's none. <c>side</c> is the one from the right.</summary>
    public static CameraView? Named(string? name) => name == "side"
        ? CameraView.Right
        : All.Where(view => NameOf(view) == name).Select(view => (CameraView?)view).FirstOrDefault();

    /// <summary>The name <see cref="Named"/> knows a view by.</summary>
    public static string NameOf(CameraView view) => view.ToString().ToLowerInvariant();

    /// <summary>The angles the camera has there, in radians, as <see cref="SceneCamera"/> counts them. Perspective has none of its own.</summary>
    internal static (float Yaw, float Pitch)? AnglesOf(CameraView view) => view switch
    {
        CameraView.Top => (0f, Quarter),
        CameraView.Bottom => (0f, -Quarter),
        CameraView.Front => (0f, 0f),
        CameraView.Back => (MathF.PI, 0f),
        CameraView.Right => (Quarter, 0f),
        CameraView.Left => (-Quarter, 0f),
        _ => null,
    };

    /// <summary>
    /// The axis a view looks along: 0 for x, 1 for y and 2 for z. In perspective it's y, as the ground is what the grid is
    /// drawn on there.
    /// </summary>
    internal static int AxisOf(CameraView view) => view switch
    {
        CameraView.Right or CameraView.Left => 0,
        CameraView.Front or CameraView.Back => 2,
        _ => 1,
    };
}
