using System.Numerics;
using Super;
using SuperEditor.Browser;
using SuperEditor.Docking;
using SuperEditor.Hierarchy;
using SuperEditor.SceneView;
using SuperEditor.Tests.Commands;
using SuperEditor.Tests.Records;
using static SuperEditor.Tests.Vectors;

namespace SuperEditor.Tests.SceneView;

/// <summary>What a person does with prefabs in the scene view, the hierarchy and the properties.</summary>
public class PrefabViewTests
{
    private const string Yard = """
        {
          "entities": {
            "near": { "transform": { "position": [-3, 0, 0] }, "model": "models/crate.glb" },
            "torch": { "scene": "props/torch", "transform": { "position": [0, 0, 0] } },
            "other": { "scene": "props/torch", "transform": { "position": [0, 30, 0] } },
          },
        }
        """;

    /// <summary>The middle of the box that stands in for the flame's model, which is one unit to the right of the torch.</summary>
    private static readonly Vector3 Flame = new(1f, 0.5f, 0f);

    [Fact]
    public void A_click_selects_what_is_placed_and_the_next_one_what_is_inside()
    {
        using var host = SceneViewHost.StartEditor(yard: Yard);

        host.ClickAt(Flame);
        Assert.Equal("torch", host.Session.Selected);
        host.ClickAt(Flame);
        Assert.Equal("torch//flame", host.Session.Selected);
        host.ClickAt(Flame);
        Assert.Equal("torch//flame", host.Session.Selected);

        host.ClickAt(new Vector3(-3f, 0.5f, 0f));
        Assert.Equal("near", host.Session.Selected);
        host.ClickAt(Flame);
        Assert.Equal("torch", host.Session.Selected);
    }

    [Fact]
    public void Deleting_what_is_inside_takes_it_out_of_that_place_only()
    {
        using var host = SceneViewHost.StartEditor("torch//flame", yard: Yard);
        string torch = host.Project.Read("props/torch");

        host.Press(Key.Delete);

        Assert.Equal("scene take-out yard torch flame", Assert.Single(host.Project.Entries()).Command);
        Assert.Equal(torch, host.Project.Read("props/torch"));
        Assert.Null(host.Session.Whole!.Scene.Find("torch//flame"));
        Assert.NotNull(host.Session.Whole.Scene.Find("other//flame"));
        Assert.Equal("torch", host.Session.Selected);

        host.PressWithControl(Key.Z);
        Assert.NotNull(host.Session.Whole!.Scene.Find("torch//flame"));
    }

    [Fact]
    public void The_properties_of_what_is_inside_change_it_in_that_place_only()
    {
        using var host = SceneViewHost.StartEditor("torch//flame", yard: Yard);

        Assert.True(host.Shows("flame"));
        Assert.True(host.Shows("From props/torch. What you change here is changed in torch only."));
        Assert.False(host.Has(HierarchyPanel.ChangedId("torch")));
        host.Enter("flame/transform.position.y", "4");

        Assert.Contains("\"flame/transform\": { \"position\": [1, 4, 0] }", host.Project.Read("yard"));
        AssertNear(new Vector3(1f, 4f, 0f), host.PlaceOf("torch//flame"));
        AssertNear(new Vector3(1f, 30f, 0f), host.PlaceOf("other//flame"));
        Assert.True(host.Has(HierarchyPanel.ChangedId("torch")));
        Assert.False(host.Has(HierarchyPanel.ChangedId("other")));

        host.Click("select-owner");
        Assert.Equal("torch", host.Session.Selected);
    }

    [Fact]
    public void Lists_what_is_changed_and_applies_or_takes_back_one_or_all()
    {
        using var host = SceneViewHost.StartEditor("torch", yard: """
            {
              "entities": {
                "torch": { "scene": "props/torch", "transform": {}, "flame/model": "models/blue.glb", "bracket/transform": { "position": [0, 1, 0] } },
              },
            }
            """);
        Assert.True(host.Shows("Changed from props/torch"));
        Assert.True(host.Has("change:flame/model"));

        host.Click("apply-change:flame/model");
        Assert.Contains("models/blue.glb", host.Project.Read("props/torch"));
        Assert.DoesNotContain("models/blue.glb", host.Project.Read("yard"));
        Assert.False(host.Has("change:flame/model"));

        host.Click("revert-change:bracket/transform");
        Assert.True(host.Shows("The same as props/torch"));
        host.PressWithControl(Key.Z);
        host.PressWithControl(Key.Z);

        host.Click("revert-all");
        Assert.True(host.Shows("The same as props/torch"));
        Assert.Equal("scene revert yard torch", host.Project.Entries()[^1].Command);
    }

