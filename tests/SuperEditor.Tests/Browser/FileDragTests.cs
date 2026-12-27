using Super;
using Super.Testing;
using SuperEditor.Browser;
using SuperEditor.Commands;
using SuperEditor.Forms;
using SuperEditor.Records;
using SuperEditor.Tests.Commands;
using SuperEditor.Tests.Records;
using SuperEditor.Docking;

namespace SuperEditor.Tests.Browser;

/// <summary>The form of a record beside the files, and the files that are dragged onto it.</summary>
public class FileDragTests
{
    /// <summary>A catalog with fields for every kind of file, one of them a list with room for two, and a list that's a table.</summary>
    private static readonly string Kits = RecordHost.Schema("""
        "name": { "type": "string", "default": "" },
        "icon": { "type": ["string", "null"], "default": null, "x-super": { "kind": "textureRef" } },
        "sound": { "type": ["string", "null"], "default": null, "x-super": { "kind": "soundRef" } },
        "spares": { "type": ["array", "null"], "default": null, "maxItems": 2, "items": { "type": "string", "x-super": { "kind": "modelRef" } } },
        "parts": { "type": "array", "default": [], "items": {
          "type": "object",
          "properties": { "model": { "type": "string", "x-super": { "kind": "rig" } }, "count": { "type": "integer", "default": 1 } },
          "required": ["model"]
        } }
        """);

    /// <summary>The sample with a few files added, showing this folder with this file selected.</summary>
    private static RecordHost Start(string selected, ICommandRunner? commands = null)
    {
        var host = RecordHost.Start(commands: commands, before: project =>
        {
            foreach (string file in new[] { "models/hatchet.glb", "textures/wall.png", "sounds/drip.ogg" })
            {
                project.WriteFile("content/" + file, "12345");
            }

            project.WriteFile("content/items/lamp.json", """{ "id": "lantern", "name": "Lantern", "kind": "tool", "model": "models/torch.glb" }""");
            project.WriteFile("content/.schemas/kits.schema.json", Kits);
            project.WriteFile("content/kits/smith.json", """{ "id": "smith", "parts": [{ "model": "models/axe.glb" }, { "model": "models/bread.glb" }] }""");
        });
        host.Click(DockHeader.TabId(EditorPanel.Files));
        Enter(host, ContentFolder.Above(selected));
        host.Click(ContentGridPanel.ItemId(selected));
        return host;
    }

    private static ContentBrowser Files(RecordHost host) => host.Game.Files;

    /// <summary>Opens a folder from the path or the tree, whichever has it.</summary>
    private static void Enter(RecordHost host, string folder) => host.Click(FolderTreePanel.RowId(folder));

    /// <summary>Drags a file from the open folder onto a field's line.</summary>
    private static void Drag(RecordHost host, string path, string field, bool drop = true) =>
        host.Run.DragOnto(ContentGridPanel.ItemId(path), "edit:" + field, drop);

    private static bool Lit(RecordHost host, string field) => host.Has(FileDrop.LitId(field));

    [Fact]
    public void A_model_dragged_onto_a_records_field_is_one_command_that_undo_takes_back()
    {
        using var host = Start("items/steel-axe.json");
        string before = host.Text("steel-axe");
        Assert.Equal("models/steel-axe.glb", host.Value("model"));

        Enter(host, "models");
        Assert.Null(Files(host).Selected);
        Assert.Equal("models/steel-axe.glb", host.Value("model"));

        Drag(host, "models/hatchet.glb", "model", drop: false);
        Assert.True(Lit(host, "model"));
        Assert.Equal(before, host.Text("steel-axe"));
        Assert.Null(Files(host).Selected);

        host.Run.LetGo();
        Assert.Equal("models/hatchet.glb", host.Value("model"));
        Assert.Equal(before.Replace("models/steel-axe.glb", "models/hatchet.glb"), host.Text("steel-axe"));
        Assert.Equal("set items/steel-axe model models/hatchet.glb", Assert.Single(host.Project.Entries()).Command.Replace("\"", ""));
        Assert.False(Lit(host, "model"));
        Assert.Null(Files(host).Selected);
        Assert.Equal("models", Files(host).Folder);

        host.Undo();
        Assert.Equal(before, host.Text("steel-axe"));
        Assert.Equal("models/steel-axe.glb", host.Value("model"));
    }

    [Fact]
    public void A_record_is_named_by_its_id_and_not_by_its_file()
    {
        using var host = Start("items/axe.json");

        Drag(host, "items/lamp.json", "upgradesTo");

        Assert.Equal("lantern", host.Value("upgradesTo"));
        Assert.Contains("\"upgradesTo\": \"lantern\"", host.Text("axe"));
        Assert.Equal("items/axe.json", Files(host).Selected);
    }

