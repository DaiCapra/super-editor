using SuperEditor.Commands;
using SuperEditor.Tests.Speed;
using Xunit.Abstractions;

namespace SuperEditor.Tests.Commands;

/// <summary>The commands that give a file of the content folder another name or another folder, and have what names it follow.</summary>
public class FileCommandsTests(ITestOutputHelper output) : ProjectTests(CommandProject.Sample())
{
    /// <summary>A catalog whose records name files in every way a field can.</summary>
    private const string ShopsSchema = """
        {
          "type": "object",
          "properties": {
            "id": { "type": "string" },
            "sign": { "type": "string", "x-super": { "kind": "modelRef" } },
            "word": { "type": "string" },
            "shelves": { "type": "array", "items": { "type": "string", "x-super": { "kind": "modelRef" } } },
            "keeper": { "type": "object", "properties": { "rig": { "type": "string", "x-super": { "kind": "rig" } }, "hums": { "type": "string", "x-super": { "kind": "soundRef" } } } },
            "pictures": { "type": "object", "additionalProperties": { "type": "string", "x-super": { "kind": "textureRef" } } }
          }
        }
        """;

    private const string AxeAlone = "models/axe.glb is now models/tools/axe.glb, also in 1 record (items/axe).";

    private string Content(string path) => Project.ReadFile($"content/{path}");

    private bool Has(string path) => Project.Files().ContainsKey($"content/{path}");

    /// <summary>Runs a command, checks that undo gives every byte back and that redo does it again, and gives its answer.</summary>
    private string DoesAndUndoes(string command)
    {
        var before = Project.Files();
        string answer = Project.Commands().Does(command).Text;
        var after = Project.Files();
        Assert.NotEqual(before, after);

        Project.Commands().Does("undo");
        Assert.Equal(before, Project.Files());
        Project.Commands().Does("redo");
        Assert.Equal(after, Project.Files());
        return answer;
    }

    [Fact]
    public void Moves_a_model_to_a_new_folder_with_what_names_it()
    {
        string model = Project.Files()["content/models/axe.glb"];
        string axe = Content("items/axe.json");

        Assert.Equal(AxeAlone, DoesAndUndoes("move models/axe.glb models/tools"));

        Assert.False(Has("models/axe.glb"));
        Assert.Equal(model, Project.Files()["content/models/tools/axe.glb"]);
        Assert.Equal(axe.Replace("\"models/axe.glb\"", "\"models/tools/axe.glb\""), Content("items/axe.json"));
    }

    [Theory]
    [InlineData("rename models/axe.glb hatchet.glb", "models/hatchet.glb")]
    [InlineData("rename content/models/axe.glb hatchet", "models/hatchet.glb")]
    [InlineData("rename models/axe.glb Axe.glb", "models/Axe.glb")]
    [InlineData("rename models/axe.glb \"big axe\"", "models/big axe.glb")]
    [InlineData("move content/models/axe.glb content/tools/", "tools/axe.glb")]
    [InlineData("move models/axe.glb /", "axe.glb")]
    [InlineData("move models/axe.glb content", "axe.glb")]
    public void Takes_a_file_and_a_folder_by_their_paths_from_the_content_folder_or_the_project(string command, string path)
    {
        Assert.Equal($"models/axe.glb is now {path}, also in 1 record (items/axe).", DoesAndUndoes(command));

        Assert.True(Has(path));
        Assert.False(Has("models/axe.glb"));
        Assert.Contains($"\"model\": \"{path}\"", Content("items/axe.json"));
    }

