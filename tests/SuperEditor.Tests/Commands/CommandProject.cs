using SuperEditor.Commands;

namespace SuperEditor.Tests.Commands;

/// <summary>What the tests of the commands share: a copy of the sample project, and what's in a project's files.</summary>
internal static class CommandProject
{
    /// <summary>A copy of <c>samples/crypt</c>, which the examples of the commands are written for.</summary>
    public static TempProject Sample()
    {
        string sample = Repository.Sample;
        var project = new TempProject();
        foreach (string file in Directory.EnumerateFiles(sample, "*", SearchOption.AllDirectories))
        {
            string name = Path.GetRelativePath(sample, file);

            // What its game was built into is no part of the project, and there can be a lot of it.
            if (!name.StartsWith(StateFolder.Name, StringComparison.Ordinal) && !name.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            {
                string copy = Path.Combine(project.Root, name);
                Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                File.Copy(file, copy);
            }
        }

        return project;
    }

    /// <summary>The commands of a project as an editor started now has them, with a game running that has one entity.</summary>
    public static EditorCommands Commands(this TempProject project, string author = "daniel") =>
        new(project.Open(), author: author, running: new FakeRunningGame("""{"entities":{"ghost":{"transform":{}}}}"""));

    /// <summary>Every file of the project by name with its bytes as text, without the editor's own folder.</summary>
    public static SortedDictionary<string, string> Files(this TempProject project, bool withState = false)
    {
        var files = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (string file in Directory.EnumerateFiles(project.Root, "*", SearchOption.AllDirectories))
        {
            string name = Path.GetRelativePath(project.Root, file).Replace('\\', '/');
            if (withState || !name.StartsWith(StateFolder.Name, StringComparison.Ordinal))
            {
                files[name] = Convert.ToHexString(File.ReadAllBytes(file));
            }
        }

        return files;
    }

    /// <summary>A file in the editor's own folder of the project.</summary>
    public static string State(this TempProject project, string name) => Path.Combine(project.Root, StateFolder.Name, name);

    public static string[] Journal(this TempProject project) => File.ReadAllLines(project.State("journal.jsonl"));

    /// <summary>The history as the editor reads it from the journal.</summary>
    public static IReadOnlyList<JournalEntry> Entries(this TempProject project) => new CommandJournal(project.State("journal.jsonl")).Read();

    public static CommandResult Does(this ICommandRunner commands, string command)
    {
        var result = commands.Run(command);
        Assert.True(result.Ok, result.Text);
        return result;
    }

    public static string Refuses(this ICommandRunner commands, string command)
    {
        var result = commands.Run(command);
        Assert.False(result.Ok, result.Text);
        return result.Text;
    }

    /// <summary>Runs a command that's refused with this answer, and that leaves the files and the history alone.</summary>
    public static void RefusesAndChangesNothing(this TempProject project, string command, string why) =>
        project.ChangesNothing(commands => Assert.Equal(why, commands.Refuses(command)));

    /// <summary>Checks that the files are as they were after this, and that nothing is in the history.</summary>
    public static void ChangesNothing(this TempProject project, Action<EditorCommands> run)
    {
        var before = project.Files();

        run(project.Commands());

        Assert.Equal(before, project.Files());
        Assert.False(File.Exists(project.State("journal.jsonl")));
    }
}
