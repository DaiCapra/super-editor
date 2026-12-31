using Super;
using Super.Testing;
using Super.Ui;
using SuperEditor.Forms;
using SuperEditor.Hierarchy;
using SuperEditor.Tests.Properties;

namespace SuperEditor.Tests.Live;

/// <summary>The hierarchy and the properties of an open scene while its game runs, with entities of the game's own among the scene's.</summary>
public class LiveHierarchyTests
{
    private const string Yard = """
        {
          "entities": {
            "cart": { "transform": { "position": [1, 0, 0] }, "children": { "crate": { "transform": {} } } },
            "lamp": { "transform": { "position": [5, 0, 0], "scale": 2 }, "pointLight": { "color": [1, 1, 1], "range": 10 } },
            "torch": { "scene": "props/lamp", "transform": {}, "flame/pointLight": { "range": 7 } },
          },
        }
        """;

    /// <summary>A goblin rides on the cart and holds a club, another stands on its own, and a spark is on the lamp.</summary>
    private static readonly string[] Told =
    [
        "spawn #1.0 yard cart", At("#1.0", "[1,0,0]"),
        "spawn #2.0 yard cart/crate", At("#2.0", "[0,0,0]"), Under("#2.0", "#1.0"),
        "spawn #3.0 yard lamp", """set #3.0 transform {"position":[5,0,0],"rotation":[0,0,0],"scale":2}""", Light("#3.0", 10),
        "spawn #4.0 yard torch", At("#4.0", "[0,0,0]"),
        "spawn #5.0 yard torch/flame", At("#5.0", "[0,0,0]"), Under("#5.0", "#4.0"), Light("#5.0", 7),
        "spawn #6.0", At("#6.0", "[0,1,0]"), Model("#6.0", "goblin"), Under("#6.0", "#1.0"),
        "spawn #7.0", Model("#7.0", "club"), Under("#7.0", "#6.0"),
        "spawn #8.0", Model("#8.0", "boss"),
        "spawn #9.0", Model("#9.0", "spark"), Under("#9.0", "#3.0"),
    ];

    private static string At(string id, string position) => $$"""set {{id}} transform {"position":{{position}},"rotation":[0,0,0],"scale":1}""";

    private static string Under(string id, string parent) => $$"""set {{id}} parent {"value":"{{parent}}"}""";

    private static string Model(string id, string name) => $$"""set {{id}} model {"value":"models/{{name}}.glb"}""";

    private static string Light(string id, int range) => $$"""set {{id}} pointLight {"color":[1,1,1],"range":{{range}}}""";

    private sealed class Host : IDisposable
    {
        private int _tick = 10;

        public Host()
        {
            Project = TempProject.YardWithLamp(Yard);
            Project.WriteFile(PropertiesHost.SchemaFile, PropertiesHost.Schema.Replace("\"range\": { \"type\": \"number\" }", "\"range\": { \"type\": \"number\", \"maximum\": 20 }"));
            Session = Project.Open();
            Run = Editor.Start(Session, Game.Play);
            Game.Start(Step);
            Game.Tell(1, Step, Told);
            Run.Ticks(2);
        }

        public FakeLinkedGame Game { get; } = new();

        public TempProject Project { get; }

        public SceneSession Session { get; }

        public HeadlessRun<EditorGame> Run { get; }

        /// <summary>The rows that show, from the top down, by name and with two spaces for each step in. The arrows are texts of one letter.</summary>
        public string[] Rows => [.. Names().OrderBy(row => row.Y).Select(row => row.Text)];

        public string Badge
        {
            get
            {
                var badge = Run.FrameOf("scene-badge");
                return Assert.Single(Run.ShownText, text => badge.Contains(text.Frame.Middle.X, text.Frame.Middle.Y)).Text;
            }
        }

        public void Click(string row)
        {
            Run.Click(HierarchyPanel.RowId(row));
            Run.Ticks(2);
        }

        public void Press(Key key)
        {
            Run.Press(key);
            Run.Ticks(2);
        }

        /// <summary>Picks "Keep from game" in the menu of an entity.</summary>
        public void Ask(string key)
        {
            Run.Click(HierarchyPanel.RowId(key), MouseButton.Right);
            Run.PickItem("Keep from game");
            Run.Ticks(2);
        }