    [Fact]
    public void Changes_every_field_of_a_record_that_names_the_file_and_no_other()
    {
        const string smith = """
            {
              "id": "smith",
              "sign": "models/axe.glb", // Hangs outside.
              "word": "models/axe.glb",
              "shelves": [
                "models/bread.glb",
                "models/axe.glb#head", // Only the head.
              ],
              "keeper": { "rig": "models/axe.glb", "hums": "sounds/hum.ogg" },
              "pictures": { "models/axe.glb": "models/axe.glb" }
            }
            """;
        Project.WriteFile("content/.schemas/shops.schema.json", ShopsSchema);
        Project.WriteFile("content/shops/smith.json", smith);

        string answer = DoesAndUndoes("move models/axe.glb tools");

        Assert.Equal(
            "models/axe.glb is now tools/axe.glb, also in 2 records (items/axe and shops/smith).\nThese lines have the old name too and weren't changed:\ncontent/shops/smith.json:4\ncontent/shops/smith.json:10",
            answer);
        Assert.Equal(
            smith.Replace("\"sign\": \"models/", "\"sign\": \"tools/").Replace("\"models/axe.glb#head\"", "\"tools/axe.glb#head\"").Replace("\"rig\": \"models/", "\"rig\": \"tools/").Replace(": \"models/axe.glb\" }", ": \"tools/axe.glb\" }"),
            Content("shops/smith.json"));
    }

    [Theory]
    [InlineData("sounds/hum.ogg", "\"hums\": \"sounds/hum.ogg\"")]
    [InlineData("pictures/hill.png", "\"hill\": \"pictures/hill.png\"")]
    public void Changes_the_names_of_sounds_and_textures(string file, string line)
    {
        Project.WriteFile("content/.schemas/shops.schema.json", ShopsSchema);
        Project.WriteFile("content/shops/smith.json", """{ "id": "smith", "keeper": { "hums": "sounds/hum.ogg" }, "pictures": { "hill": "pictures/hill.png" } }""");
        Project.WriteFile($"content/{file}", "Not a real one.");

        DoesAndUndoes($"move {file} new");

        Assert.Contains(line.Replace(file, $"new/{Path.GetFileName(file)}"), Content("shops/smith.json"));
    }

    [Fact]
    public void Changes_a_scene_wherever_a_component_names_the_file()
    {
        const string yard = """
            {
              "entities": {
                // The first.
                "one": { "model": "models/torch.glb", "opens": "models/torch.glb" },
                "two": {
                  "children": {
                    "in": { "model": { "value": "models/torch.glb", "levels": [{ "model": "models/torch.glb", "swap": { "start": 1, "end": 2 } }] } },
                  },
                },
                "lamp": { "scene": "props/torch", "bracket/model": "models/torch.glb" },
              },
            }
            """;
        Project.Write("yard", yard);

        string answer = DoesAndUndoes("rename models/torch.glb lamp.glb");

        Assert.Equal(
            "models/torch.glb is now models/lamp.glb, also in 2 records (items/new and items/torch) and 2 scenes (props/torch and yard).\nThese lines have the old name too and weren't changed:\ncontent/scenes/yard.scene:4",
            answer);
        Assert.Equal(yard.Replace("models/torch.glb", "models/lamp.glb").Replace("\"opens\": \"models/lamp.glb\"", "\"opens\": \"models/torch.glb\""), Project.Read("yard"));
    }

    [Fact]
    public void Lists_the_lines_of_code_and_content_that_may_still_have_the_old_name()
    {
        Project.WriteFile("content/music/crypt.ogg", "Not a real one.");
        Project.WriteFile("content/notes/tunes.json", "{\n  \"first\": \"music/crypt.ogg\"\n}");
        Project.WriteFile("Game/Tunes.cs", "// \"music/crypt\" isn't it.\nvar tune = content.Sound(\"music/crypt.ogg\");\n");
        Project.WriteFile("Game/obj/Made.cs", "\"music/crypt.ogg\"");
        int track = 1 + Array.FindIndex(Project.Read("crypt").Split('\n'), line => line.Contains("music/crypt.ogg"));

        Assert.Equal(
            $"music/crypt.ogg is now music/deep.ogg.\nThese lines have the old name too and weren't changed:\nGame/Tunes.cs:2\ncontent/notes/tunes.json:2\ncontent/scenes/crypt.scene:{track}",
            DoesAndUndoes("rename music/crypt.ogg deep"));
        Assert.Contains("\"music/crypt.ogg\"", Project.ReadFile("Game/Tunes.cs"));
    }

