using SuperEditor.Checking;
using SuperEditor.Play;

namespace SuperEditor.Commands;

/// <summary>
/// What the editor does from the command line without opening a window: run commands with <c>--do</c>, list them with
/// <c>--commands</c> and print the open scene with <c>--describe</c>. It answers as plain text.
/// </summary>
public static class CommandLine
{
    /// <summary>
    /// Does what the arguments ask for and gives the exit code: 0, or 1 when something couldn't be done. It's null when
    /// they ask for none of this, and then the window should open.
    /// </summary>
    /// <param name="programs">What starts the build and the game for a command that needs them. Without one, it's the system.</param>
    public static int? Run(IReadOnlyList<string> args, TextWriter output, IPrograms? programs = null)
    {
        var commands = new List<string>();
        string? author = null;
        bool describe = false;
        for (int i = 0; i < args.Count; i++)
        {
            string? value = i + 1 < args.Count && !args[i + 1].StartsWith("--", StringComparison.Ordinal) ? args[i + 1] : null;
            switch (args[i])
            {
                case "--commands":
                    List(output);
                    return 0;
                case "--describe":
                    describe = true;
                    break;
                case "--do" when value is null:
                    return Fail(output, "--do needs a command after it in quotes, such as --do \"undo\". --commands lists them.");
                case "--do":
                    commands.Add(value);
                    i++;
                    break;
                case "--as" when string.IsNullOrWhiteSpace(value):
                    return Fail(output, "--as needs a name after it: who the commands are run for.");
                case "--as":
                    author = value;
                    i++;
                    break;
            }
        }

        if (commands.Count == 0 && !describe)
        {
            return null;
        }

        // What to open comes first, as it does when the window opens.
        if (args[0].StartsWith('-'))
        {
            return Fail(output, "Name the project first, such as SuperEditor samples/crypt --describe.");
        }

        if (!Path.Exists(args[0]))
        {
            return Fail(output, $"There's no file or folder {args[0]}.");
        }

        var session = SceneSession.Start(args[0]);
        using var play = GamePlay.For(args[0], programs);
        using var check = new ContentCheck(play, session);
        return Run(session, new WaitingCheck(check), commands, author, describe, output);
    }

    private static int Run(SceneSession session, IGameRuns game, List<string> commands, string? author, bool describe, TextWriter output)
    {
        var runner = EditorCommands.For(session, author: author, game: game);
        foreach (string command in commands)
        {
            var result = runner.Run(command);
            foreach (string line in result.Text.Split('\n'))
            {
                output.WriteLine(line);
            }

            if (!result.Ok)
            {
                return 1;
            }
        }

        if (describe)
        {
            foreach (string line in SceneDescription.Of(session))
            {
                output.WriteLine(line);
            }
        }

        return 0;
    }

    private static void List(TextWriter output)
    {
        foreach (var command in CommandList.All)
        {
            output.WriteLine(command.Usage);
            output.WriteLine($"    {command.Summary}");
            if (command.Example != command.Usage)
            {
                output.WriteLine($"    Such as: {command.Example}");
            }
        }
    }

    private static int Fail(TextWriter output, string why)
    {
        output.WriteLine(why);
        return 1;
    }
}
