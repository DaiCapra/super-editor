using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Browser;

/// <summary>
/// Which scenes and prefabs place a file, for what there is to know about it. It reads them all, so it looks once for
/// each file that's selected and again after a command.
/// </summary>
public sealed class PlacedIn(SceneSession session, ICommandRunner commands)
{
    private (string Path, int Revision, IReadOnlyList<(string Scene, IReadOnlyList<string> Entities)> Found)? _known;

    /// <summary>The scenes and prefabs with entities that place the scene or prefab in this file, each with those entities.</summary>
    public IReadOnlyList<(string Scene, IReadOnlyList<string> Entities)> Of(string path)
    {
        if (_known is not { } known || known.Path != path || known.Revision != commands.Revision)
        {
            _known = known = (path, commands.Revision, Find(path));
        }

        return known.Found;
    }

    private IReadOnlyList<(string Scene, IReadOnlyList<string> Entities)> Find(string path)
    {
        if (ContentFiles.SceneIn(path) is not { } placed || session.Folder is not { } folder)
        {
            return [];
        }

        var found = new List<(string, IReadOnlyList<string>)>();
        foreach (string name in folder.Names())
        {
            // A file that can't be read now places nothing that could be shown.
            string text = "";
            if (TextFiles.Try(() => text = File.ReadAllText(folder.FileOf(name)))
                && RecordReferences.MayHave(text, [SceneNames.Plain(placed)])
                && SceneReader.Read(text).Scene is { } scene
                && scene.All.Where(entity => entity.PlacedScene == placed).Select(entity => entity.Path).ToArray() is { Length: > 0 } entities)
            {
                found.Add((name, entities));
            }
        }

        return found;
    }
}