    [Fact]
    public void A_field_that_cannot_take_a_file_looks_and_does_as_if_nothing_is_there()
    {
        using var host = Start("items/axe.json", new NotingRunner());

        void Nothing(string path, string field)
        {
            Drag(host, path, field, drop: false);
            Assert.False(Lit(host, field));
            host.Run.LetGo();
        }

        Nothing("items/lamp.json", "model");
        Nothing("items/lamp.json", "name");
        Enter(host, "models");
        Nothing("models/hatchet.glb", "upgradesTo");
        Nothing("models/hatchet.glb", "weight");
        Enter(host, "textures");
        Nothing("textures/wall.png", "model");
        Enter(host, "kits");
        Nothing("kits/smith.json", "upgradesTo");

        Assert.Empty(host.Commands.Lines);
        Assert.Equal("models/axe.glb", host.Value("model"));
    }

    [Fact]
    public void A_field_is_lit_only_while_a_file_that_fits_is_over_it()
    {
        using var host = Start("items/axe.json", new NotingRunner());
        Enter(host, "models");
        var model = host.Run.FrameOf("edit:model").Middle;

        host.Run.MoveTo(model, ticks: 2);
        Assert.False(Lit(host, "model"));

        Drag(host, "models/hatchet.glb", "model", drop: false);
        Assert.True(Lit(host, "model"));
        host.Run.MoveTo(host.Run.FrameOf("edit:name").Middle, ticks: 2);
        Assert.False(Lit(host, "model"));
        host.Run.LetGo();

        host.Run.MoveTo(model, ticks: 2);
        Assert.False(Lit(host, "model"));

        // The one it has already is no edit, and the line goes dark all the same.
        Drag(host, "models/axe.glb", "model");
        Assert.False(Lit(host, "model"));
        Assert.Empty(host.Commands.Lines);
    }

    [Fact]
    public void Textures_and_sounds_go_onto_the_fields_that_name_them()
    {
        using var host = Start("kits/smith.json", new NotingRunner());

        Enter(host, "textures");
        Drag(host, "textures/wall.png", "sound");
        Drag(host, "textures/wall.png", "icon");
        Enter(host, "sounds");
        Drag(host, "sounds/drip.ogg", "icon");
        Drag(host, "sounds/drip.ogg", "sound");

        Assert.Equal(["set kits/smith icon textures/wall.png", "set kits/smith sound sounds/drip.ogg"], host.Commands.Lines.Select(line => line.Replace("\"", "")));
    }

    [Fact]
    public void A_file_dropped_on_a_list_is_one_more_item_and_on_an_item_takes_its_place()
    {
        using var host = Start("kits/smith.json");
        Enter(host, "models");

        host.Run.DragOnto(ContentGridPanel.ItemId("models/hatchet.glb"), "add:spares");
        Assert.Equal("models/hatchet.glb", host.Value("spares[0]"));
        host.Run.DragOnto(ContentGridPanel.ItemId("models/axe.glb"), "add:spares");
        Assert.Equal("models/axe.glb", host.Value("spares[1]"));

        Drag(host, "models/bread.glb", "spares[0]");
        Assert.Equal("models/bread.glb", host.Value("spares[0]"));
        Assert.Equal("models/axe.glb", host.Value("spares[1]"));

        Drag(host, "models/hatchet.glb", "parts[1].model");
        Assert.Equal("models/hatchet.glb", host.Value("parts[1].model"));
        Assert.Equal("models/axe.glb", host.Value("parts[0].model"));
        Assert.Equal(4, host.Project.Entries().Count);

        // The keys are still the files'.
        host.Press(Key.Right);
        Assert.NotNull(Files(host).Selected);
    }

    [Fact]
    public void A_list_that_is_full_takes_no_more()
    {
        using var host = Start("kits/smith.json");
        Enter(host, "models");
        host.Run.DragOnto(ContentGridPanel.ItemId("models/hatchet.glb"), "add:spares");
        host.Run.DragOnto(ContentGridPanel.ItemId("models/axe.glb"), "add:spares");
        string full = host.Text("kits/smith");
        var line = host.Run.FrameOf("field:spares");

        host.Run.HoldAt(host.Run.FrameOf(ContentGridPanel.ItemId("models/bread.glb")).Middle);
        host.Run.MoveTo(new(line.Middle.X, line.Y + 10f));
        host.Run.MoveTo(new(line.Middle.X, line.Y + 12f), ticks: 2);
        Assert.False(Lit(host, "spares"));
        host.Run.LetGo();

        Assert.Equal(full, host.Text("kits/smith"));
    }