        public void Answer(string button)
        {
            Run.ClickAt(Run.Elements.Single(element => element.Role == UiRole.Button && element.Label == button).Frame.Middle);
            Run.Ticks(2);
        }

        public void Say(params string[] lines)
        {
            _tick++;
            Game.Say([.. lines, $"tick {_tick}"]);
            Game.Until(() => Game.Play.Live.World.Tick == _tick, "the game's next tick", Step);
            Run.Ticks(2);
        }

        /// <summary>What's said beside a field of what the game has for it, or null when nothing is.</summary>
        public string? Now(string field)
        {
            string id = FieldRow.InGameId(field);
            if (!Run.Has(id))
            {
                return null;
            }

            var frame = Run.FrameOf(id);
            return Assert.Single(Run.ShownText, text => frame.Contains(text.Frame.Middle.X, text.Frame.Middle.Y)).Text;
        }

        public void Dispose()
        {
            Run.Dispose();
            Game.Dispose();
            Project.Dispose();
        }

        private void Step() => Run.Ticks(1);

        private IEnumerable<(string Text, float Y)> Names()
        {
            var tree = Run.FrameOf("hierarchy");
            var names = Run.ShownText.Where(text => tree.Contains(text.Frame.Middle.X, text.Frame.Middle.Y) && text.Text is not ("props/lamp" or "Search") && text.Text.Length > 1).ToList();
            float left = names.Min(text => text.Frame.X);
            return names.Select(text => (new string(' ', (int)MathF.Round((text.Frame.X - left) / 7f)) + text.Text, text.Frame.Y));
        }
    }

    [Fact]
    public void Shows_the_entities_the_game_made_under_their_parents_after_the_scenes_own_until_they_are_gone()
    {
        using var host = new Host();
        Assert.Equal(["cart", "  crate", "  goblin", "    club", "lamp", "  spark", "torch", "boss"], host.Rows);

        host.Say("destroy #6.0", "destroy #7.0");
        Assert.Equal(["cart", "  crate", "lamp", "  spark", "torch", "boss"], host.Rows);

        host.Game.HangUp();
        host.Game.Until(() => !host.Game.Play.Live.Linked, "the end of the game", () => host.Run.Ticks(1));
        host.Run.Ticks(2);
        Assert.Equal(["cart", "  crate", "lamp", "torch"], host.Rows);
    }

    [Fact]
    public void Keeps_the_game_in_view_for_its_own_entities_and_for_the_scenes()
    {
        using var host = new Host();
        host.Session.Select("lamp");
        host.Run.Ticks(2);
        Assert.Equal(("Live", "#3.0"), (host.Badge, host.Run.Game.Live.Selected));

        host.Click("#8.0");
        Assert.Equal("Live", host.Badge);
        Assert.Null(host.Session.Selected);
        Assert.Equal("models/boss.glb", host.Run.Element("edit:model.value").Value);
        Assert.True(host.Run.Element(HierarchyPanel.RowId("#8.0")).Checked);
        Assert.False(host.Run.Element(HierarchyPanel.RowId("lamp")).Checked);

        host.Click("lamp");
        Assert.Equal(("Live", "#3.0"), (host.Badge, host.Run.Game.Live.Selected));
        Assert.Equal("10", host.Run.Element("edit:pointLight.range").Value);
        Assert.False(host.Run.Element(HierarchyPanel.RowId("#8.0")).Checked);
    }

    [Fact]
    public void Goes_through_all_rows_with_the_arrow_keys()
    {
        using var host = new Host();
        var live = host.Run.Game.Live;
        host.Click("cart/crate");

        host.Press(Key.Down);
        Assert.Equal("#6.0", live.Selected);
        host.Press(Key.Down);
        Assert.Equal("#7.0", live.Selected);
        host.Press(Key.Down);
        Assert.Equal(("lamp", "#3.0"), (host.Session.Selected, live.Selected));

        // The lamp has nothing under it but what the game made.
        host.Press(Key.Left);
        Assert.Equal(["cart", "  crate", "  goblin", "    club", "lamp", "torch", "boss"], host.Rows);
        host.Press(Key.Right);
        host.Press(Key.Right);
        Assert.Equal("#9.0", live.Selected);
        host.Press(Key.Left);
        Assert.Equal("lamp", host.Session.Selected);

        host.Press(Key.Up);
        host.Press(Key.Up);
        Assert.Equal("#6.0", live.Selected);
        host.Press(Key.Left);
        Assert.Equal(["cart", "  crate", "  goblin", "lamp", "  spark", "torch", "boss"], host.Rows);
        host.Press(Key.Left);
        Assert.Equal("cart", host.Session.Selected);
        host.Click("#8.0");
        host.Press(Key.Escape);
        Assert.Equal((null, null), (host.Session.Selected, live.Selected));
    }

