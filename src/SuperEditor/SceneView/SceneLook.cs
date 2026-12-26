using Super;
using SuperEditor.Scenes;

namespace SuperEditor.SceneView;

/// <summary>
/// Everything that can make one frame of the scene view differ from the next, so two frames with the same look are the
/// same picture. <see cref="SceneRedraw"/> stops the drawing by it, so whatever <see cref="SceneViewGame"/> draws from
/// has to be in here: a change to something that isn't would stay unseen until something else changed.
/// </summary>
/// <param name="Camera">Where the scene is seen from, which way and how wide.</param>
/// <param name="Distance">How far the camera is from its pivot, which says how far apart the grid's lines are.</param>
/// <param name="Shadows">How far and how softly the sun's shadows reach.</param>
/// <param name="Revision">Which reading of the scene's files the world, the axes and the boxes round the selection come from, or which entities of the running game.</param>
/// <param name="Placed">What the world holds, which is another list once anything in it has moved, and when it's of the game and not the scene. It follows the files and the mouse a tick later.</param>
/// <param name="Handle">How the move handle shows, a tick later too.</param>
/// <param name="Selected">The key of the selected entity that has the handle, or null when nothing is selected.</param>
/// <param name="Selection">The key of every selected entity, which is another list once it has changed.</param>
/// <param name="Grid">Whether the grid is drawn.</param>
/// <param name="SunShadows">Whether things shade each other from the sun.</param>
/// <param name="ContactShadows">Whether the small shadows where things touch are drawn.</param>
/// <param name="AmbientOcclusion">Whether corners and creases are darkened.</param>
/// <param name="AntiAliasing">Whether edges are smoothed.</param>
/// <param name="RenderScale">How much of the picture's width and height the scene is drawn with.</param>
/// <param name="Mode">Which way things are drawn: solid, as edges, lit or not.</param>
/// <param name="Models">Which reading of the models the world has, as they arrive after the scene and change when the game is built.</param>
/// <param name="Shapes">What the components of the selected entities cover, and which point of that is lit. Icons need nothing of their own, as they're of what's placed.</param>
public readonly record struct SceneLook(
    Camera Camera,
    float Distance,
    Shadows Shadows,
    int Revision,
    IReadOnlyList<PlacedEntity> Placed,
    HandleLook Handle,
    string? Selected,
    IReadOnlyList<string> Selection,
    bool Grid,
    bool SunShadows,
    bool ContactShadows,
    bool AmbientOcclusion,
    bool AntiAliasing,
    float RenderScale = 1f,
    DrawMode Mode = DrawMode.Shaded,
    int Models = 0,
    ShapesLook Shapes = default);
