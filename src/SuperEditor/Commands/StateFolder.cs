namespace SuperEditor.Commands;

/// <summary>
/// The editor's own folder in a project, <c>.super-editor</c>, with the history of its commands in it. It has a
/// <c>.gitignore</c> that leaves out everything in it, so the project's own needn't know about it. Deleting the folder is
/// always safe: only the history goes with it.
/// </summary>
public sealed class StateFolder(ProjectFolder project)
{
    public const string Name = ".super-editor";

    /// <summary>How long a command waits for another to end.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(2);

    private static readonly TimeSpan BetweenTries = TimeSpan.FromMilliseconds(20);

    private readonly string _folder = Path.Combine(project.Root, Name);

    public string JournalFile => Path.Combine(_folder, "journal.jsonl");

    /// <summary>
    /// Keeps every other command out of the project until it's disposed. The system lets go of the file when a program
    /// ends, however it ends, so a lock is never left behind.
    /// </summary>
    public IDisposable Lock()
    {
        if (!Directory.Exists(project.Root))
        {
            throw new CommandRefused($"There's no folder {project.Root}.");
        }

        bool isNew = !Directory.Exists(_folder);
        Directory.CreateDirectory(_folder);
        var held = Hold();
        if (isNew)
        {
            // Only once it's held, as another command can be making the folder at the same moment.
            LeaveOutOfGit(held);
        }

        return held;
    }

    /// <summary>Opens the file that's held while a command runs, as soon as no other command has it.</summary>
    private FileStream Hold()
    {
        string file = Path.Combine(_folder, "lock");
        long started = Environment.TickCount64;
        while (true)
        {
            try
            {
                return new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException)
            {
                if (Environment.TickCount64 - started > Patience.TotalMilliseconds)
                {
                    throw new CommandRefused("Another command is running on this project. Try again when it's done.");
                }

                Thread.Sleep(BetweenTries);
            }
        }
    }

    private void LeaveOutOfGit(FileStream held)
    {
        try
        {
            File.WriteAllText(Path.Combine(_folder, ".gitignore"), "*\n");
        }
        catch
        {
            held.Dispose();
            throw;
        }
    }
}