    [Fact]
    public void Takes_the_cook_settings_along_and_keeps_the_paths_in_them_right()
    {
        const string settings = """
            {
              // Its clips.
              "animations": [{ "file": "walk.fbx", "name": "Walk" }, { "file": "axe.glb" }],
              "materials": [{ "match": "bricks", "graph": "../materials/bricks.material.cs", "shader": "gone.png" }],
            }
            """;
        Project.WriteFile("content/models/axe.glb.cook.json", settings);
        Project.WriteFile("content/models/walk.fbx", "");
        Project.WriteFile("content/materials/bricks.material.cs", "");

        Assert.Equal(AxeAlone + " Its cook settings went along.", DoesAndUndoes("move models/axe.glb models/tools"));

        Assert.False(Has("models/axe.glb.cook.json"));
        Assert.Equal(settings.Replace("walk.fbx", "../walk.fbx").Replace("../materials", "../../materials"), Content("models/tools/axe.glb.cook.json"));
    }

    [Fact]
    public void Changes_the_paths_to_the_file_in_the_settings_of_another_and_in_an_ambience()
    {
        Project.WriteFile("content/models/walk.fbx", "");
        Project.WriteFile("content/models/door.glb.cook.json", """{ "animations": [{ "file": "walk.fbx" }] }""");
        Project.WriteFile("content/sounds/hall.ambience.json", """{ "layers": [{ "file": "../models/walk.fbx" }] }""");

        Assert.Equal(
            "models/walk.fbx is now clips/walk.fbx, also in 2 other files (content/models/door.glb.cook.json and content/sounds/hall.ambience.json).",
            DoesAndUndoes("move models/walk.fbx clips"));

        Assert.Equal("""{ "animations": [{ "file": "../clips/walk.fbx" }] }""", Content("models/door.glb.cook.json"));
        Assert.Equal("""{ "layers": [{ "file": "../clips/walk.fbx" }] }""", Content("sounds/hall.ambience.json"));
    }

    [Fact]
    public void Moves_an_ambience_with_the_paths_in_it()
    {
        Project.WriteFile("content/sounds/wind.ogg", "");
        Project.WriteFile("content/sounds/hall.ambience.json", """{ "layers": [{ "file": "wind.ogg", "volume": 0.6 }] }""");

        DoesAndUndoes("move sounds/hall.ambience.json halls");

        Assert.Equal("""{ "layers": [{ "file": "../sounds/wind.ogg", "volume": 0.6 }] }""", Content("halls/hall.ambience.json"));
    }

    [Fact]
    public void Lists_the_rules_for_the_cook_that_fit_only_one_of_the_two_names()
    {
        Project.WriteFile("content/icons/axe-normal.png", "Not a real one.");
        Project.WriteFile("content/cook.json", """
            {
              "rules": [
                { "match": "**/*-normal.*", "texture": { "normalMap": true } },
                { "match": "icons/**", "texture": { "compressTextures": false } },
                { "match": "icons/*-????al.png", "cook": true },
                { "match": "icons/sword*", "cook": true },
                { "match": "**", "cook": true }
              ]
            }
            """);
        Project.WriteFile("content/icons/cook.json", "{ \"rules\": [\n{ \"match\": \"axe-normal.png\" }] }");

        Assert.Equal(
            "icons/axe-normal.png is now pictures/axe-normal.png.\nThese rules for the cook fit only the old name or only the new one, and weren't changed:\ncontent/cook.json:4\ncontent/cook.json:5\ncontent/icons/cook.json:2",
            DoesAndUndoes("move icons/axe-normal.png pictures"));
        Assert.EndsWith("weren't changed:\ncontent/cook.json:3", DoesAndUndoes("rename pictures/axe-normal.png axe.png"));
    }

