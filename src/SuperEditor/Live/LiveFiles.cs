using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Logging;
using SuperEditor.Scenes;

namespace SuperEditor.Live;

/// <summary>
/// Sends the running game the scenes and prefabs that the editor has just written, so an edit is there at once and also
/// while the game is paused. Otherwise it waits for the cook, which still brings what can't go this way: a file that's
/// gone, and one the game refuses, such as for a model that isn't cooked yet.
/// </summary>
/// <remarks>
/// Only one request waits for the game's answer. What's written meanwhile goes in the next one as it is by then, so a game
/// that takes long over a scene isn't sent every letter that was typed.
/// </remarks>
/// <param name="log">Where it says what the game itself won't, or null for nowhere.</param>
public sealed class LiveFiles(LiveGame game, EditorLog? log = null)
{
    /// <summary>The folder of a project that the game's own paths start from.</summary>
    private const string Content = "content/";

    /// <summary>What a game starts its refusal with when it has the files and its own code failed on them.</summary>
    private const string TakenIn = "The files are in";

    /// <summary>The files to send, by the paths the game has for them.</summary>
    private readonly SortedDictionary<string, string> _written = new(StringComparer.Ordinal);
    private int _waiting;

    /// <summary>Notes files that were written, or that are gone, and sends them unless the game still has some to answer for.</summary>
    /// <param name="names">What they're called in the project.</param>
    public void Wrote(ProjectFolder project, IEnumerable<string> names)
    {
        if (!game.Linked || !game.CanTakeFiles)
        {
            return;
        }

        foreach (string name in names.Where(IsScene))
        {
            _written[name[Content.Length..]] = project.FileOf(name);
        }

        if (_waiting == 0)
        {
            Send();
        }
    }

    /// <summary>
    /// Sends what was written without waiting for an answer. That's for whoever puts an entity somewhere right after it, as
    /// the file would otherwise come later and move the entity again.
    /// </summary>
    public void Send()
    {
        var files = new List<(string Path, string Text)>();
        foreach (var (path, file) in _written)
        {
            // One that's gone or can't be read now is left to the cook.
            TextFiles.Try(() => files.Add((path, JsonValues.Text(TextFiles.Read(file)))));
        }

        _written.Clear();
        if (files.Count == 0)
        {
            return;
        }

        _waiting++;
        string names = string.Join(", ", files.Select(file => file.Path));
        game.SendFiles(JsonValues.Object(files), why => Answered(names, why));
    }

    /// <summary>Forgets what was to be sent, as the game is gone.</summary>
    internal void Clear()
    {
        _written.Clear();
        _waiting = 0;
    }

    private void Answered(string names, string? refused)
    {
        _waiting--;
        if (!game.CanTakeFiles)
        {
            _written.Clear();
        }
        else if (refused is not null)
        {
            Say(names, refused);
        }

        if (_waiting == 0)
        {
            Send();
        }
    }

    /// <summary>
    /// Notes a refusal that nothing else tells of. A game that plays has the files from the cook in a moment, and says itself
    /// when it can't take them from there either.
    /// </summary>
    private void Say(string names, string refused)
    {
        if (refused.StartsWith(TakenIn, StringComparison.Ordinal))
        {
            log?.Add(LogKind.Editor, refused, problem: true);
        }
        else if (game.Paused)
        {
            log?.Add(LogKind.Editor, $"The paused game doesn't take in {names} before it goes on: {refused}", problem: true);
        }
    }

    private static bool IsScene(string name) =>
        (name.StartsWith(Content + "scenes/", StringComparison.Ordinal) && name.EndsWith(SceneFolder.Extension, StringComparison.Ordinal))
        || (name.StartsWith(Content + "prefabs/", StringComparison.Ordinal) && SceneNames.IsPrefab(name));
}
