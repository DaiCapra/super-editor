using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Tests.Commands;

/// <summary>The commands that make prefabs, and those that settle what one place of a prefab changes.</summary>
public class PrefabCommandsTests() : ProjectTests(TempProject.With(("yard", Yard), ("props/lamp.prefab", Lamp)))
{
    private const string Lamp = """
        {
          "entities": {
            "post": {
              "transform": { "position": [0, 2, 0], "rotation": [0, 90, 0] },
              "model": "models/lamp.glb",
              "children": {
                "flame": { "transform": { "position": [0, 1, 0] }, "pointLight": { "range": 6 }, "watches": "post/glass" },
                "glass": { "transform": {}, "model": "models/glass.glb" },
              },
            },
          },
        }
        """;

    private const string Yard = """
        {
          "entities": {
            "left": {
              "prefab": "props/lamp",
              "transform": { "position": [3, 0, 0], "scale": 2 },
              "flame/pointLight": { "range": 9 },
              "glass": null,
              "children": { "hook": { "transform": {} } },
            },
            "right": { "prefab": "props/lamp", "transform": { "position": [-3, 0, 0] } },
          },
        }
        """;

    /// <summary>Everything in a scene as it's laid out, with what each entity has.</summary>
    private static SortedDictionary<string, string> Laid(TempProject project, string scene) => new(
        SceneSession.Start(project.FileOf(scene)).Whole!.Scene.All.ToDictionary(
            entity => WholeScene.PathOf(entity.Path),
            entity => string.Join(", ", entity.Components.OrderBy(one => one.Key, StringComparer.Ordinal).Select(one => $"{one.Key}: {JsonValues.OneLine(one.Value)}"))),
        StringComparer.Ordinal);

    private static IEnumerable<string> Places(TempProject project, string scene) => SceneSession.Start(project.FileOf(scene)).Placed
        .Select(placed => $"{WholeScene.PathOf(placed.Key)} {placed.World}").Order(StringComparer.Ordinal);

    /// <summary>Runs a command, and checks that one undo puts every file back.</summary>
    private string DoesAndUndoes(string command, Action check)
    {
        var before = Project.Files();
        string answer = Project.Commands().Does(command).Text;
        check();
        var after = Project.Files();
        Project.Commands().Does("undo");
        Assert.Equal(before, Project.Files());
        Project.Commands().Does("redo");
        Assert.Equal(after, Project.Files());
        return answer;
    }

    [Fact]
    public void Makes_a_prefab_with_one_entity_that_has_its_name() => DoesAndUndoes("prefab new props/candle", () =>
    {
        var top = Assert.Single(SceneSession.Start(Project.FileOf("props/candle.prefab")).Scene!.Entities);
        Assert.Equal("candle", top.Name);
        Assert.True(top.Has("transform"));
        Assert.False(File.Exists(Project.FileOf("props/candle")));
    });

    [Fact]
    public void A_variant_follows_what_it_is_made_of_but_for_what_it_changes()
    {
        Project.Commands().Does("prefab variant props/lamp props/lamp-blue");
        Project.Commands().Does("scene set props/lamp-blue.prefab lamp-blue flame/pointLight.range 20");
        Project.Commands().Does("scene set props/lamp.prefab post model \"models/new.glb\"");
        Project.Commands().Does("scene set props/lamp.prefab post/flame pointLight.range 7");
        Project.Commands().Does("scene place yard props/lamp-blue.prefab blue");

        var laid = Laid(Project, "yard");
        Assert.Contains("model: \"models/new.glb\"", laid["blue"]);
        Assert.Contains("\"range\":20", laid["blue/flame"]);
        Assert.Contains("\"range\":7", laid["right/flame"]);
    }

    [Fact]
    public void Turns_a_scene_into_a_prefab_wherever_it_is_placed_and_everything_stays_where_it_is()
    {
        Project.Write("props/pair", """
            {
              // Two of them.
              "entities": {
                "near": { "transform": { "position": [1, 0, 0] }, "watches": "far" },
                "far": { "transform": { "position": [2, 0, 0] } },
              },
            }
            """);
        Project.Write("hall", """{ "entities": { "desk": { "scene": "props/pair", "transform": { "position": [0, 0, 5] }, "near/transform": { "position": [1, 1, 0] } } } }""");
        string[] before = [.. Places(Project, "hall")];

        string answer = DoesAndUndoes("prefab convert props/pair", () =>
        {
            Assert.False(File.Exists(Project.FileOf("props/pair")));
            Assert.Equal("""{ "entities": { "desk": { "prefab": "props/pair", "transform": { "position": [0, 0, 5] }, "near/transform": { "position": [1, 1, 0] } } } }""", Project.Read("hall"));
            Assert.Equal(before, Places(Project, "hall"));
            var prefab = SceneSession.Start(Project.FileOf("props/pair.prefab"));
            Assert.Empty(prefab.Problems);
            Assert.Equal(["pair", "pair/near", "pair/far"], prefab.Scene!.All.Select(entity => entity.Path));
            Assert.Equal("\"pair/far\"", prefab.Scene.Find("pair/near")!.Components["watches"].GetRawText());
            Assert.Contains("// Two of them.", Project.Read("props/pair.prefab"));
        });

        Assert.Equal("The scene props/pair is the prefab props/pair.prefab now, in content/prefabs/props/pair.prefab, and hall places that. Its 2 entities are under a new one, pair, as a prefab has one at its top.", answer);
    }

