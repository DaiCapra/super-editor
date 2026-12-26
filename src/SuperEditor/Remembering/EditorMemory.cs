using Super;
using SuperEditor.Files;

namespace SuperEditor.Remembering;

/// <summary>
/// Everything the editor remembers between runs, kept in the person's own folder, a file for each thing. It's no part
/// of any project. To have something new remembered, write a class with its defaults, ask for it with
/// <see cref="Of"/> and change it through <see cref="Remembered{T}.Change"/>: reading it at the start and saving it
/// with every change need nothing more.
/// </summary>
/// <param name="userData">Where the files are kept.</param>
/// <param name="errors">Where a save that failed is said. Without it, that's the console.</param>
public sealed class EditorMemory(UserData userData, TextWriter? errors = null)
{
    private readonly Dictionary<Type, object> _known = [];

    /// <summary>The things whose last save failed, so that one failing after another is said only once.</summary>
    private readonly HashSet<Type> _failed = [];

    /// <summary>
    /// The one remembered <typeparamref name="T"/>, read from its file the first time it's asked for, or with its
    /// defaults when there's no file yet.
    /// </summary>
    /// <param name="what">What it is, as a failed save says it: "The settings".</param>
    public Remembered<T> Of<T>(string what)
        where T : class, new()
    {
        if (!_known.TryGetValue(typeof(T), out object? known))
        {
            known = new Remembered<T>(userData.Get<T>(), () => Save<T>(what));
            _known.Add(typeof(T), known);
        }

        return (Remembered<T>)known;
    }

    /// <summary>
    /// Saves one thing. A disk that's full or a file that's locked is no reason to lose the editor, so that's only
    /// said, and once for as long as it goes on, as the next change saves again.
    /// </summary>
    private void Save<T>(string what)
        where T : class, new()
    {
        try
        {
            userData.Save<T>();
            _failed.Remove(typeof(T));
        }
        catch (Exception e) when (TextFiles.IsFailure(e))
        {
            if (_failed.Add(typeof(T)))
            {
                (errors ?? Console.Error).WriteLine($"{what} couldn't be saved: {e.Message}");
            }
        }
    }
}
