namespace SuperEditor.SceneView;

/// <summary>
/// Decides when the scene view's picture has to be drawn: from a change to what it shows until that has settled. Most of
/// the time nothing in it moves, and drawing the same picture again and again would keep the GPU busy for nothing. It's
/// told of each frame as it's drawn, so a new picture, which has had none, always wants one.
/// </summary>
public sealed class SceneRedraw
{
    /// <summary>
    /// How many frames are drawn of the same look before it's left alone. Anti-aliasing and the occlusion's history
    /// build up over several frames, and this is how many Super's own screenshots wait for them.
    /// </summary>
    public const int SettleFrames = 48;

    private SceneLook? _shown;

    /// <summary>How many frames in a row have shown <see cref="_shown"/>.</summary>
    private int _same;

    /// <summary>How many frames have been drawn.</summary>
    public int Frames { get; private set; }

    /// <summary>Counts a frame that was drawn with this look.</summary>
    public void Drew(in SceneLook look)
    {
        Frames++;
        _same = look == _shown ? _same + 1 : 1;
        _shown = look;
    }

    /// <summary>Forgets what was shown, for a picture that is made again, so it wants every frame a new one does.</summary>
    public void Restart()
    {
        _shown = null;
        _same = 0;
    }

    /// <summary>Whether another frame is needed to show this look, or for it to settle.</summary>
    public bool Wants(in SceneLook look) => look != _shown || _same < SettleFrames;
}
