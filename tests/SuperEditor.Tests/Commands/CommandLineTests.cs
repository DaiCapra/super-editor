using SuperEditor.Commands;

namespace SuperEditor.Tests.Commands;

public class CommandLineTests
{
    private const string Set = "scene set crypt door/handle transform.position [1, 0, 2]";

    private static (int? ExitCode, string[] Lines) Run(params string[] args)
    {
        var output = new StringWriter { NewLine = "\n" };
        int? code = CommandLine.Run(args, output);
        return (code, output.ToString().Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public void Opens_the_window_when_nothing_here_is_asked_for()
    {
        using var project = CommandProject.Sample();

        Assert.Equal((null, 0), (Run().ExitCode, Run().Lines.Length));
        Assert.Null(Run(project.Root).ExitCode);
        Assert.Null(Run(project.Root, "--select", "door/handle", "--log").ExitCode);
    }

    [Fact]
    public void Do_runs_a_command_and_prints_its_answer()
    {
        using var project = CommandProject.Sample();

        var (code, lines) = Run(project.Root, "--do", Set);

        Assert.Equal(0, code);
        Assert.Equal(["crypt: door/handle transform.position is [1, 0, 2]."], lines);
        Assert.Contains("[1, 0, 2]", File.ReadAllText(project.FileOf("crypt")));
    }

    [Fact]
    public void Several_do_run_in_order_and_a_later_run_can_undo_them()
    {
        using var project = CommandProject.Sample();
        var before = project.Files();

        var (code, lines) = Run(project.Root, "--do", Set, "--do", "scene set crypt door locked true");
        Assert.Equal(0, code);
        Assert.Equal(["crypt: door/handle transform.position is [1, 0, 2].", "crypt: door locked is true."], lines);

        (code, lines) = Run(project.Root, "--do", "undo", "--do", "undo");
        Assert.Equal(0, code);
        Assert.Equal(["Took back scene set crypt door locked true.", $"Took back {Set}."], lines);
        Assert.Equal(before, project.Files());
    }

    [Fact]
    public void Do_stops_at_the_first_command_that_fails()
    {
        using var project = CommandProject.Sample();
        var before = project.Files();

        var (code, lines) = Run(project.Root, "--do", "scene set crypt attic model 1", "--do", Set, "--describe");

        Assert.Equal(1, code);
        Assert.StartsWith("crypt has no entity attic.", Assert.Single(lines));
        Assert.Equal(before, project.Files());
    }

    [Fact]
    public void As_names_who_the_commands_are_run_for()
    {
        using var project = CommandProject.Sample();

        Assert.Equal(0, Run(project.Root, "--do", Set, "--as", "claude").ExitCode);

        Assert.Contains("\"author\":\"claude\"", Assert.Single(project.Journal()));
        Assert.Equal((1, "There's no command by daniel to undo."), Only(Run(project.Root, "--as", "daniel", "--do", "undo")));
        Assert.Equal(0, Run(project.Root, "--as", "claude", "--do", "undo").ExitCode);
    }

    [Fact]
    public void Commands_lists_every_command_without_a_project()
    {
        var (code, lines) = Run("--commands");

        Assert.Equal(0, code);
        Assert.Contains("scene set <scene> <entity> <component.value> <json>", lines);
        foreach (var command in CommandList.All)
        {
            Assert.Contains(command.Usage, lines);
            Assert.Contains(command.Summary, lines);
        }
    }

    [Fact]
    public void Describe_prints_the_open_scene_as_a_tree_with_components()
    {
        using var project = new TempProject();
        project.Write("yard", """
            {
              "entities": {
                "lamp": { "scene": "props/lamp", "transform": { "position": [1, 0, 2] } },
                "gate": {
                  "transform": {},
                  "opens": "key", // for now
                  "children": { "bell": {} },
                },
              },
            }
            """);
        project.Write("props/lamp", """{ "entities": {} }""");
        var output = new StringWriter { NewLine = "\n" };

        Assert.Equal(0, CommandLine.Run([project.Root, "--describe"], output));

        Assert.Equal("""
            yard
              gate: transform {}, opens "key"
                bell
              lamp: scene "props/lamp", transform {"position":[1,0,2]}

            """.ReplaceLineEndings("\n"), output.ToString());
    }

    [Fact]
    public void Describe_prints_what_is_wrong_with_the_files_and_where()
    {
        using var project = new TempProject();
        project.Write("yard", "{\n  \"entities\": {\n    \"lamp\": { \"scene\": \"props/lamp\" },\n    \"gate\": 4,\n  },\n}\n");

        var (code, lines) = Run(project.Root, "--describe");

        Assert.Equal(0, code);
        Assert.Contains("yard.json:3: \"lamp\" places props/lamp, which isn't among the scenes.", lines);
        Assert.Contains("yard.json:4: The entity \"gate\" must be an object of components.", lines);
    }

    [Fact]
    public void Describe_shows_what_the_commands_before_it_did()
    {
        using var project = CommandProject.Sample();

        var (_, lines) = Run(project.Root, "--do", "scene set crypt door locked true", "--describe");

        Assert.Equal(["crypt: door locked is true.", "crypt"], lines[..2]);
        Assert.Contains(lines, line => line.StartsWith("door: ", StringComparison.Ordinal) && line.Contains("locked true"));
    }

    [Fact]
    public void Describe_says_so_when_the_project_has_no_scenes()
    {
        using var project = new TempProject();

        Assert.Equal((0, "The project has no scenes yet."), Only(Run(project.Root, "--describe")));
    }

    [Fact]
    public void Says_what_is_missing_from_the_command_line()
    {
        using var project = CommandProject.Sample();
        string nowhere = Path.Combine(project.Root, "nowhere");

        Assert.Equal((1, "--do needs a command after it in quotes, such as --do \"undo\". --commands lists them."), Only(Run(project.Root, "--do")));
        Assert.Equal((1, "--as needs a name after it: who the commands are run for."), Only(Run(project.Root, "--as", "--do", "undo")));
        Assert.Equal((1, "--as needs a name after it: who the commands are run for."), Only(Run(project.Root, "--as", " ", "--do", "undo")));
        Assert.Equal((1, "Name the project first, such as SuperEditor samples/crypt --describe."), Only(Run("--do", "undo")));
        Assert.Equal((1, $"There's no file or folder {nowhere}."), Only(Run(nowhere, "--do", "undo")));
        Assert.False(Directory.Exists(project.State("")));
    }

    private static (int? ExitCode, string Line) Only((int? ExitCode, string[] Lines) run) => (run.ExitCode, Assert.Single(run.Lines));
}