    [Fact]
    public void Lists_the_lines_of_other_files_that_name_the_file_by_a_path_from_their_folder()
    {
        Project.WriteFile("content/props/fern.png", "");
        Project.WriteFile("content/props/fern.gltf", "{\n  \"images\": [{ \"uri\": \"fern.png\" }]\n}");
        Project.WriteFile("content/props/leaf.material.cs", "// A leaf.\nvar leaf = Image(\"fern.png\");");

        Assert.EndsWith(
            "too and weren't changed:\ncontent/props/leaf.material.cs:2\ncontent/props/fern.gltf:2",
            DoesAndUndoes("rename props/fern.png leaf.png"));
        Assert.EndsWith(
            "These lines name files by their paths from the folder it was in, and weren't changed:\ncontent/leaves/leaf.material.cs:2",
            Project.Commands().Does("rename props/leaf.png fern.png") is { Ok: true } ? DoesAndUndoes("move props/leaf.material.cs leaves") : "");
    }

    [Fact]
    public void Gives_a_scene_another_name_wherever_it_is_placed()
    {
        string torch = Project.Read("props/torch");
        string crypt = Project.Read("crypt");
        Project.WriteFile("Game/Start.cs", "\nscenes.Load(\"props/torch\");");
        Project.Write("yard", """{ "entities": { "props/torch": 1, "a": { "opens": "props/torch", "children": { "b": { "scene": "props/torch" } } } } }""".Replace("\"props/torch\": 1, ", ""));

        string answer = DoesAndUndoes("move scenes/props/torch.scene scenes/lights/wall");

        Assert.Equal(
            "The scene props/torch is now lights/wall/torch, in content/scenes/lights/wall/torch.scene, also in 2 scenes (crypt and yard).\nThese lines have the old name too and weren't changed:\nGame/Start.cs:2\ncontent/scenes/yard.scene:1",
            answer);
        Assert.Equal(torch.Replace("../../.schemas", "../../../.schemas"), Project.Read("lights/wall/torch"));
        Assert.Equal(crypt.Replace("\"props/torch\"", "\"lights/wall/torch\""), Project.Read("crypt"));
        Assert.False(Directory.Exists(Path.Combine(Project.Scenes, "props")));
    }

    [Fact]
    public void Moves_a_record_within_its_catalog()
    {
        string axe = Content("items/axe.json");

        Assert.Equal("items/axe is now in content/items/tools/axe.json.", DoesAndUndoes("move items/axe items/tools"));

        Assert.Equal(axe.Replace("\"../.schemas", "\"../../.schemas"), Content("items/tools/axe.json"));
        Project.Commands().Does("set items/axe weight 4");
        Assert.Contains("\"weight\": 4", Content("items/tools/axe.json"));
    }

    [Fact]
    public void Gives_the_file_of_a_record_the_name_of_its_id()
    {
        Project.WriteFile("content/items/a1.json", """{ "id": "saw" }""");

        Assert.Equal("items/saw is now in content/items/saw.json.", DoesAndUndoes("rename items/a1.json saw"));
    }

    [Fact]
    public void Changes_the_paths_to_a_schema_that_is_moved()
    {
        Project.WriteFile("content/notes/note.schema.json", "{}");
        Project.WriteFile("content/notes/first.json", """{ "$schema": "note.schema.json", "text": "note.schema.json" }""");

        Assert.StartsWith("notes/note.schema.json is now kinds/note.schema.json, also in 1 other file (content/notes/first.json).", DoesAndUndoes("move notes/note.schema.json kinds"));

        Assert.Equal("""{ "$schema": "../kinds/note.schema.json", "text": "note.schema.json" }""", Content("notes/first.json"));
    }

    [Fact]
    public void Keeps_the_byte_order_mark_of_a_text_file_it_changes_and_moves()
    {
        string file = Path.Combine(Project.Root, "content", "items", "axe.json");
        File.WriteAllBytes(file, [0xEF, 0xBB, 0xBF, .. File.ReadAllBytes(file)]);

        DoesAndUndoes("move items/axe items/tools");

        Assert.StartsWith("EFBBBF", Project.Files()["content/items/tools/axe.json"]);
    }

