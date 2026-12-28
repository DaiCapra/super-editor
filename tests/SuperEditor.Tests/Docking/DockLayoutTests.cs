using System.Text.Json;
using Super;
using Super.Ui;
using SuperEditor.Docking;

namespace SuperEditor.Tests.Docking;

/// <summary>Where panels go as they're moved, without a window.</summary>
public class DockLayoutTests
{
    private static readonly UiRect Room = new(0f, 40f, 1200f, 700f);

    private static DockPlaces Places(DockLayout layout, UiRect? room = null) => DockPlaces.Of(layout, room ?? Room, panel => !layout.Closed.Contains(panel));

    /// <summary>The groups from left to right and top to bottom, each with its open tabs and the one that shows in capitals.</summary>
    private static string Shape(DockLayout layout) => string.Join(" | ", Places(layout).Places.Select(place =>
        (place.Floating is null ? "" : "~") + string.Join(" ", place.Tabs.Select(tab => tab == place.Front ? tab.ToString().ToUpperInvariant() : tab.ToString().ToLowerInvariant()))));

    private static DockPlace Of(DockLayout layout, EditorPanel panel) => Places(layout).Places.Single(place => place.Tabs.Contains(panel));

    [Fact]
    public void Starts_with_the_hierarchy_the_scene_and_the_properties_beside_each_other()
    {
        Assert.Equal("HIERARCHY | SCENE game records files | PROPERTIES", Shape(DockLayout.Usual()));
    }

    [Fact]
    public void Everything_open_fills_the_room_without_overlap()
    {
        var layout = DockLayout.Usual();
        layout.Closed.Clear();
        var places = Places(layout);

        float covered = places.Places.Sum(place => place.Bounds.Width * place.Bounds.Height) + places.Dividers.Sum(line => line.Bounds.Width * line.Bounds.Height);
        Assert.Equal(Room.Width * Room.Height, covered, 1f);
        Assert.Equal(3, places.Dividers.Count);
        Assert.All(places.Places, place => Assert.True(place.Bounds.X >= Room.X && place.Bounds.Right <= Room.Right && place.Bounds.Y >= Room.Y && place.Bounds.Bottom <= Room.Bottom));
    }

    [Fact]
    public void Only_the_scenes_piece_changes_with_the_window()
    {
        var layout = DockLayout.Usual();
        var small = Places(layout);
        var large = Places(layout, Room with { Width = 1900f });

        Assert.Equal(small.Places[0].Bounds.Width, large.Places[0].Bounds.Width);
        Assert.Equal(small.Places[2].Bounds.Width, large.Places[2].Bounds.Width);
        Assert.Equal(small.Places[1].Bounds.Width + 700f, large.Places[1].Bounds.Width);
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(50f, 30f)]
    [InlineData(300f, 200f)]
    public void A_room_too_small_for_everything_gives_no_negative_sizes(float width, float height)
    {
        var layout = DockLayout.Usual();
        layout.Closed.Clear();
        layout.PutOver(EditorPanel.Files, 500f, 500f, 400f, 300f);

        Assert.All(Places(layout, new UiRect(0f, 40f, width, height)).Places, place =>
        {
            Assert.True(place.Bounds is { Width: >= 0f, Height: >= 0f });
            Assert.True(place.Inside is { Width: >= 0f, Height: >= 0f });
        });
    }

    [Theory]
    [InlineData(DockSide.Left, "HIERARCHY | FILES | SCENE game records | PROPERTIES")]
    [InlineData(DockSide.Right, "HIERARCHY | SCENE game records | FILES | PROPERTIES")]
    [InlineData(DockSide.Top, "HIERARCHY | FILES | SCENE game records | PROPERTIES")]
    [InlineData(DockSide.Bottom, "HIERARCHY | SCENE game records | FILES | PROPERTIES")]
    public void A_panel_goes_beside_the_group_it_was_in(DockSide side, string shape)
    {
        var layout = DockLayout.Usual();
        layout.PutBeside(EditorPanel.Files, side, layout.GroupOf(EditorPanel.Scene), 600f);

        Assert.Equal(shape, Shape(layout));
        var (files, scene) = (Of(layout, EditorPanel.Files).Bounds, Of(layout, EditorPanel.Scene).Bounds);
        Assert.Equal(side is DockSide.Left or DockSide.Right, files.Y == scene.Y);
        Assert.Equal(side is DockSide.Top or DockSide.Bottom, files.X == scene.X);
    }

    [Fact]
    public void A_side_of_the_whole_room_goes_along_all_of_it()
    {
        var layout = DockLayout.Usual();
        layout.PutBeside(EditorPanel.Files, DockSide.Bottom, null, Room.Height);

        Assert.Equal(Room.Width, Of(layout, EditorPanel.Files).Bounds.Width);
        Assert.Equal(Room.Bottom, Of(layout, EditorPanel.Files).Bounds.Bottom);
    }

    [Fact]
    public void A_group_that_loses_its_last_panel_goes_and_the_others_take_its_room()
    {
        var layout = DockLayout.Usual();
        layout.PutIn(EditorPanel.Properties, layout.GroupOf(EditorPanel.Hierarchy));

        Assert.Equal("hierarchy PROPERTIES | SCENE game records files", Shape(layout));
        Assert.Equal(Room.Right, Of(layout, EditorPanel.Scene).Bounds.Right);
    }

    [Fact]
    public void What_showed_before_shows_again_when_the_front_panel_is_taken_away()
    {
        var layout = DockLayout.Usual();
        layout.Bring(EditorPanel.Records);
        layout.Bring(EditorPanel.Files);
        layout.PutOver(EditorPanel.Files, 100f, 100f, 400f, 300f);

        Assert.Equal("HIERARCHY | scene game RECORDS | PROPERTIES | ~FILES", Shape(layout));
    }

