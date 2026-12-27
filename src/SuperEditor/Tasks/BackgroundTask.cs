using System.Diagnostics;

namespace SuperEditor.Tasks;

/// <summary>How a task of the editor's ended, or that it hasn't.</summary>
public enum TaskOutcome
{
    Running,
    Done,
    Failed,
    Stopped,
}

/// <summary>Something the editor does while whoever uses it goes on, such as a build of the game.</summary>
/// <param name="title">What's being done, such as "Building Crypt".</param>
/// <param name="stop">What stops it, or null for one that can't be.</param>
public sealed class BackgroundTask(string title, string detail, Action? stop)
{
    private readonly long _began = Stopwatch.GetTimestamp();
    private TimeSpan? _took;

    public string Title { get; } = title;

    /// <summary>More about it, such as why everything is built. Empty when there's no more.</summary>
    public string Detail { get; } = detail;

    public Action? Stop { get; } = stop;

    public TaskOutcome Outcome { get; private set; }

    /// <summary>How long it took, or has taken so far.</summary>
    public TimeSpan Took => _took ?? Stopwatch.GetElapsedTime(_began);

    internal void End(TaskOutcome outcome)
    {
        _took = Took;
        Outcome = outcome;
    }
}

/// <summary>What the editor does in the background, and the last few things it did there, for the tasks window to show.</summary>
public sealed class BackgroundTasks
{
    /// <summary>How many that have ended are kept.</summary>
    public const int Kept = 5;

    private readonly List<BackgroundTask> _tasks = [];

    /// <summary>The ones that run and the last that ended, newest first.</summary>
    public IReadOnlyList<BackgroundTask> All { get; private set; } = [];

    /// <summary>The one that has run the longest, or null when none does.</summary>
    public BackgroundTask? Running => All.LastOrDefault(task => task.Outcome == TaskOutcome.Running);

    public BackgroundTask Begin(string title, string detail = "", Action? stop = null)
    {
        var task = new BackgroundTask(title, detail, stop);
        _tasks.Insert(0, task);
        All = [.. _tasks];
        return task;
    }

    public void End(BackgroundTask task, TaskOutcome outcome)
    {
        task.End(outcome);
        foreach (var old in _tasks.Where(each => each.Outcome != TaskOutcome.Running).Skip(Kept).ToList())
        {
            _tasks.Remove(old);
        }

        All = [.. _tasks];
    }
}
