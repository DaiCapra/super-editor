using System.Text;
using Super;
using SuperEditor.Play;
using SuperEditor.Tests.Play;

namespace SuperEditor.Tests.Properties;

/// <summary>What a check found wrong with an entity, shown where it is in the properties, after the game printed what each test says.</summary>
public class EntityProblemTests
{
    private const string Yard = """
        {
          "entities": {
            "door": {
              "model": { "value": "models/door.glb", "opacity": "half" },
              "transform": { "position": [0, 0], "roll": 3 },
              "odd": 4,
              "static": {},
              "children": { "handle": { "model": 4 } }
            },
            "crate": { "model": "models/crate.glb" }
          }
        }
        """;

    private readonly FakePrograms _programs = new();

    [Fact]
    public void A_mistake_shows_at_its_field_with_the_command_that_fixes_it()
    {
        using var host = Checked("door", "door model.opacity must be a number", "    fix: scene set yard door model.opacity 0.5");
        Assert.True(host.Has("refused:model.opacity"));
        Assert.True(host.Shows("door model.opacity must be a number"));
        Assert.False(host.Has("entity-problems"));

        // Folded away, it shows on the component.
        host.Click("fold:model");
        Assert.True(host.Has("refused:model"));
        host.Click("fold:model");

        host.Click("fix:model.opacity");

        Assert.Contains("\"opacity\": 0.5", host.Project.Read("yard"));
        Until(host, () => !host.Has("refused:model.opacity"), "the problem to go");
        Until(host, () => _programs.Started.Count == 3, "the content to be checked again");
    }

    [Fact]
    public void One_that_no_field_shows_is_under_its_component_or_at_the_top()
    {
        using var host = Checked(
            "door",
            "door transform.position must be a list of three numbers, such as [1, 0, 2]",
            "door transform.roll is not a field of Transform",
            "door static: it can't be that",
            "door odd is not a component scene files can write",
            "door is there twice");

        Assert.True(host.Has("refused:transform.position"));
        Assert.True(host.Has("refused:transform"));
        Assert.True(host.Shows("door transform.roll is not a field of Transform"));
        Assert.True(host.Has("refused:static"));
        Assert.True(host.Has("entity-problems"));
        Assert.True(host.Shows("door odd is not a component scene files can write"));
        Assert.True(host.Shows("door is there twice"));
    }

    [Fact]
    public void Another_entity_shows_only_its_own_and_several_show_all_of_theirs()
    {
        using var host = Checked("crate", "door model.opacity must be a number", "door/handle model must be text");
        Assert.False(host.Has("refused:model") || host.Has("refused:model.opacity") || host.Has("entity-problems"));

        host.Session.Select("door/handle");
        host.Run.Ticks(2);
        Assert.True(host.Has("refused:model"));
        Assert.True(host.Shows("door/handle model must be text"));

        host.Session.SelectSeveral(["door", "door/handle"]);
        host.Run.Ticks(2);
        Assert.True(host.Has("entity-problems"));
        Assert.True(host.Shows("door model.opacity must be a number"));
        Assert.True(host.Shows("door/handle model must be text"));
    }

    [Fact]
    public void It_goes_once_the_entity_is_changed_and_is_back_when_that_is_undone()
    {
        using var host = Checked("door", "door model.opacity must be a number");

        host.Click("remove-component:static");
        host.Run.Ticks(20);
        Assert.False(host.Has("refused:model.opacity"));

        host.PressWithControl(Key.Z);
        host.Run.Ticks(20);
        Assert.True(host.Has("refused:model.opacity"));
    }

    /// <summary>The editor on an entity after a check. What stands in for the game printed this of the yard's file.</summary>
    private PropertiesHost Checked(string selected, params string[] printed)
    {
        var project = TempProject.Yard(Yard);
        project.WriteFile(PropertiesHost.SchemaFile, PropertiesHost.Schema);
        project.WriteFile("launcher.json", """{ "name": "Yard", "gameProject": "src/Yard/Yard.csproj" }""");
        project.WriteFile("src/Yard/Yard.csproj", "<Project />");
        var play = GamePlay.For(project.Root, _programs, Path.Combine(project.Root, "editor-state"));
        Assert.Null(play.Unavailable);
        var host = new PropertiesHost(project, Editor.Start(project.Open(selected), play));

        host.Game.Commands.Run("check");
        Until(host, () => _programs.Started.Count == 1, "the build to start");
        string exe = project.WriteFile(play.Profile!.Exe(GameBuild.Configuration), "");
        byte[] super = [.. Encoding.Unicode.GetBytes("--check-content"), .. Encoding.UTF8.GetBytes("SceneComponentAttribute")];
        File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(exe)!, "Super.dll"), super);
        _programs.Last.Exit(0);
        Until(host, () => _programs.Started.Count == 2, "the game to start");
        foreach (string line in printed)
        {
            _programs.Last.Say(line.StartsWith(' ') ? line : $"scenes/yard.scene:9: {line}");
        }

        _programs.Last.Exit(1);
        Until(host, () => !host.Game.Check.Running, "the check to end");
        host.Run.Ticks(2);
        return host;
    }

    private static void Until(PropertiesHost host, Func<bool> done, string what) =>
        TempGame.Until(host.Run.Service<GamePlay>(), done, what, () => host.Run.Ticks(1));
}