    [Theory]
    [InlineData("rename models/none.glb axe", "There's no models/none.glb in the content folder. A file is named by its path from there, such as models/axe.glb.")]
    [InlineData("rename ../launcher.json axe", "There's no ../launcher.json in the content folder. A file is named by its path from there, such as models/axe.glb.")]
    [InlineData("rename /models/axe.glb axe", "There's no /models/axe.glb in the content folder. A file is named by its path from there, such as models/axe.glb.")]
    [InlineData("rename .schemas/items.schema.json axe", "There's no .schemas/items.schema.json in the content folder. A file is named by its path from there, such as models/axe.glb.")]
    [InlineData("rename Models/axe.glb hatchet", "There's no Models/axe.glb in the content folder. It has models/axe.glb, and the case of a name counts.")]
    [InlineData("rename models props", "models is a folder, and only one file goes at a time. Name a file in it.")]
    [InlineData("rename models/axe.glb door.glb", "There's a content/models/door.glb already. Nothing is ever written over it.")]
    [InlineData("rename models/axe.glb Door.glb", "There's a content/models/door.glb already. Nothing is ever written over it.")]
    [InlineData("rename models/axe.glb bread", "There's a content/models/bread.glb.cook.json already. Nothing is ever written over it.", "content/models/bread.glb.cook.json", "content/models/bread.glb")]
    [InlineData("rename models/axe.glb axe.fbx", "axe.fbx would be another kind of file than axe.glb. Give it one that ends in .glb.")]
    [InlineData("rename models/axe.glb tools/axe.glb", "tools/axe.glb can't be a name, as a slash goes between folders. move puts a file in another one.")]
    [InlineData("rename models/axe.glb ..", ".. can't be a file's name on every system. Use letters, numbers and dashes, such as steel-axe.glb.")]
    [InlineData("rename models/axe.glb nul.glb", "nul.glb can't be a file's name on every system. Use letters, numbers and dashes, such as steel-axe.glb.")]
    [InlineData("rename notes/a.json cook", "notes/cook.json would say how content is cooked, as every file of such a name does. Pick another one.")]
    [InlineData("rename items/axe.json hatchet", "items/axe.json is called what the record in it is, items/axe. Use rename items/axe hatchet, which changes both and what names it.")]
    [InlineData("rename models/torch.glb.cook.json x", "models/torch.glb.cook.json says how models/torch.glb is cooked, and goes along with it. Name that file.")]
    [InlineData("rename models/gone.glb.cook.json x", "models/gone.glb.cook.json says how content is cooked, and what it's for hangs on where it is and what it's called. Move it by hand.")]
    [InlineData("move models/axe.glb models", "models/axe.glb is in content/models already.")]
    [InlineData("move models/axe.glb ../tools", "../tools can't be a folder in the content folder. Name one by its path from there, such as models/tools, or / for the content folder itself.")]
    [InlineData("move models/axe.glb C:/tools", "C:/tools can't be a folder in the content folder. Name one by its path from there, such as models/tools, or / for the content folder itself.")]
    [InlineData("move models/axe.glb .schemas", ".schemas can't be a folder in the content folder. Name one by its path from there, such as models/tools, or / for the content folder itself.")]
    [InlineData("move models/axe.glb Models/tools", "There's no folder content/Models, but there's content/models, and the case of a name counts. Write it as it is.")]
    [InlineData("move models/axe.glb notes/a.json", "content/notes/a.json is a file, so nothing can go in it.")]
    [InlineData("move models/axe.glb models/tools/axe.glb", "models/tools/axe.glb reads like a file. Name the folder alone that axe.glb goes in. rename gives it another name.")]
    [InlineData("move scenes/crypt.scene models", "scenes/crypt.scene is the scene crypt, and scenes have to be in scenes. Name a folder there, such as scenes/props.")]
    [InlineData("move items/axe scenes", "items/axe is in the catalog items, and what names it looks for it there. It can only go in a folder of items that's no catalog of its own.")]
    [InlineData("move notes/old.scene scenes", "notes/old.scene would be a scene in scenes, as every .scene file there is one. Name another folder.")]
    [InlineData("move items/axe weapons", "items/axe is in the catalog items, and what names it looks for it there. It can only go in a folder of items that's no catalog of its own.")]
    [InlineData("move notes/a.json items", "notes/a.json would be a record of items, as every JSON file there is one. Name another folder.")]
    [InlineData("move items/none tools", "items has no none. It has axe, bread, crypt-key, new, steel-axe and torch.")]
    [InlineData("move props/fern.gltf plants", "props/fern.gltf reads props/fern 1.bin by its path from the folder they're in, so it can't go to another one alone. Move them together by hand.")]
    [InlineData("move props/pot.obj plants", "props/pot.obj reads props/pot.mtl by its path from the folder they're in, so it can't go to another one alone. Move them together by hand.")]
    public void Refuses_what_would_break_something(string command, string why, string? also = null, string? without = null)
    {
        Project.WriteFile("content/notes/a.json", "{}");
        Project.WriteFile("content/notes/old.scene", "{}");
        Project.WriteFile("content/models/torch.glb.cook.json", "{}");
        Project.WriteFile("content/models/gone.glb.cook.json", "{}");
        Project.WriteFile("content/props/fern.gltf", """{ "buffers": [{ "uri": "fern%201.bin" }] }""");
        Project.WriteFile("content/props/fern 1.bin", "");
        Project.WriteFile("content/props/pot.obj", "# A pot.\nmtllib pot.mtl\n");
        Project.WriteFile("content/props/pot.mtl", "");
        if (also is not null)
        {
            Project.WriteFile(also, "{}");
            File.Delete(Path.Combine(Project.Root, without!));
        }

        Project.RefusesAndChangesNothing(command, why);
    }

