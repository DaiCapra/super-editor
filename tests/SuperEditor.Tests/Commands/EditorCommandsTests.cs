using SuperEditor.Commands;
using SuperEditor.Logging;
using SuperEditor.Scenes;

namespace SuperEditor.Tests.Commands;

public class EditorCommandsTests
{
    private const string Set = "scene set crypt door/handle transform.position [1, 0, 2]";

    [Fact]
    public void Says_which_commands_there_are_when_one_is_not_known()
    {
        using var project = CommandProject.Sample();
        var commands = project.Commands();

        Assert.Equal("There's no command paint. The commands are scene set, scene unset, scene add, scene place, scene copy, scene move, scene rename, scene remove, scene describe, set, unset, add, copy, rename, remove, undo, redo.", commands.Refuses("paint door red"));
        Assert.Equal("There's no command scene sett. The ones that start with scene are scene set, scene unset, scene add, scene place, scene copy, scene move, scene rename, scene remove, scene describe.", commands.Refuses("scene sett crypt"));
        Assert.Equal("There's no command scene. The ones that start with scene are scene set, scene unset, scene add, scene place, scene copy, scene move, scene rename, scene remove, scene describe.", commands.Refuses("scene"));
        Assert.StartsWith("There's no command here.", commands.Refuses("  "));
    }

    [Fact]
    public void Says_how_a_command_is_written_when_its_arguments_are_wrong()
    {
        using var project = CommandProject.Sample();
        var commands = project.Commands();

        Assert.Equal(
            "scene set needs more after it. It's written scene set <scene> <entity> <component.value> <json>, such as scene set crypt door/handle transform.position [1, 0, 2].",
            commands.Refuses("scene set crypt door/handle"));
        Assert.StartsWith("scene set needs more after it.", commands.Refuses("scene set crypt door/handle transform.position"));
        Assert.StartsWith("scene unset doesn't take 4 at its end.", commands.Refuses("scene unset crypt door/handle transform.scale 4"));
        Assert.Equal("undo takes nothing after it, and this has 3.", commands.Refuses("undo 3"));
    }

    [Fact]
    public void Says_so_when_no_project_is_open()
    {
        var commands = EditorCommands.For(SceneSession.Start(null));

        Assert.Equal("No project is open. Start the editor with a project's folder to run commands on it.", commands.Refuses("undo"));
    }

    [Fact]
    public void Keeps_the_last_answer_and_counts_every_command_whether_it_did_anything_or_not()
    {
        using var project = CommandProject.Sample();
        var commands = project.Commands();
        Assert.Null(commands.Last);

        var done = commands.Run(Set);
        Assert.Equal(done, commands.Last);
        Assert.Equal(1, commands.Revision);

        var refused = commands.Run("paint");
        Assert.Equal(refused, commands.Last);
        Assert.Equal(2, commands.Revision);
    }

    [Fact]
    public void The_open_scene_has_the_new_value_as_soon_as_the_command_is_done()
    {
        using var project = CommandProject.Sample();
        var session = project.Open();
        session.Select("door/handle");

        EditorCommands.For(session).Does(Set);

        Assert.Equal(new(1f, 0f, 2f), SceneTransform.Values(session.Scene!.Find("door/handle")!)!.Value.Position);
        Assert.Equal("door/handle", session.Selected);
    }

    [Fact]
    public void Notes_each_command_and_its_answer_in_the_log()
    {
        using var project = CommandProject.Sample();
        var log = new EditorLog();
        var commands = EditorCommands.For(project.Open(), log);

        commands.Run(Set);
        commands.Run("scene set crypt attic transform {}");

        Assert.Equal(
            [
                new LogLine(LogKind.Command, Set),
                new LogLine(LogKind.Command, "crypt: door/handle transform.position is [1, 0, 2]."),
                new LogLine(LogKind.Command, "scene set crypt attic transform {}"),
                new LogLine(LogKind.Command, commands.Last!.Text, Problem: true),
            ],
            log.Lines);
    }

    [Fact]
    public void An_answer_of_several_lines_gets_as_many_in_the_log_and_the_first_is_what_was_said()
    {
        using var project = TempProject.With(("yard", """{ "entities": { "gate": { "open": true }, "zone": {} } }"""));
        var log = new EditorLog();

        EditorCommands.For(project.Open(), log).Run("scene describe yard");

        Assert.Equal(["scene describe yard", "yard", "  gate: open true", "  zone"], log.Lines.Select(line => line.Text));
        Assert.Equal("yard", log.Said?.Text);
    }

    [Fact]
    public void Runs_for_whoever_is_signed_in_when_nobody_is_named()
    {
        using var project = CommandProject.Sample();

        EditorCommands.For(project.Open()).Does(Set);

        Assert.Equal(Environment.UserName, Assert.Single(project.Entries()).Author);
    }

    [Fact]
    public void Takes_a_command_written_over_several_lines_as_one()
    {
        using var project = CommandProject.Sample();

        var result = project.Commands().Does("scene set crypt door/handle transform.position [1,\r\n0,\n2]\n");

        Assert.Equal("crypt: door/handle transform.position is [1,  0, 2].", result.Text);
    }