    [Fact]
    public void Opens_the_scenes_entity_that_one_picked_elsewhere_is_under()
    {
        using var host = new Host();
        host.Session.Toggle("cart");
        host.Run.Ticks(2);
        Assert.Equal(["cart", "lamp", "  spark", "torch", "boss"], host.Rows);

        host.Run.Game.Live.Select("#7.0", reveal: true);
        host.Run.Ticks(2);

        Assert.True(host.Run.Element(HierarchyPanel.RowId("#7.0")).Checked);
    }

    [Fact]
    public void Says_what_the_game_has_now_beside_the_saved_value_and_saves_what_is_typed()
    {
        using var host = new Host();
        host.Click("lamp");
        Assert.Null(host.Now("pointLight.range"));
        Assert.Null(host.Now("transform.position"));
        Assert.Null(host.Now("transform.scale"));

        host.Say(Light("#3.0", 4), """set #3.0 transform {"position":[5.126,0,-2],"rotation":[0,360,0],"scale":2}""");
        Assert.Equal("10", host.Run.Element("edit:pointLight.range").Value);
        Assert.Equal("now 4", host.Now("pointLight.range"));
        Assert.Equal("now 5.13, 0, -2", host.Now("transform.position"));
        Assert.Null(host.Now("transform.rotation"));
        Assert.Null(host.Now("transform.scale"));
        var (range, now) = (host.Run.FrameOf("edit:pointLight.range"), host.Run.FrameOf(FieldRow.InGameId("pointLight.range")));
        var panel = host.Run.FrameOf("properties");
        Assert.True(range.Right <= now.X && now.Right <= panel.Right, "It's beside the number, and all of it shows.");

        host.Run.Click("edit:pointLight.range");
        host.Run.PressWith(Key.LeftControl, Key.A);
        host.Run.Type("6");
        host.Run.Press(Key.Enter);
        host.Run.Ticks(2);
        Assert.Contains("\"range\": 6", host.Project.Read("yard"));
        Assert.Equal("now 4", host.Now("pointLight.range"));

        host.Say(Light("#3.0", 6));
        Assert.Null(host.Now("pointLight.range"));
    }

    [Fact]
    public void Says_what_the_game_has_now_inside_a_placed_scene()
    {
        using var host = new Host();
        host.Click("torch");
        Assert.Null(host.Now("flame/pointLight.range"));

        host.Say(Light("#5.0", 3));

        Assert.Equal("now 3", host.Now("flame/pointLight.range"));
    }

    [Fact]
    public void A_click_on_what_the_game_has_now_keeps_that_in_the_file_as_one_step()
    {
        using var host = new Host();
        host.Click("lamp");
        host.Say(Light("#3.0", 4), """set #3.0 transform {"position":[5.1260004,0,-2],"rotation":[0,0,0],"scale":3}""");
        string before = host.Project.Read("yard");

        host.Run.Click(FieldRow.InGameId("pointLight.range"));
        host.Run.Ticks(2);
        Assert.Equal(before.Replace("\"range\": 10", "\"range\": 4"), host.Project.Read("yard"));
        Assert.Equal("4", host.Run.Element("edit:pointLight.range").Value);
        Assert.Null(host.Now("pointLight.range"));

        host.Run.PressWith(Key.LeftControl, Key.Z);
        host.Run.Ticks(2);
        Assert.Equal(before, host.Project.Read("yard"));

        // A place loses the digits that are only there because the game counts in floats.
        host.Run.Click(FieldRow.InGameId("transform.position"));
        host.Run.Click(FieldRow.InGameId("transform.scale"));
        host.Run.Ticks(2);
        Assert.Equal(before.Replace("[5, 0, 0], \"scale\": 2", "[5.126, 0, -2], \"scale\": 3"), host.Project.Read("yard"));
    }