    /// <summary>The sample's schema is the one the engine writes, which has more than one way to write a component, and null besides.</summary>
    [Fact]
    public void Follows_a_model_in_every_way_a_scene_names_one()
    {
        const string Names = """
            {
              "entities": {
                "plain": { "model": "models/flame.glb" },
                "whole": { "model": { "value": "models/flame.glb", "opacity": 0.5 }, "children": { "under": { "model": "models/flame.glb" } } },
                "lamp": { "scene": "props/torch", "bracket/model": "models/flame.glb", "flame/model": { "value": "models/flame.glb" }, "flame/pointLight": null },
              },
            }

            """;
        Project.Write("names", Names);
        string torch = Project.Read("props/torch");

        Assert.Equal("models/flame.glb is now models/fire.glb, also in 2 scenes (names and props/torch).", DoesAndUndoes("rename models/flame.glb fire.glb"));

        Assert.Equal(Names.Replace("models/flame.glb", "models/fire.glb"), Project.Read("names"));
        Assert.Equal(torch.Replace("models/flame.glb", "models/fire.glb"), Project.Read("props/torch"));
    }

    [Fact]
    public void Says_so_when_the_file_has_that_name_already()
    {
        Assert.Equal("models/axe.glb is already called that.", Project.Commands().Does("rename models/axe.glb axe").Text);
        Assert.False(File.Exists(Project.State("journal.jsonl")));
    }

    [Fact]
    public void Refuses_when_a_schema_is_gone_that_says_whether_something_names_the_file()
    {
        File.Delete(Path.Combine(Project.Root, "content", ".schemas", "scenes.schema.json"));

        // No scene has the axe in it, so nothing is unknown there.
        Project.Commands().Does("move models/axe.glb models/tools");
        Assert.Equal(
            "content/.schemas/scenes.schema.json is gone, so which values in the scene crypt name models/door.glb isn't known. Run the game from its source once, which writes it.",
            Project.Commands().Refuses("move models/door.glb models/tools"));

        // However many lines of code have it too, which are listed first.
        Project.WriteFile("Game/Bread.cs", string.Concat(Enumerable.Repeat("Load(\"models/bread.glb\");\n", 30)));
        Directory.Delete(Path.Combine(Project.Root, "content", ".schemas"), recursive: true);
        Assert.Equal(
            "content/items/bread.json has models/bread.glb in it, and there are no schemas in content/.schemas that say whether it names the file. Run the game from its source once, which writes them.",
            Project.Commands().Refuses("move models/bread.glb models/tools"));
        Assert.Equal(
            "There are no schemas in content/.schemas, so whether items/bread.json is a record isn't known. Run the game from its source once, which writes them.",
            Project.Commands().Refuses("move items/bread.json items/food"));
        Project.Commands().Does("rename scenes/props/torch.scene lamp");
        Assert.Contains("\"props/lamp\"", Project.Read("crypt"));
    }