    [Fact]
    public void A_panel_that_floats_docks_with_its_company()
    {
        var layout = DockLayout.Usual();
        layout.PutOver(EditorPanel.Files, 100f, 100f, 400f, 300f);
        layout.PutOver(EditorPanel.Properties, 100f, 100f, 400f, 300f);
        layout.PutHome(EditorPanel.Files, Room.Width, Room.Height);
        layout.PutHome(EditorPanel.Properties, Room.Width, Room.Height);

        Assert.Equal("HIERARCHY | scene game records FILES | PROPERTIES", Shape(layout));
    }

    [Fact]
    public void The_last_docked_panel_can_be_taken_away_and_anything_can_dock_after_it()
    {
        var layout = DockLayout.Usual();
        foreach (var panel in Enum.GetValues<EditorPanel>())
        {
            layout.PutOver(panel, 0f, 0f, 200f, 200f);
        }

        Assert.All(Places(layout).Places, place => Assert.NotNull(place.Floating));
        layout.PutBeside(EditorPanel.Scene, DockSide.Left, null, Room.Width);
        Assert.Equal(Room, Of(layout, EditorPanel.Scene).Bounds);
    }

    [Fact]
    public void Every_panel_stays_in_one_place_however_they_are_moved()
    {
        var random = new Random(7);
        var layout = DockLayout.Usual();
        var panels = Enum.GetValues<EditorPanel>();
        for (int i = 0; i < 3000; i++)
        {
            var panel = panels[random.Next(panels.Length)];
            var groups = layout.Docked.Groups.ToList();
            switch (random.Next(5))
            {
                case 0:
                    layout.PutIn(panel, groups[random.Next(groups.Count)]);
                    break;
                case 1:
                    layout.PutBeside(panel, (DockSide)random.Next(1, 5), groups[random.Next(groups.Count)], 500f);
                    break;
                case 2:
                    layout.PutBeside(panel, (DockSide)random.Next(1, 5), null, 900f);
                    break;
                case 3:
                    layout.PutOver(panel, random.Next(900), random.Next(500), 300f, 300f);
                    break;
                default:
                    layout.PutHome(panel, 1200f, 700f);
                    break;
            }

            var all = layout.Docked.Panels.Concat(layout.Floating.SelectMany(floating => floating.Group.Tabs)).Order();
            Assert.Equal(panels, all);
        }
    }

    [Fact]
    public void Comes_back_from_its_file_as_it_was()
    {
        var layout = DockLayout.Usual();
        layout.PutBeside(EditorPanel.Files, DockSide.Bottom, layout.GroupOf(EditorPanel.Scene), 600f);
        layout.PutOver(EditorPanel.Properties, 100f, 100f, 400f, 300f);
        layout.Closed.Add(EditorPanel.Records);

        var back = JsonSerializer.Deserialize<DockLayout>(JsonSerializer.Serialize(layout))!;
        back.Repair();

        Assert.Equal(Shape(layout), Shape(back));
        Assert.Equal(Places(layout).Places.Select(place => place.Bounds), Places(back).Places.Select(place => place.Bounds));
        Assert.Equal(layout.Closed, back.Closed);
    }

    [Theory]
    [InlineData("""{}""")]
    [InlineData("""{ "Docked": null, "Floating": null, "Closed": null }""")]
    [InlineData("""{ "Docked": { "Tabs": ["Scene", "Scene"] }, "Floating": [null, { "Group": null }, { "Group": { "Tabs": ["Scene", "Files"] } }] }""")]
    [InlineData("""{ "Docked": { "Parts": [null, { "Tabs": null }, { "Tabs": ["Log"], "Size": -5 }] } }""")]
    public void A_file_that_makes_no_sense_still_gives_every_panel_a_place(string json)
    {
        var layout = JsonSerializer.Deserialize<DockLayout>(json)!;
        layout.Repair();

        Assert.Equal(Enum.GetValues<EditorPanel>(), layout.Docked.Panels.Concat(layout.Floating.SelectMany(floating => floating.Group.Tabs)).Order());
        Assert.Null(layout.FloatOf(EditorPanel.Scene));
        Assert.NotEmpty(Places(layout).Places);
    }

    /// <summary>An editor from before had a Live panel, and whoever moved the others then still wants them there.</summary>
    [Fact]
    public void Keeps_the_rest_of_a_layout_that_has_a_panel_this_editor_does_not_know()
    {
        const string json = """
            {
              "Docked": { "Parts": [
                { "Tabs": ["Scene", "Game", "Records", "Properties", "Log", "Problems"], "Front": "Scene", "Size": 700 },
                { "Tabs": ["Live", "Files", "Hierarchy"], "Front": "Live", "Size": 300 }
              ] },
              "Closed": ["Live", "Log"]
            }
            """;

        var layout = JsonSerializer.Deserialize<DockLayout>(json)!;
        layout.Repair();

        Assert.Equal([EditorPanel.Files, EditorPanel.Hierarchy], layout.GroupOf(EditorPanel.Hierarchy).Tabs);
        Assert.Equal([EditorPanel.Log], layout.Closed);
        Assert.Contains(EditorPanel.Properties, layout.GroupOf(EditorPanel.Scene).Tabs);
        Assert.Contains(Of(layout, EditorPanel.Hierarchy).Front, layout.GroupOf(EditorPanel.Hierarchy).Tabs);
    }
}