    [Fact]
    public void What_is_typed_in_a_field_is_given_up_when_what_the_game_has_is_kept()
    {
        using var host = new Host();
        host.Click("lamp");
        host.Say(Light("#3.0", 4));
        string before = host.Project.Read("yard");
        host.Run.Click("edit:pointLight.range");
        host.Run.PressWith(Key.LeftControl, Key.A);
        host.Run.Type("6");

        host.Run.Click(FieldRow.InGameId("pointLight.range"));
        host.Run.Ticks(2);
        Assert.Contains("\"range\": 4", host.Project.Read("yard"));

        host.Run.PressWith(Key.LeftControl, Key.Z);
        host.Run.Ticks(2);
        Assert.Equal(before, host.Project.Read("yard"));
    }

    [Fact]
    public void Only_says_what_the_game_has_when_the_file_can_not_have_it()
    {
        using var host = new Host();
        host.Click("lamp");
        host.Say(Light("#3.0", 4), At("#3.0", "[6,0,0]"));
        Assert.Equal(["Keep 1, 1, 1", "Keep 4", "Keep 6, 0, 0"], Kept());

        // The field takes 20 at most, and the place counts from the cart now.
        host.Say(Light("#3.0", 50), Under("#3.0", "#1.0"));
        Assert.Equal(("now 50", "now 6, 0, 0"), (host.Now("pointLight.range"), host.Now("transform.position")));
        Assert.Empty(Kept());

        string[] Kept() => [.. host.Run.Elements.Where(element => element.Role == UiRole.Button && element.Label.StartsWith("Keep ", StringComparison.Ordinal)).Select(element => element.Label).Order(StringComparer.Ordinal)];
    }

    [Fact]
    public void Keeps_all_that_the_game_has_for_an_entity_after_showing_it()
    {
        using var host = new Host();
        string before = host.Project.Read("yard");
        host.Say(Light("#3.0", 4), """set #3.0 transform {"position":[6,0,0],"rotation":[0,0,0],"scale":2}""");

        host.Ask("lamp");
        var dialog = Assert.Single(host.Run.Elements, element => element.Role == UiRole.Dialog);
        Assert.Equal("Keep these from the game for lamp?", dialog.Label);
        Assert.Equal(["pointLight.range: 10 \u2192 4", "transform.position: 5, 0, 0 \u2192 6, 0, 0"], dialog.Value!.Split('\n').Order(StringComparer.Ordinal));
        Assert.Equal(before, host.Project.Read("yard"));

        // The game goes on, and what was shown is what's kept.
        host.Say(Light("#3.0", 3));
        host.Answer("Keep");
        Assert.Equal(before.Replace("[5, 0, 0]", "[6, 0, 0]").Replace("\"range\": 10", "\"range\": 4"), host.Project.Read("yard"));
        Assert.DoesNotContain(host.Run.Elements, element => element.Role == UiRole.Dialog);

        host.Run.PressWith(Key.LeftControl, Key.Z);
        host.Run.Ticks(2);
        Assert.Equal(before, host.Project.Read("yard"));
    }

    [Fact]
    public void Escape_keeps_nothing_and_leaves_the_entity_selected()
    {
        using var host = new Host();
        host.Click("lamp");
        host.Say(Light("#3.0", 4));
        string before = host.Project.Read("yard");

        host.Ask("lamp");
        host.Press(Key.Escape);

        Assert.DoesNotContain(host.Run.Elements, element => element.Role == UiRole.Dialog);
        Assert.Equal((before, "lamp"), (host.Project.Read("yard"), host.Session.Selected));
    }

    [Fact]
    public void Keeps_what_the_game_has_inside_a_placed_scene_for_that_place()
    {
        using var host = new Host();
        string before = host.Project.Read("yard");
        host.Session.Toggle("torch");
        host.Say(Light("#5.0", 3), At("#5.0", "[0,1,0]"));

        host.Ask("torch//flame");
        host.Answer("Keep");

        Assert.Equal(before.Replace("\"range\": 7", "\"range\": 3, \"color\": [1, 1, 1]"), host.Project.Read("yard"));
    }

