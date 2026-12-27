using SuperEditor.Commands;
using SuperEditor.SceneView;

namespace SuperEditor.Tests.Commands;

/// <summary>What has to be true of every command there is. They go through the list, so a new command is tested here too.</summary>
public class CommandListTests
{
    [Fact]
    public void Every_command_says_what_it_is_and_has_an_example_of_itself()
    {
        Assert.Equal(CommandList.All.Count, CommandList.All.Select(command => command.Name).Distinct().Count());
        foreach (var command in CommandList.All)
        {
            Assert.InRange(command.Name.Split(' ').Length, 1, 2);
            Assert.EndsWith(".", command.Summary);
            Assert.StartsWith(command.Name, command.Example);
            Assert.StartsWith(command.Name, command.Usage);
        }
    }

    [Fact]
    public void Undo_puts_every_byte_back_after_every_command_that_changes_something_and_redo_makes_the_change_again()
    {
        foreach (var command in CommandList.All.Where(command => command.Effect == CommandEffect.Edit))
        {
            using var project = CommandProject.Sample();
            var commands = project.Commands();
            Prepare(commands, command);
            var before = project.Files();

            commands.Does(command.Example);
            var after = project.Files();
            Assert.NotEqual(before, after);

            commands.Does("undo");
            Assert.Equal(before, project.Files());

            commands.Does("redo");
            Assert.Equal(after, project.Files());
        }
    }

    /// <summary>Runs what a command's example needs to have been run before it.</summary>
    private static void Prepare(EditorCommands commands, EditorCommand command)
    {
        if (command.First is { } first)
        {
            commands.Does(first);
        }
    }

    [Fact]
    public void Every_command_that_changes_nothing_leaves_the_files_and_the_history_alone()
    {
        foreach (var command in CommandList.All.Where(command => command.Effect == CommandEffect.None))
        {
            using var project = CommandProject.Sample();
            project.ChangesNothing(commands => commands.Does(command.Example));
        }
    }

    [Fact]
    public void Every_command_that_runs_the_game_has_it_run_and_leaves_the_files_and_the_history_alone()
    {
        foreach (var command in CommandList.All.Where(command => command.Effect == CommandEffect.Game))
        {
            using var project = CommandProject.Sample();
            var before = project.Files();
            var game = new NotingGame();

            // A check can take minutes, and meanwhile others can go on.
            using (new StateFolder(new ProjectFolder(project.Root)).Lock())
            {
                Assert.Equal(new CommandResult(true, "Ran."), new EditorCommands(project.Open(), game: game).Run(command.Example));
            }

            Assert.Equal(1, game.Runs);
            Assert.False(new EditorCommands(project.Open(), game: game).Run(command.Name + " axe").Ok);
            Assert.False(new EditorCommands(project.Open()).Run(command.Name).Ok);
            Assert.Equal(1, game.Runs);
            Assert.Equal(before, project.Files());
        }
    }

    [Fact]
    public void Every_command_that_changes_the_view_needs_a_window_and_leaves_the_files_and_the_history_alone()
    {
        foreach (var command in CommandList.All.Where(command => command.Effect == CommandEffect.View))
        {
            using var project = CommandProject.Sample();
            var session = project.Open();
            project.ChangesNothing(windowless =>
            {
                new EditorCommands(session, view: new EditorView(session)).Does(command.Example);
                Assert.StartsWith("There's no window here", windowless.Refuses(command.Example));
            });
        }
    }

    /// <summary>Counts how often the game, or Windows about its folders, was to do something.</summary>
    private sealed class NotingGame : IGameRuns
    {
        public int Runs { get; private set; }

        public CommandResult Check(bool forSchemas = false)
        {
            Runs++;
            return new CommandResult(true, "Ran.");
        }

        public CommandResult LeaveOutOfDefender(bool leaveOut) => Check();
    }

    [Fact]
    public void The_same_commands_on_two_copies_of_a_project_write_the_same_bytes_and_the_same_history()
    {
        using var one = CommandProject.Sample();
        using var other = CommandProject.Sample();
        foreach (var project in new[] { one, other })
        {
            foreach (var command in CommandList.All.Where(command => command.Effect == CommandEffect.Edit))
            {
                Prepare(project.Commands("daniel"), command);
                project.Commands("daniel").Does(command.Example);
            }

            project.Commands("claude").Does("scene set crypt spawn pointLight {\"range\": 3}");
            project.Commands("daniel").Does("undo");
            project.Commands("daniel").Does("redo");
        }

        Assert.Equal(one.Files(withState: true), other.Files(withState: true));
        Assert.Contains(".super-editor/journal.jsonl", one.Files(withState: true).Keys);
    }
}