    [Theory]
    [InlineData("content/items/axe.json", "{ \"id\": \"axe\", \"model\": \"models/axe.glb\" ")]
    [InlineData("content/scenes/yard.scene", "{ \"entities\": { \"a\": { \"model\": \"models/axe.glb\" } ")]
    public void Refuses_when_what_may_name_the_file_cannot_be_read(string file, string text)
    {
        Project.WriteFile(file, text);

        Project.RefusesAndChangesNothing("move models/axe.glb tools", $"{file} can't be read, so whether it names models/axe.glb isn't known. Fix it by hand first.");
    }

    [Theory]
    [InlineData("items/axe.json", FileShare.Read)]
    [InlineData("models/axe.glb", FileShare.Read)]
    [InlineData("models/axe.glb.cook.json", FileShare.Read)]
    public void Puts_everything_back_when_a_file_cannot_be_changed(string open, FileShare share)
    {
        Project.WriteFile("content/models/axe.glb.cook.json", "{}");
        using (new FileStream(Path.Combine(Project.Root, "content", open.Replace('/', Path.DirectorySeparatorChar)), FileMode.Open, FileAccess.Read, share))
        {
            // Only Windows keeps a file that's open from being moved.
            if (OperatingSystem.IsWindows())
            {
                Project.ChangesNothing(commands => Assert.StartsWith("The project's files couldn't be read or written: ", commands.Refuses("move models/axe.glb models/tools/small")));
                Assert.False(Directory.Exists(Path.Combine(Project.Root, "content", "models", "tools")));
            }
        }

        DoesAndUndoes("move models/axe.glb models/tools/small");
    }

    [Fact]
    public void Undo_keeps_what_was_changed_in_the_file_since()
    {
        Project.Commands().Does("move models/axe.glb models/tools");
        Project.WriteFile("content/models/tools/axe.glb", "Exported again.");

        Project.Commands().Does("undo");

        Assert.Equal("Exported again.", Content("models/axe.glb"));
        Assert.False(Directory.Exists(Path.Combine(Project.Root, "content", "models", "tools")));
    }

    [Fact]
    public void Undo_refuses_when_the_file_is_gone_or_its_place_is_taken()
    {
        Project.Commands("daniel").Does("rename models/axe.glb hatchet");
        Project.WriteFile("content/models/Axe.glb", "Another one.");
        Assert.Equal("Can't undo rename models/axe.glb hatchet: content/models/axe.glb was changed since, outside the editor.", Project.Commands("daniel").Refuses("undo"));

        File.Delete(Path.Combine(Project.Root, "content", "models", "Axe.glb"));
        Project.Commands("claude").Does("move models/hatchet.glb models/tools");
        Assert.Equal(
            "Can't undo rename models/axe.glb hatchet: content/models/hatchet.glb was changed since, by claude with move models/hatchet.glb models/tools.",
            Project.Commands("daniel").Refuses("undo"));

        Project.Commands("claude").Does("undo");
        var before = Project.Files();
        Project.Commands("daniel").Does("undo");
        Project.Commands("daniel").Does("redo");
        Assert.Equal(before, Project.Files());
    }

    [Fact]
    public void Undo_of_an_edit_says_who_moved_its_file_since()
    {
        Project.Commands("daniel").Does("scene set crypt lever transform.scale 1");
        Project.Commands("claude").Does("rename scenes/crypt.scene vault");

        Assert.Equal(
            "Can't undo scene set crypt lever transform.scale 1: entities.lever.transform.scale in content/scenes/crypt.scene was changed since, by claude with rename scenes/crypt.scene vault.",
            Project.Commands("daniel").Refuses("undo"));
    }