    [Fact]
    public void Makes_a_folder_for_its_state_that_git_leaves_out()
    {
        using var project = CommandProject.Sample();

        project.Commands().Does(Set);

        Assert.Equal("*\n", File.ReadAllText(project.State(".gitignore")));
        Assert.True(File.Exists(project.State("journal.jsonl")));
    }

    [Fact]
    public void Keeps_its_state_beside_the_scenes_when_they_are_in_no_project()
    {
        using var project = new TempProject();
        string file = Path.Combine(project.Root, "yard.json");
        File.WriteAllText(file, """{ "entities": { "gate": {} } }""");

        EditorCommands.For(SceneSession.Start(file)).Does("scene set yard gate open true");

        Assert.Equal("""{ "entities": { "gate": { "open": true } } }""", File.ReadAllText(file));
        Assert.Contains("\"file\":\"yard.json\"", Assert.Single(project.Journal()));
    }

    [Fact]
    public void Refuses_while_another_command_holds_the_lock_and_leaves_the_files_alone()
    {
        using var project = CommandProject.Sample();
        var before = project.Files();

        using (new StateFolder(new ProjectFolder(project.Root)).Lock())
        {
            Assert.Equal("Another command is running on this project. Try again when it's done.", project.Commands().Refuses(Set));
        }

        Assert.Equal(before, project.Files());
        project.Commands().Does(Set);
    }

    [Fact]
    public async Task Waits_a_moment_for_another_command_to_end()
    {
        using var project = CommandProject.Sample();
        var held = new StateFolder(new ProjectFolder(project.Root)).Lock();
        var ending = Task.Run(async () =>
        {
            await Task.Delay(200);
            held.Dispose();
        });

        project.Commands().Does(Set);
        await ending;
    }

    [Fact]
    public async Task Loses_nothing_when_several_run_commands_at_once()
    {
        using var project = CommandProject.Sample();

        await Task.WhenAll(Enumerable.Range(1, 4).Select(pillar => Task.Run(() =>
            project.Commands($"agent-{pillar}").Does($"scene set crypt pillars/pillar-{pillar} light {{\"range\": {pillar}}}"))));

        var session = project.Open();
        Assert.All(Enumerable.Range(1, 4), pillar => Assert.True(session.Scene!.Find($"pillars/pillar-{pillar}")!.Has("light")));
        Assert.Equal([1, 2, 3, 4], project.Entries().Select(entry => entry.Number));
    }

    [Fact]
    public void Writes_nothing_of_a_command_that_stops_half_way()
    {
        using var project = CommandProject.Sample();
        var before = project.Files();
        var commands = With(project, new TestCommand(CommandEffect.Edit, call =>
        {
            call.Values.Set("content/scenes/crypt.json", ["entities", "door", "opens-with"], "\"key\"");
            throw new CommandRefused("That's as far as it goes.");
        }));

        Assert.Equal("That's as far as it goes.", commands.Refuses("test"));

        Assert.Equal(before, project.Files());
        Assert.False(File.Exists(project.State("journal.jsonl")));
    }

    [Fact]
    public void Undoes_every_change_of_a_command_that_made_several_in_more_than_one_file()
    {
        using var project = CommandProject.Sample();
        var before = project.Files();
        var commands = With(project, new TestCommand(CommandEffect.Edit, call =>
        {
            call.Values.Set("content/scenes/crypt.json", ["entities", "door", "opens-with"], "\"key\"");
            call.Values.Set("content/scenes/crypt.json", ["entities", "door", "opens-with"], "\"spell\"");
            call.Values.Remove("content/scenes/props/torch.json", ["entities", "flame"]);
            return new CommandResult(true, "Done.");
        }), new UndoCommand());

        commands.Does("test");
        Assert.Equal(3, project.Entries()[0].Changes!.Count);
        commands.Does("undo");

        Assert.Equal(before["content/scenes/crypt.json"], project.Files()["content/scenes/crypt.json"]);
        Assert.NotNull(SceneSession.Start(project.FileOf("props/torch")).Scene!.Find("flame"));
    }

    [Fact]
    public void Writes_nothing_of_a_command_that_said_it_changes_nothing()
    {
        using var project = CommandProject.Sample();
        var before = project.Files();
        var commands = With(project, new TestCommand(CommandEffect.None, call =>
        {
            call.Values.Remove("content/scenes/crypt.json", ["entities", "door"]);
            return new CommandResult(true, "Looked at the door.");
        }));

        Assert.Equal("test is listed as changing nothing, so what it changed wasn't written.", commands.Refuses("test"));
        Assert.Equal(before, project.Files());
    }

    private static EditorCommands With(TempProject project, params IEditorCommand[] commands) => new(project.Open(), commands, author: "daniel");

    /// <summary>A command that does what a test gives it.</summary>
    private sealed class TestCommand(CommandEffect effect, Func<CommandCall, CommandResult> run) : IEditorCommand
    {
        public string Name => "test";

        public string Arguments => "";

        public string Summary => "Does what a test gives it.";

        public string Example => "test";

        public CommandEffect Effect => effect;

        public CommandResult Run(CommandCall call) => run(call);
    }
}