    [Fact]
    public void The_form_stays_on_the_way_to_another_file_and_goes_once_one_is_selected()
    {
        using var host = Start("items/axe.json");
        Assert.True(host.Shows("content/items/axe.json"));

        host.Click(ContentGridPanel.PathId(""));
        host.Click(ContentGridPanel.ItemId("models"));
        Assert.Equal("models", Files(host).Selected);
        Assert.True(host.Has("edit:model"));
        host.Click(ContentGridPanel.FilterId(FileKind.Model));
        Assert.True(host.Has("edit:model"));

        // It's what was selected last until something else is, wherever that is.
        host.Click(DockHeader.TabId(EditorPanel.Scene));
        Assert.True(host.Has("edit:model"));
        host.Session.Select("door");
        host.Run.Ticks(3);
        Assert.False(host.Has("edit:model"));
        host.Click(DockHeader.TabId(EditorPanel.Files));
        host.Click(ContentGridPanel.ItemId("models/axe.glb"));
        Assert.False(host.Has("edit:model"));
        Assert.True(host.Shows("content/models/axe.glb"));
        Assert.True(host.Has("file-size"));

        host.Click(ContentGridPanel.PathId(""));
        Assert.False(host.Has("edit:model"));
    }

    [Fact]
    public void Escape_puts_the_form_away_with_the_selection()
    {
        using var host = Start("items/axe.json");

        host.Press(Key.Escape);

        Assert.Null(Files(host).Selected);
        Assert.False(host.Has("edit:model"));
        Assert.True(host.Has("file-note"));
    }

    [Fact]
    public void The_records_tab_keeps_its_own_selection()
    {
        using var host = RecordHost.Start("items/bread");
        host.Records.Pick("content/items/torch.json");
        host.Run.Ticks(3);

        host.Click(DockHeader.TabId(EditorPanel.Files));
        Enter(host, "items");
        host.Click(ContentGridPanel.ItemId("items/axe.json"));
        Assert.Equal("3", host.Value("chopPower"));
        Assert.False(host.Records.Showing);

        host.Click(DockHeader.TabId(EditorPanel.Records));
        Assert.Equal(2, host.Records.Group.Count);
        host.Game.Panels.Select(EditorPanel.Records);
        host.Run.Ticks(2);
        Assert.True(host.Shows("2 records"));
        Assert.False(host.Has(RecordPanel.OpenId));
        host.Press(Key.Escape);
        Assert.Null(host.Records.Selected);
        Assert.True(host.Has("record-note"));
    }

    [Fact]
    public void The_button_over_the_form_shows_the_record_in_the_records_tab()
    {
        using var host = Start("items/axe.json");
        Enter(host, "models");

        host.Click(RecordPanel.OpenId);

        Assert.True(host.Has("records"));
        Assert.False(host.Has("files"));
        Assert.Equal("content/items/axe.json", host.Records.Selected);
        host.Enter("weight", "7");
        Assert.Contains("\"weight\": 7", host.Text("axe"));
    }

    [Fact]
    public void An_edit_beside_the_files_works_as_in_the_records_tab()
    {
        using var host = Start("items/axe.json");
        string before = host.Text("axe");

        host.Enter("weight", "much");
        Assert.True(host.Shows("much isn't a number."));
        Assert.Equal(before, host.Text("axe"));

        // What's typed and not entered is taken when another file is selected.
        host.Type("weight", "4");
        host.Click(ContentGridPanel.ItemId("items/bread.json"));
        Assert.Equal(before.Replace("2.5", "4"), host.Text("axe"));
        Assert.Equal("content/items/bread.json", host.Run.ShownText.Last(shown => shown.Text.StartsWith("content/")).Text);

        host.Undo();
        Assert.Equal(before, host.Text("axe"));

        host.Click(ContentGridPanel.ItemId("items/axe.json"));
        host.Rewrite("axe", "2.5", "9");
        Assert.Equal("9", host.Value("weight"));
    }

    [Fact]
    public void Keys_typed_in_the_form_leave_the_files_alone()
    {
        using var host = Start("items/bread.json");

        void Same()
        {
            Assert.True(host.Has("files"));
            Assert.Equal("items/bread.json", Files(host).Selected);
            Assert.Equal("items", Files(host).Folder);
            Assert.False(host.Game.Preview.Large);
        }

        host.Click("edit:name");
        host.Type(" a");
        foreach (var key in new[] { Key.Left, Key.Right, Key.Up, Key.Down, Key.Backspace, Key.Space })
        {
            host.Press(key);
            Same();
        }

        host.Press(Key.Escape);
        Same();

        host.Enter("name", "Rye bread");
        Same();
        Assert.Contains("\"name\": \"Rye bread\"", host.Text("bread"));

        host.Click("pick:model");
        host.Type("torch");
        host.Press(Key.Enter);
        Same();
        Assert.Equal("models/torch.glb", host.Value("model"));

        // With the field left, the keys are the files' again.
        host.Click(ContentGridPanel.ItemId("items/bread.json"));
        host.Run.Ticks(200);
        host.Press(Key.Left);
        Assert.Equal("items/axe.json", Files(host).Selected);
    }

    [Fact]
    public void A_record_that_is_deleted_takes_its_form_along()
    {
        using var host = Start("items/torch.json");

        File.Delete(host.FileOf("torch"));
        host.Run.Ticks(260);

        Assert.False(host.Has("edit:model"));
        Assert.Null(Files(host).Selected);
    }
}
