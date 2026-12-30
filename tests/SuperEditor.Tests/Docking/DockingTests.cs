using System.Numerics;
using Super;
using Super.Testing;
using Super.Ui;
using SuperEditor.Browser;
using SuperEditor.Docking;
using SuperEditor.Hierarchy;
using SuperEditor.Logging;
using SuperEditor.Play;
using SuperEditor.Records;
using SuperEditor.Tests.Records;

namespace SuperEditor.Tests.Docking;

/// <summary>What a person does with the panels, with the mouse, in the whole editor.</summary>
public sealed class DockingTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private HeadlessRun<EditorGame> Start() => Editor.Start(userData: new UserData(_folder.Root));

    private static string Tab(EditorPanel panel) => DockHeader.TabId(panel);

    /// <summary>Takes a panel by its tab to a place, and keeps hold of it.</summary>
    private static void Carry(HeadlessRun<EditorGame> run, EditorPanel panel, Vector2 to)
    {
        run.HoldAt(run.FrameOf(Tab(panel)).Middle);
        run.MoveTo(to - new Vector2(9f, 9f), ticks: 2);
        run.MoveTo(to, ticks: 2);
    }

    /// <summary>Lets go of a panel on the guide for a side of a group, or of the whole room.</summary>
    private static void DropBeside(HeadlessRun<EditorGame> run, EditorPanel panel, string view, DockSide side, bool room = false)
    {
        Carry(run, panel, run.FrameOf(view).Middle + new Vector2(0f, 90f));
        run.MoveTo(run.FrameOf(DockOverlay.GuideId(side, room)).Middle, ticks: 2);
        run.LetGo();
    }

    [Fact]
    public void A_tab_dropped_on_a_guide_docks_the_panel_at_that_side()
    {
        using var run = Start();
        var before = run.FrameOf("scene-view");
        DropBeside(run, EditorPanel.Files, "scene-view", DockSide.Bottom);

        var (scene, files) = (run.FrameOf("scene-view"), run.FrameOf(Tab(EditorPanel.Files)));
        Assert.Equal((before.X, before.Y, before.Width), (scene.X, scene.Y, scene.Width));
        Assert.True(scene.Height < before.Height);
        Assert.True(files.Y > scene.Bottom);
        Assert.Equal(scene, run.Game.Viewport.Pane);
        Assert.False(run.Has(DockOverlay.SpotId), "Nothing is dragged any more.");
    }

    [Fact]
    public void Shows_where_the_panel_goes_before_it_is_let_go_of()
    {
        using var run = Start();
        Carry(run, EditorPanel.Properties, run.FrameOf("scene-view").Middle);
        run.MoveTo(run.FrameOf(DockOverlay.GuideId(DockSide.Tabs, room: false)).Middle, ticks: 2);

        Assert.Equal(run.Game.Panels.PlaceOf(EditorPanel.Scene)!.Bounds, run.FrameOf(DockOverlay.SpotId));
        Assert.True(run.Shows("Properties"));
        run.Ticks(90);
        Assert.True(run.Has(DockOverlay.SpotId), "A mouse that rests still holds the panel.");
        run.LetGo();
        Assert.Equal(run.Game.Panels.PlaceOf(EditorPanel.Scene), run.Game.Panels.PlaceOf(EditorPanel.Properties));
        Assert.False(run.Has("scene-view"));
    }

    [Fact]
    public void A_side_of_the_window_takes_a_panel_along_all_of_it()
    {
        using var run = Start();
        DropBeside(run, EditorPanel.Records, "scene-view", DockSide.Bottom, room: true);

        var bounds = run.Game.Panels.PlaceOf(EditorPanel.Records)!.Bounds;
        Assert.Equal((0f, run.ScreenSize.X), (bounds.X, bounds.Width));
    }

    [Fact]
    public void A_tab_dropped_on_other_tabs_joins_them()
    {
        using var run = Start();
        run.DragOnto(Tab(EditorPanel.Properties), Tab(EditorPanel.Hierarchy));

        Assert.Equal([EditorPanel.Hierarchy, EditorPanel.Properties], run.Game.Panels.PlaceOf(EditorPanel.Hierarchy)!.Tabs);
        Assert.False(run.Has("hierarchy"));
        run.Click(Tab(EditorPanel.Hierarchy));
        Assert.True(run.Has("hierarchy"));
    }

    [Fact]
    public void A_panel_dropped_anywhere_else_floats_there_and_can_be_moved_sized_and_put_away()
    {
        using var run = Start();
        var at = run.FrameOf("scene-view").Middle + new Vector2(-150f, 100f);
        Carry(run, EditorPanel.Hierarchy, at);
        run.LetGo();

        Assert.True(run.Game.Panels.IsFloating(EditorPanel.Hierarchy));
        var window = run.FrameOf(DockView.FloatId(EditorPanel.Hierarchy));
        Assert.True(window.Contains(at.X, at.Y));
        Assert.True(run.Has("hierarchy"));

        var header = run.FrameOf(DockHeader.HeaderId(EditorPanel.Hierarchy));
        run.Drag(new Vector2(header.Right - 60f, header.Middle.Y), new Vector2(-40f, -30f));
        var moved = run.FrameOf(DockView.FloatId(EditorPanel.Hierarchy));
        Assert.Equal((window.X - 40f, window.Y - 30f, window.Width, window.Height), (moved.X, moved.Y, moved.Width, moved.Height));

        run.Drag(run.FrameOf(DockView.CornerId(EditorPanel.Hierarchy)).Middle, new Vector2(30f, -25f));
        var sized = run.FrameOf(DockView.FloatId(EditorPanel.Hierarchy));
        Assert.Equal((moved.X, moved.Y, moved.Width + 30f, moved.Height - 25f), (sized.X, sized.Y, sized.Width, sized.Height));

        run.Click(DockHeader.CloseId(EditorPanel.Hierarchy));
        Assert.False(run.Has("hierarchy"));
        run.Game.Panels.Show(EditorPanel.Hierarchy);
        run.Ticks(2);
        Assert.Equal(sized, run.FrameOf(DockView.FloatId(EditorPanel.Hierarchy)));
    }

    [Fact]
    public void A_window_that_floats_stays_inside_the_editors()
    {
        using var run = Start();
        run.Game.Panels.Float(EditorPanel.Hierarchy);
        run.Ticks(2);
        var header = run.FrameOf(DockHeader.HeaderId(EditorPanel.Hierarchy));
        var from = new Vector2(header.Right - 60f, header.Middle.Y);
        run.Drag(from, new Vector2(run.ScreenSize.X - from.X - 5f, run.ScreenSize.Y - from.Y - 5f));

        var (window, room) = (run.FrameOf(DockView.FloatId(EditorPanel.Hierarchy)), run.Game.Panels.Room);
        Assert.Equal((room.Right, room.Bottom), (window.Right, window.Bottom));
    }

    [Fact]
    public void Escape_leaves_the_panel_where_it_was()
    {
        using var run = Start();
        Carry(run, EditorPanel.Files, run.FrameOf("scene-view").Middle);
        run.Press(Key.Escape);
        Assert.False(run.Has(DockOverlay.SpotId));
        run.LetGo();

        Assert.False(run.Game.Panels.IsFloating(EditorPanel.Files));
        Assert.Contains(EditorPanel.Scene, run.Game.Panels.PlaceOf(EditorPanel.Files)!.Tabs);
    }

    [Theory]
    [InlineData("title-bar")]
    [InlineData("status-bar")]
    public void A_panel_let_go_of_over_a_bar_is_let_go_of(string bar)
    {
        using var run = Start();
        Carry(run, EditorPanel.Files, run.FrameOf(bar).Middle);
        run.LetGo();
        Assert.False(run.Has(DockOverlay.SpotId));
        run.Click(Tab(EditorPanel.Records));
        Assert.True(run.Has("records"));
    }

    [Fact]
    public void The_scene_docks_but_does_not_float()
    {
        using var run = Start();
        Carry(run, EditorPanel.Scene, run.FrameOf("hierarchy").Middle + new Vector2(0f, 110f));
        Assert.False(run.Has(DockOverlay.SpotId));
        run.LetGo();
        Assert.False(run.Game.Panels.IsFloating(EditorPanel.Scene));

        DropBeside(run, EditorPanel.Scene, "hierarchy", DockSide.Top);
        Assert.Equal(0f, run.FrameOf("scene-view").X);
        Assert.Equal(run.FrameOf("scene-view"), run.Game.Viewport.Pane);
    }

    [Fact]
    public void The_line_between_two_panels_moves_and_stays_moved()
    {
        float width;
        using (var run = Start())
        {
            width = run.FrameOf("hierarchy").Width;
            run.Drag(run.FrameOf(DockView.DividerId(0)).Middle, new Vector2(70f, 0f));
            Assert.Equal(width + 70f, run.FrameOf("hierarchy").Width);
            Assert.Equal(run.FrameOf("scene-view"), run.Game.Viewport.Pane);

            // Neither side gets smaller than a panel can be.
            run.Drag(run.FrameOf(DockView.DividerId(0)).Middle, new Vector2(-320f, 0f));
            Assert.Equal(DockPlaces.SmallestPart, run.FrameOf("hierarchy").Width);
            run.Drag(run.FrameOf(DockView.DividerId(0)).Middle, new Vector2(230f, 0f));
        }

        using var next = Start();
        Assert.Equal(DockPlaces.SmallestPart + 230f, next.FrameOf("hierarchy").Width);
    }

    [Fact]
    public void Escape_puts_a_line_back()
    {
        using var run = Start();
        var before = run.FrameOf("hierarchy");
        run.HoldAt(run.FrameOf(DockView.DividerId(0)).Middle);
        run.MoveTo(run.FrameOf(DockView.DividerId(0)).Middle + new Vector2(50f, 0f), ticks: 3);
        Assert.NotEqual(before, run.FrameOf("hierarchy"));
        run.Press(Key.Escape);
        run.LetGo();
        Assert.Equal(before, run.FrameOf("hierarchy"));
    }

    [Fact]
    public void The_next_run_has_the_panels_where_this_one_left_them_and_the_menu_puts_them_back()
    {
        UiRect usual;
        using (var run = Start())
        {
            usual = run.FrameOf("scene-view");
            DropBeside(run, EditorPanel.Files, "scene-view", DockSide.Right);
            run.Game.Panels.Float(EditorPanel.Properties);
        }

        using var next = Start();
        Assert.True(next.Game.Panels.IsFloating(EditorPanel.Properties));
        Assert.Equal([EditorPanel.Files], next.Game.Panels.PlaceOf(EditorPanel.Files)!.Tabs);

        next.Click(PanelsMenu.MenuId);
        next.PickItem(PanelsMenu.Reset);
        Assert.Equal(usual, next.FrameOf("scene-view"));
        Assert.False(next.Game.Panels.IsFloating(EditorPanel.Properties));
    }

    [Fact]
    public void The_menus_put_panels_away_and_back_and_float_and_dock_them()
    {
        using var run = Start();
        run.Click(PanelsMenu.MenuId);
        run.PickItem("Hierarchy");
        Assert.False(run.Has("hierarchy"));
        Assert.Equal(0f, run.FrameOf("scene-view").X);
        run.Click(PanelsMenu.MenuId);
        run.PickItem("Hierarchy");
        Assert.True(run.Has("hierarchy"));

        run.Click(Tab(EditorPanel.Properties), MouseButton.Right);
        run.PickItem("Float");
        Assert.True(run.Game.Panels.IsFloating(EditorPanel.Properties));
        run.Click(Tab(EditorPanel.Properties), MouseButton.Right);
        run.PickItem("Dock");
        Assert.False(run.Game.Panels.IsFloating(EditorPanel.Properties));
    }

    [Fact]
    public void The_middle_button_on_a_tab_puts_that_panel_away()
    {
        using var run = Start();
        run.Game.Panels.Drop(EditorPanel.Properties, new DockSpot(DockSide.Tabs, run.Game.Panels.PlaceOf(EditorPanel.Hierarchy), default));
        run.Game.Panels.Show(EditorPanel.Hierarchy);
        run.Ticks(3);

        // The tab behind, so the one in front is told apart from the one that was clicked.
        run.Click(Tab(EditorPanel.Properties), MouseButton.Middle);
        run.Ticks(2);

        Assert.False(run.Has(Tab(EditorPanel.Properties)));
        Assert.True(run.Has("hierarchy"));
    }

    [Fact]
    public void The_middle_button_beside_the_tabs_puts_the_panel_in_front_away()
    {
        using var run = Start();
        var header = run.FrameOf(DockHeader.HeaderId(EditorPanel.Hierarchy));

        run.ClickAt(new Vector2(header.Right - 8f, header.Middle.Y), MouseButton.Middle);
        run.Ticks(2);

        Assert.False(run.Has("hierarchy"));
        Assert.Equal(0f, run.FrameOf("scene-view").X);
    }

    [Fact]
    public void Every_panel_can_be_put_away()
    {
        using var run = Start();
        foreach (var panel in Enum.GetValues<EditorPanel>())
        {
            run.Game.Panels.Close(panel);
            run.Ticks(2);
        }

        Assert.Empty(run.Game.Panels.Places.Places);
        run.Click(PanelsMenu.MenuId);
        run.PickItem("Scene");
        Assert.Equal(run.Game.Panels.Room, run.Game.Panels.PlaceOf(EditorPanel.Scene)!.Bounds);
    }

    [Fact]
    public void The_log_shows_more_lines_in_a_taller_panel()
    {
        using var run = Start();
        run.Game.Panels.ShowLog(true);
        run.Ticks(2);
        var before = run.FrameOf(LogPanel.PanelId);
        int line = run.Game.Panels.Places.Dividers.ToList().FindIndex(divider => divider.Holder.Down);
        run.Drag(run.FrameOf(DockView.DividerId(line)).Middle, new Vector2(0f, -60f));

        Assert.Equal(before.Height + 60f, run.FrameOf(LogPanel.PanelId).Height);
    }

    [Fact]
    public void Properties_are_of_what_was_selected_last_with_the_files_beside_the_scene()
    {
        using var host = RecordHost.Start(before: project => project.WriteFile("content/notes.txt", "Notes"));
        host.Game.Panels.Drop(EditorPanel.Files, new DockSpot(DockSide.Right, host.Game.Panels.PlaceOf(EditorPanel.Scene), default));
        host.Run.Ticks(3);
        Assert.True(host.Has("files"));
        Assert.True(host.Has("scene-view"));

        host.Click(HierarchyPanel.RowId("door"));
        Assert.True(host.Has("entity-name"));
        host.Click(ContentGridPanel.ItemId("notes.txt"));
        host.Run.Ticks(3);
        Assert.False(host.Has("entity-name"));
        Assert.Equal(PropertiesOf.File, host.Game.Panels.Subject);

        Assert.Equal(EditorPanel.Files, host.Game.Panels.Worked);
        Assert.Equal("door", host.Session.Selected);
        host.Click(HierarchyPanel.RowId("door"));
        Assert.True(host.Has("entity-name"));
        Assert.Equal(EditorPanel.Scene, host.Game.Panels.Worked);
    }

    [Fact]
    public void A_panel_keeps_its_place_in_its_list_when_it_moves()
    {
        using var host = RecordHost.Start("items/axe");
        Assert.True(host.Has("records"));
        host.Game.Panels.Float(EditorPanel.Records);
        host.Run.Ticks(3);

        Assert.True(host.Has("records"));
        Assert.True(host.Has("scene-view"));
        Assert.Equal("items/axe", host.Records.Open?.Record.Name);
    }

    [Fact]
    public void The_game_makes_way_for_a_panel_that_floats_over_it()
    {
        using var game = new Play.TempGame();
        using var project = TempProject.Yard(SceneView.SceneViewHost.Yard);
        using var run = Editor.Start(project.Open("near"), game.Play);
        run.Click(Tab(EditorPanel.Game));
        Assert.False(run.Game.Panels.IsCovered(EditorPanel.Game));

        run.Game.Panels.Float(EditorPanel.Hierarchy);
        run.Ticks(2);
        Assert.True(run.Game.Panels.IsCovered(EditorPanel.Game));
        run.Game.Panels.Close(EditorPanel.Hierarchy);
        Assert.False(run.Game.Panels.IsCovered(EditorPanel.Game));
    }

    [Fact]
    public void Nothing_is_drawn_again_while_nothing_happens()
    {
        using var run = Start();
        run.Game.Panels.Float(EditorPanel.Files);
        run.Ticks(5);
        var places = run.Game.Panels.Places;
        run.Ticks(20);
        Assert.Same(places, run.Game.Panels.Places);
    }
}
