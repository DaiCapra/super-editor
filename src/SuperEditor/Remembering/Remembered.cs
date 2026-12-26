namespace SuperEditor.Remembering;

/// <summary>
/// One thing the editor remembers between runs: a plain class whose properties are what's kept, with their defaults
/// for a first run. Everything that changes it goes through <see cref="Change"/>, which saves it there and then, so
/// what shows it knows to look again and nothing is lost when the editor is closed or stopped right after.
/// </summary>
/// <param name="value">What to start with, or null for the defaults.</param>
/// <param name="save">Keeps the value for the next run. Without one it lasts as long as the editor runs.</param>
public sealed class Remembered<T>(T? value = null, Action? save = null)
    where T : class, new()
{
    /// <summary>What's remembered. It's the same object for as long as the editor runs, so it's safe to hold on to.</summary>
    public T Value { get; } = value ?? new T();

    /// <summary>Rises with every change, so what shows the value knows to look again.</summary>
    public int Revision { get; private set; }

    /// <summary>Changes what's remembered, and keeps it for the next run at once.</summary>
    public void Change(Action<T> change)
    {
        change(Value);
        Revision++;
        save?.Invoke();
    }
}