    [Fact]
    public void Says_when_there_is_nothing_to_keep_and_does_not_offer_it_for_what_the_game_has_not()
    {
        using var host = new Host();
        host.Ask("lamp");
        Assert.Equal("Nothing to keep for lamp", Assert.Single(host.Run.Elements, element => element.Role == UiRole.Dialog).Label);
        host.Answer("OK");

        host.Say("destroy #3.0");
        host.Run.Click(HierarchyPanel.RowId("lamp"), MouseButton.Right);
        string[] items = [.. host.Run.Elements.Where(element => element.Role == UiRole.MenuItem).Select(element => element.Label)];
        Assert.Contains("Rename", items);
        Assert.DoesNotContain("Keep from game", items);
    }

    [Fact]
    public void Adds_what_the_game_made_to_the_scene_under_the_same_parent_and_selects_it()
    {
        using var host = new Host();
        host.Game.Answer("capture #6.0", """scene #6.0 {"entities":{"goblin":{"transform":{"position":[0,1,0]},"model":"models/goblin.glb"}}}""", "ok 2");

        host.Run.Click(HierarchyPanel.RowId("#6.0"), MouseButton.Right);
        host.Run.PickItem("Add to scene");
        host.Run.Ticks(2);

        Assert.Equal("cart/goblin", host.Session.Selected);
        var goblin = host.Session.Scene!.Find("cart/goblin")!;
        Assert.Equal(["model", "transform"], goblin.Components.Keys.Order(StringComparer.Ordinal));

        // The game sent it once and has another request behind it: the file it's in now. The next of that name gets another.
        host.Game.Answer("capture #6.0", """scene #6.0 {"entities":{"goblin":{}}}""", "ok 4");
        host.Run.Click(HierarchyPanel.RowId("#6.0"), MouseButton.Right);
        host.Run.PickItem("Add to scene");
        host.Run.Ticks(2);
        Assert.Equal("cart/goblin-2", host.Session.Selected);
    }

    [Fact]
    public void Opens_the_scene_that_an_entity_is_from_with_it_selected()
    {
        using var host = new Host();
        host.Project.Write("cellar", """{ "entities": { "shelf": { "scene": "props/lamp" }, "box": { "transform": {} } } }""");
        host.Session.RefreshNames();
        host.Say("spawn #20.0 cellar shelf", At("#20.0", "[0,0,0]"), "spawn #21.0 cellar shelf/flame", At("#21.0", "[0,0,0]"), Under("#21.0", "#20.0"), "spawn #22.0 attic beam");
        host.Click("#22.0");
        Assert.False(host.Run.Has("live-open"));
        host.Click("#8.0");
        Assert.False(host.Run.Has("live-open"));

        host.Click("#21.0");
        host.Run.Click("live-open");
        host.Run.Ticks(2);

        Assert.Equal("cellar", host.Session.Name);
        Assert.Equal("shelf//flame", host.Session.Selected);
        Assert.False(host.Run.Has("live-open"));
        Assert.True(host.Run.Element(HierarchyPanel.RowId("shelf//flame")).Checked);
    }

    [Fact]
    public void Does_not_add_what_is_under_another_of_the_games_own()
    {
        using var host = new Host();

        host.Run.Click(HierarchyPanel.RowId("#7.0"), MouseButton.Right);

        Assert.True(host.Run.Elements.Single(element => element.Role == UiRole.MenuItem && element.Label == "Add to scene").Disabled);
    }

    /// <summary>The game makes an entity anew when it takes in a changed file.</summary>
    [Fact]
    public void Keeps_the_scenes_entity_selected_in_the_game_when_that_makes_it_anew()
    {
        using var host = new Host();
        host.Click("lamp");
        Assert.Equal(("Live", "#3.0"), (host.Badge, host.Run.Game.Live.Selected));

        host.Say("destroy #3.0", "spawn #3.1 yard lamp", At("#3.1", "[5,0,0]"), Light("#3.1", 2));

        Assert.Equal(("lamp", "#3.1"), (host.Session.Selected, host.Run.Game.Live.Selected));
        Assert.Equal("now 2", host.Now("pointLight.range"));
    }
}