    [Fact]
    public void The_menu_of_a_row_selects_every_copy_and_unpacks_one()
    {
        using var host = SceneViewHost.StartEditor("near", yard: Yard);

        host.Run.Click(HierarchyPanel.RowId("torch"), MouseButton.Right);
        host.Run.PickItem("Select all copies");
        Assert.Equal(["torch", "other"], host.Session.Selection);

        host.Run.Click(HierarchyPanel.RowId("other"), MouseButton.Right);
        host.Run.PickItem("Unpack");
        Assert.Null(host.Session.Scene!.Find("other")!.PlacedScene);
        Assert.NotNull(host.Session.Scene.Find("other/flame"));
        Assert.Equal("props/torch", host.Session.Scene.Find("torch")!.PlacedScene);
    }

    /// <summary>The sample with its files beside the scene view, as someone has them who drags from one to the other.</summary>
    private static RecordHost WithFiles(string folder)
    {
        var host = RecordHost.Start();
        host.Click(DockHeader.TabId(EditorPanel.Files));
        host.Game.Files.Enter(folder);
        host.Run.Ticks(2);
        return host;
    }

    private static readonly string Torch = ContentGridPanel.ItemId("prefabs/props/torch.prefab");

    [Fact]
    public void A_prefab_dragged_onto_a_row_goes_under_that_entity_and_one_undo_takes_it_back()
    {
        using var host = WithFiles("prefabs/props");
        string before = host.Project.Read("crypt");

        host.Run.DragOnto(Torch, HierarchyPanel.RowId("door"));

        Assert.Equal("door/torch", host.Session.Selected);
        Assert.Equal("props/torch.prefab", host.Session.Scene!.Find("door/torch")!.PlacedScene);
        host.PressWithControl(Key.Z);
        Assert.Equal(before, host.Project.Read("crypt"));
    }

    [Fact]
    public void A_prefab_dragged_into_the_scene_view_stands_where_the_mouse_let_go()
    {
        using var host = WithFiles("prefabs/props");
        ShowBoth(host);
        var view = host.Game.Viewport;
        Assert.False(host.Has(SceneDrop.DropId));

        host.Run.HoldAt(host.Run.FrameOf(Torch).Middle);
        var at = view.Pane.Middle + new Vector2(20f, 60f);
        host.Run.MoveTo(at, ticks: 3);
        host.Run.MoveTo(at + Vector2.One, ticks: 3);
        Assert.True(host.Has(SceneDrop.DropId));
        host.Run.LetGo();

        Assert.Equal("torch", host.Session.Selected);
        Assert.Equal("props/torch.prefab", host.Session.Scene!.Find("torch")!.PlacedScene);
        var stands = Assert.Single(host.Session.Placed, placed => placed.Key == "torch").World.Translation;
        var shows = host.Session.Camera.Current.Pixel(stands, new Vector2(view.Pane.Width, view.Pane.Height))!.Value + new Vector2(view.Pane.X, view.Pane.Y);
        Assert.InRange(Vector2.Distance(at + Vector2.One, shows), 0f, 2f);
        Assert.Single(host.Project.Entries());

        // The mouse is the scene's again.
        host.Run.Ticks(20);
        Assert.False(host.Has(SceneDrop.DropId));
    }

    [Fact]
    public void A_model_dragged_over_the_scene_view_goes_nowhere()
    {
        using var host = WithFiles("models");
        ShowBoth(host);
        string axe = ContentGridPanel.ItemId("models/axe.glb");
        var before = host.Run.FrameOf(axe);

        host.Run.HoldAt(before.Middle);
        var at = host.Game.Viewport.Pane.Middle;
        host.Run.MoveTo(at, ticks: 3);
        host.Run.MoveTo(at + Vector2.One, ticks: 3);

        // It's carried, as a prefab is, but there's nothing over the view to let go of it on.
        Assert.Equal("models/axe.glb", host.Game.Files.Carried?.Path);
        Assert.False(host.Has(SceneDrop.DropId));
        host.Run.LetGo();
        host.Run.Ticks(3);
        Assert.False(File.Exists(host.Project.State("journal.jsonl")));
    }

    [Fact]
    public void In_a_prefab_everything_that_is_added_goes_under_its_one_top_entity()
    {
        using var host = RecordHost.Start();
        host.Session.Open("props/torch.prefab");
        host.Run.Ticks(3);

        host.Run.Click(HierarchyPanel.EmptyId, MouseButton.Right);
        Assert.DoesNotContain(host.Run.Elements, element => element.Label.StartsWith("Place", StringComparison.Ordinal));
        host.Run.PickItem("Add entity");

        Assert.Equal("torch/entity", host.Session.Selected);
    }

    /// <summary>Docks the files under the scene view, so that something can be dragged from the one to the other.</summary>
    private static void ShowBoth(RecordHost host)
    {
        host.Game.Panels.Drop(EditorPanel.Files, new DockSpot(DockSide.Bottom, host.Game.Panels.PlaceOf(EditorPanel.Scene), default));
        host.Game.Panels.Show(EditorPanel.Scene);
        host.Run.Ticks(5);
    }
}
