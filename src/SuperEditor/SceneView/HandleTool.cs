namespace SuperEditor.SceneView;

/// <summary>What the handle on the selected entity does with what's selected.</summary>
public enum HandleTool
{
    /// <summary>Moves it along an arrow.</summary>
    Move,

    /// <summary>Turns it round with a ring.</summary>
    Rotate,

    /// <summary>Makes it bigger or smaller with a box.</summary>
    Scale,
}
