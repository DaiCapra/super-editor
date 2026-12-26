namespace SuperEditor.Tests.Commands;

/// <summary>An entity of a placed scene that gets another path is followed by the scenes that place that scene.</summary>
public class ScenePlacedFollowTests() : ProjectTests(TempProject.With(("crypt", Crypt), ("props/torch", Torch), ("props/pair", Pair), ("level", Level)))
{
    /// <summary>One entity at its top, so paths into it count from under that.</summary>
    private const string Torch = """
        {
          "entities": {
            "torch": {
              "children": {
                "flame": { "pointLight": { "range": 6 }, "children": { "spark": {} } },
              },
            },
          },
        }

        """;

    /// <summary>Two at its top, so paths into it start with one of them.</summary>
    private const string Pair = """
        { "entities": { "left": { "children": { "eye": {} } }, "right": {} } }

        """;

    private const string Crypt = """
        {
          "entities": {
            "lamp": {
              "scene": "props/torch",
              "flame/pointLight": { "range": 9 }, // brighter here
              "flame/spark/hidden": {},
            },
            "lever": { "opens": "lamp/flame", "lights": ["lamp/flame/spark", "twins/left/eye"] },
            "twins": { "scene": "props/pair", "left/eye/hidden": {} },
          },
        }

        """;

    /// <summary>Places the crypt, which places the torch.</summary>
    private const string Level = """
        { "entities": { "rooms": { "children": { "first": { "scene": "crypt", "lamp/flame/pointLight": { "range": 2 }, "opens": "rooms/first/lamp/flame" } } } } }

        """;

    [Fact]
    public void A_rename_in_a_placed_scene_is_followed_where_it_is_placed_and_where_that_is_placed()
    {
        string answer = Project.Commands().Does("scene rename props/torch torch/flame fire").Text;

        Assert.Equal(
            "props/torch: torch/flame is torch/fire now. Where props/torch is placed, crypt lamp flame/pointLight, crypt lamp flame/spark/hidden, crypt lever opens, crypt lever lights, "
            + "level rooms/first lamp/flame/pointLight and level rooms/first opens follow it.",
            answer);
        Assert.Equal(Torch.Replace("\"flame\"", "\"fire\""), Project.Read("props/torch"));
        Assert.Equal(
            Crypt.Replace("\"flame/pointLight\"", "\"fire/pointLight\"").Replace("\"flame/spark/hidden\"", "\"fire/spark/hidden\"").Replace("lamp/flame", "lamp/fire"),
            Project.Read("crypt"));
        Assert.Equal(Level.Replace("lamp/flame", "lamp/fire"), Project.Read("level"));
    }

    [Fact]
    public void A_rename_under_one_of_several_top_entities_is_followed_by_its_whole_path()
    {
        string answer = Project.Commands().Does("scene rename props/pair left/eye lens").Text;

        Assert.Equal("props/pair: left/eye is left/lens now. Where props/pair is placed, crypt twins left/eye/hidden and crypt lever lights follow it.", answer);
        Assert.Equal(Crypt.Replace("left/eye", "left/lens"), Project.Read("crypt"));
    }

    [Fact]
    public void What_a_placing_takes_out_is_followed_and_a_component_of_the_same_name_is_not()
    {
        const string Dark = """
            {
              "entities": {
                "bare": { "scene": "props/torch", "flame/spark": null },
                "dark": { "scene": "props/torch", "flame": null, "flames": null },
                "odd": { "scene": "props/torch", "flame": { "range": 3 }, "flame/pointLight": null },
              },
            }

            """;
        Project.Write("dark", Dark);

        string answer = Project.Commands().Does("scene rename props/torch torch/flame fire").Text;

        Assert.EndsWith(", dark bare flame/spark, dark dark flame and dark odd flame/pointLight follow it.", answer);
        Assert.Equal(
            Dark.Replace("\"flame/", "\"fire/").Replace("\"flame\": null", "\"fire\": null"),
            Project.Read("dark"));
    }

    [Fact]
    public void Renaming_the_one_top_entity_of_a_placed_scene_changes_no_other_scene()
    {
        string answer = Project.Commands().Does("scene rename props/torch torch stick").Text;

        Assert.Equal("props/torch: torch is stick now.", answer);
        Assert.Equal(Crypt, Project.Read("crypt"));
        Assert.Equal(Level, Project.Read("level"));
    }

    [Fact]
    public void One_undo_takes_the_rename_back_in_every_scene()
    {
        Project.Commands().Does("scene rename props/torch torch/flame fire");

        Project.Commands().Does("undo");

        Assert.Equal(Torch, Project.Read("props/torch"));
        Assert.Equal(Crypt, Project.Read("crypt"));
        Assert.Equal(Level, Project.Read("level"));
    }

    [Fact]
    public void A_move_in_a_placed_scene_is_followed_too()
    {
        Project.Commands().Does("scene add props/torch torch/holder");

        Project.Commands().Does("scene move props/torch torch/flame torch/holder");

        Assert.Contains("\"holder/flame/pointLight\": { \"range\": 9 }, // brighter here", Project.Read("crypt"));
        Assert.Contains("\"opens\": \"lamp/holder/flame\"", Project.Read("crypt"));
        Assert.Contains("\"lamp/holder/flame/pointLight\"", Project.Read("level"));
    }
}
