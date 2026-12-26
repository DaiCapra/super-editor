using SuperEditor.Commands;
using SuperEditor.Scenes;

namespace SuperEditor.SceneView;

/// <summary>The open scene as its files have it. Each change is one command, and until then the session only shows it.</summary>
internal sealed class FileSceneSource(SceneSession session, ICommandRunner commands) : ISceneSource
{
    public IReadOnlyList<PlacedEntity> Placed => session.Placed;

    public int Revision => session.Revision;

    public string? Scene => session.Name;

    public int Reading => session.Revision;

    public string? Selected => session.Selected;

    public IReadOnlyList<string> Selection => session.Selection;

    public IReadOnlyList<string> SelectedTops => session.SelectedTops;

    /// <summary>What's placed is a new list with every reading of the files.</summary>
    public int Components => 0;

    public bool HasShapePoints => true;

    public bool IsSelected(string key) => session.IsSelected(key);

    public bool IsWithinSelection(string key) => session.IsWithinSelection(key);

    public TransformValues? ValuesOf(string key) =>
        session.Tried is { } tried && tried.TryGetValue(key, out var values) ? values
        : session.Whole?.Scene.Find(key) is { } entity ? SceneTransform.Values(entity)
        : null;

    public HandlePlace? HandleIn(IReadOnlyList<PlacedEntity> placed) => MoveHandle.Of(session.Whole, placed, session.Selected);

    public IReadOnlyList<HandledEntity> Handled(IReadOnlyList<string> keys) => HandledEntity.Of(session.Whole, session.Placed, keys);

    public bool Has(HandledEntity entity) => true;

    public void Try(IReadOnlyDictionary<string, TransformValues> transforms, IReadOnlyList<HandledEntity> from) => session.Try(transforms);

    public void StopTrying() => session.StopTrying();

    /// <summary>Sends one command that makes the entities what they show as. What shows afterwards is what the files have.</summary>
    public bool Drop()
    {
        string? command = session is { Name: { } scene, Whole: { } whole, Tried: { } tried } ? SceneArrangement.Command(scene, whole, tried) : null;
        if (command is not null)
        {
            commands.Run(command);
        }

        session.StopTrying();
        return command is not null;
    }

    /// <summary>
    /// With <paramref name="more"/> it's added to the selected ones, or taken out when it's one of them, and a click on
    /// nothing leaves them as they are.
    /// </summary>
    public void Click(string? key, bool more)
    {
        if (!more)
        {
            session.Select(key, reveal: true);
        }
        else if (key is not null)
        {
            session.Pick(key, reveal: true);
        }
    }

    public void SelectIn(IReadOnlyList<string> keys, bool more)
    {
        if (keys.Count == 0)
        {
            Click(null, more);
        }
        else
        {
            session.SelectSeveral(more ? [.. session.Selection, .. keys] : keys, reveal: true);
        }
    }

    public void RevealSelected() => session.RevealSelected();

    public void FrameSelection() => session.FrameSelection();

    /// <summary>Puts what's selected on the floor with one command, or with none when it's there already.</summary>
    public void DropToFloor()
    {
        if (FloorDrop.Command(session) is { } command)
        {
            commands.Run(command);
        }
    }
}