    [Fact]
    public void Keeps_a_record_out_of_a_catalog_inside_its_own()
    {
        Project.WriteFile("content/.schemas/items-traps.schema.json", ShopsSchema);
        Project.WriteFile("content/items/traps/dart.json", """{ "id": "dart" }""");

        Assert.EndsWith("It can only go in a folder of items that's no catalog of its own.", Project.Commands().Refuses("move items/axe items/traps"));
        Assert.StartsWith("items/traps/dart is in the catalog items/traps, ", Project.Commands().Refuses("move items/traps/dart items"));
        Project.Commands().Does("move items/traps/dart items/traps/small");
    }

    [Fact]
    public void Says_only_how_many_were_changed_when_they_are_many_and_lists_the_first_lines()
    {
        for (int i = 0; i < 30; i++)
        {
            Project.WriteFile($"content/items/r{i}.json", $$"""{ "id": "r{{i}}", "model": "models/axe.glb" }""");
        }

        Project.WriteFile("Game/Axes.cs", string.Concat(Enumerable.Repeat("Load(\"models/axe.glb#head\");\n", 30)));

        string[] lines = DoesAndUndoes("rename models/axe.glb hatchet").Split('\n');

        Assert.Equal("models/axe.glb is now models/hatchet.glb, also in 31 records.", lines[0]);
        Assert.Equal(["Game/Axes.cs:1", "Game/Axes.cs:20", "and more"], [lines[2], lines[^2], lines[^1]]);
    }

    /// <summary>One entity after the other, undo alone took 27 seconds.</summary>
    [Fact]
    public void A_model_that_1000_entities_name_is_renamed_and_given_back_within_a_second()
    {
        Project.Write("big", $"{{ \"entities\": {{ {string.Join(",\n", Enumerable.Range(0, 1000).Select(i => $"\"p{i}\": {{ \"model\": \"models/pillar.glb\" }}"))} }} }}");
        var commands = Project.Commands();

        SpeedBudget.Keeps(
            output,
            TimeSpan.FromSeconds(1),
            _ =>
            {
                commands.Does("rename models/pillar.glb post");
                commands.Does("undo");
            },
            _ => Assert.Contains("models/pillar.glb", Project.Read("big")));
    }

    [Fact]
    public void The_open_scene_follows_with_what_is_selected_and_where_the_camera_is()
    {
        var session = Project.Open("sarcophagus/lid");
        session.SelectSeveral(["lever", "sarcophagus/lid"]);
        session.Toggle("walls");
        session.Toggle("torch-left");
        session.Camera.Distance = 3f;
        string[] rows = [.. session.Rows.Select(row => row.Path)];
        var commands = new EditorCommands(session, author: "daniel");
        Assert.Equal("crypt", session.Name);

        commands.Does("rename scenes/crypt.scene vault");
        Check("vault");
        commands.Does("undo");
        Check("crypt");
        commands.Does("move scenes/crypt.scene scenes/old");
        Check("old/crypt");

        void Check(string name)
        {
            Assert.Equal(name, session.Name);
            Assert.Contains(name, session.Names);
            Assert.Empty(session.Problems);
            Assert.Equal("sarcophagus/lid", session.Selected);
            Assert.Equal(["lever", "sarcophagus/lid"], session.Selection);
            Assert.Equal(rows, session.Rows.Select(row => row.Path));
            Assert.Equal(3f, session.Camera.Distance);
        }
    }

    [Fact]
    public void The_open_scene_shows_a_moved_model_by_its_new_name()
    {
        var session = Project.Open();

        new EditorCommands(session).Does("move models/lever.glb models/tools");

        Assert.Equal("models/tools/lever.glb", session.Scene!.Find("lever")!.Model);
        Assert.Equal("crypt", session.Name);
    }
}