    [Theory]
    [InlineData("prefab convert props/lamp.prefab", "props/lamp.prefab is a prefab already.")]
    [InlineData("prefab convert hall", "desk places the scene yard, and a prefab can only have other prefabs placed in it. Make that one a prefab first, with prefab convert yard.")]
    [InlineData("prefab convert empty", "empty has no entities, and a prefab has one at its top. Add one first.")]
    [InlineData("scene revert yard right", "yard: right changes nothing of what it places, so there's nothing to put back.")]
    [InlineData("scene unpack yard left/hook", "yard: left/hook places no scene and no prefab.")]
    [InlineData("scene replace yard right props/lamp.prefab", "yard: right places props/lamp.prefab already.")]
    public void Refuses_with_why_and_changes_nothing(string command, string why)
    {
        Project.Write("hall", """{ "entities": { "desk": { "scene": "yard" } } }""");
        Project.Write("empty", """{ "entities": {} }""");

        Project.RefusesAndChangesNothing(command, why);
    }

    [Fact]
    public void Puts_everything_back_but_where_it_stands() => DoesAndUndoes("scene revert yard left", () =>
    {
        var left = SceneSession.Start(Project.FileOf("yard")).Scene!.Find("left")!;
        Assert.Empty(PlacedChanges.Of(left));
        Assert.Equal("""{"position":[3,0,0]}""", JsonValues.OneLine(left.Components["transform"]));
        Assert.Equal(["hook"], left.Children.Select(child => child.Name));
        Assert.Contains("\"range\":6", Laid(Project, "yard")["left/flame"]);
    });

    [Fact]
    public void Applies_all_that_can_go_there_everywhere_it_is_placed()
    {
        string answer = DoesAndUndoes("scene apply yard left", () =>
        {
            Assert.Contains("\"range\":9", Laid(Project, "yard")["right/flame"]);
            Assert.DoesNotContain("flame/pointLight", Project.Read("yard"));
        });

        Assert.Contains("This stayed where it is:", answer);
        Assert.Contains("glass", answer);
    }

    [Fact]
    public void Places_something_else_with_the_changes_that_fit_it()
    {
        Project.Write("props/lantern.prefab", """{ "entities": { "lantern": { "transform": {}, "children": { "flame": { "transform": {}, "pointLight": { "range": 2 } } } } } }""");

        DoesAndUndoes("scene replace yard left props/lantern.prefab", () =>
        {
            var left = SceneSession.Start(Project.FileOf("yard")).Scene!.Find("left")!;
            Assert.Equal("props/lantern.prefab", left.PlacedScene);
            Assert.Equal(["transform", "flame/pointLight"], left.Components.Keys);
            Assert.Contains("\"range\":9", Laid(Project, "yard")["left/flame"]);
        });
    }

    [Fact]
    public void Unpacks_a_place_so_that_it_looks_the_same_and_follows_nothing()
    {
        var before = Laid(Project, "yard");
        string[] places = [.. Places(Project, "yard")];

        DoesAndUndoes("scene unpack yard left", () =>
        {
            var left = SceneSession.Start(Project.FileOf("yard")).Scene!.Find("left")!;
            Assert.Null(left.PlacedScene);
            Assert.Equal(["flame", "hook"], left.Children.Select(child => child.Name).Order(StringComparer.Ordinal));
            Assert.Equal(places, Places(Project, "yard"));
            Assert.Equal(before["left/flame"], Laid(Project, "yard")["left/flame"].Replace("left/glass", "post/glass"));
        });

        // Every line of it stands as far in as one that was written there.
        Assert.Equal("""
                "left": {
                  "transform": { "position": [3, 0, 0], "rotation": [0, 90, 0], "scale": 2 },
                  "model": "models/lamp.glb",
                  "children": {
                    "flame": { "transform": { "position": [0, 1, 0] }, "pointLight": { "range": 9 }, "watches": "left/glass" },
                    "hook": { "transform": {} },
                  },
                },

            """.TrimEnd('\n'), string.Join('\n', Project.Read("yard").Split('\n').SkipWhile(line => !line.Contains("\"left\"")).TakeWhile(line => !line.Contains("\"right\""))));
    }

    [Fact]
    public void A_prefab_has_one_entity_at_its_top_and_no_scene_in_it()
    {
        Project.RefusesAndChangesNothing("scene add props/lamp.prefab other", "props/lamp.prefab is a prefab, which has one entity at its top, and that's post. Put other under it, as post/other.");
        Project.RefusesAndChangesNothing("scene place props/lamp.prefab yard post/yard", "props/lamp.prefab is a prefab, which can only have other prefabs placed in it, and yard is a scene. prefab convert makes it one.");
        Project.RefusesAndChangesNothing("scene remove props/lamp.prefab post", "post is the one entity at the top of the prefab props/lamp.prefab, which can't be without it.");
    }
}
