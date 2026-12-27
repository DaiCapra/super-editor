using System.Numerics;
using System.Security.Cryptography;
using Rendition;
using Super.Ui;
using SuperEditor.Browser;
using SuperEditor.Commands;
using SuperEditor.Play;
using SuperEditor.Tests.Records;
using SuperEditor.Tests.SceneView;
using SuperEditor.Docking;

namespace SuperEditor.Tests.Browser;

public class ThumbnailTests
{
    private static readonly byte[] Red = [255, 0, 0, 255];
    private static readonly byte[] Blue = [0, 0, 255, 255];
    private static readonly byte[] Clear = [255, 0, 255, 0];

    /// <summary>The editor on a copy of the sample, with this folder of its files showing.</summary>
    private static RecordHost Start(string folder, Action<TempProject> before) => Show(RecordHost.Start(before: before), folder);

    /// <summary>The same with the project's own game to play, which was built with these models. Without any, it never was.</summary>
    private static RecordHost StartWithGame(string folder, params string[] built)
    {
        var project = Tests.Commands.CommandProject.Sample();
        if (built.Length > 0)
        {
            ModelPreviewHost.Build(project, built);
        }

        return Show(new RecordHost(project, Editor.Start(project.Open(), GamePlay.For(project.Root))), folder);
    }

    private static RecordHost Show(RecordHost host, string folder)
    {
        host.Click(DockHeader.TabId(EditorPanel.Files));
        host.Game.Files.Enter(folder);
        host.Run.Ticks(2);
        return host;
    }

    /// <summary>Writes a picture as a TGA file, which is only a header and its pixels.</summary>
    private static void WritePicture(TempProject project, string path, int width, int height, Func<int, int, byte[]> pixel)
    {
        string file = project.WriteFile("content/" + path, "");
        byte[] header = [0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, (byte)width, (byte)(width >> 8), (byte)height, (byte)(height >> 8), 32, 0x28];
        var written = File.GetLastWriteTimeUtc(file);
        File.WriteAllBytes(file, [.. header, .. Enumerable.Range(0, width * height).SelectMany(i => pixel(i % width, i / width) is var rgba ? new[] { rgba[2], rgba[1], rgba[0], rgba[3] } : [])]);
        File.SetLastWriteTimeUtc(file, written);
    }

    /// <summary>Plays until something is so, as the pictures are made beside the game.</summary>
    private static void Until(RecordHost host, Func<bool> so)
    {
        for (int i = 0; i < 5000 && !so(); i++)
        {
            host.Run.Ticks(1);
            Thread.Sleep(1);
        }

        Assert.True(so());
    }

    private static void UntilRest(RecordHost host) => Until(host, () => host.Game.Thumbnails.Rests);

    private static bool HasPicture(RecordHost host, string path) => host.Has(ContentGridPanel.PictureId(path));

    /// <summary>The picture on a file's tile, once there's one.</summary>
    private static GameImage Picture(RecordHost host, string path)
    {
        Until(host, () => HasPicture(host, path));
        return host.Game.Thumbnails.Of(host.Game.Files.Items.Single(item => item.Path == path))!;
    }

    private static byte[] At(GameImage picture, int x, int y) => picture.ReadPixels()[((y * picture.Width + x) * 4)..][..4];

    [Fact]
    public void A_texture_shows_itself_small_in_its_own_shape_and_colours()
    {
        using var host = Start("textures", project => WritePicture(project, "textures/wall.tga", 600, 300, (x, _) => x < 200 ? Red : x < 400 ? Blue : Clear));

        var picture = Picture(host, "textures/wall.tga");

        Assert.Equal((256, 128), (picture.Width, picture.Height));
        Assert.Equal(Red, At(picture, 40, 64));
        Assert.Equal(Blue, At(picture, 128, 10));
        Assert.Equal(0, At(picture, 230, 64)[3]);
    }

    [Fact]
    public void The_picture_takes_the_place_of_the_drawing_and_a_click_on_it_selects_the_file()
    {
        using var host = Start("textures", project => WritePicture(project, "textures/wall.tga", 8, 4, (_, _) => Red));
        Picture(host, "textures/wall.tga");
        var frame = host.Run.FrameOf(ContentGridPanel.PictureId("textures/wall.tga"));

        Assert.Equal(frame.Width, frame.Height);
        host.ClickAt(frame.Middle);

        Assert.Equal("textures/wall.tga", host.Game.Files.Selected);
    }

    [Fact]
    public void A_small_picture_is_the_average_of_the_light_and_takes_nothing_from_clear_parts()
    {
        byte[] checks = [.. Enumerable.Range(0, 16).SelectMany(i => (i + i / 4) % 2 == 0 ? new byte[] { 255, 255, 255, 255 } : [0, 0, 0, 255])];
        byte[] halfClear = [.. Enumerable.Range(0, 16).SelectMany(i => i % 2 == 0 ? Blue : Clear)];

        // Half the light is a byte of 188, and not of 128.
        Assert.Equal([188, 188, 188, 255], new ThumbnailPixels(4, 4, checks).Fit(2).Rgba[..4]);
        Assert.Equal([0, 0, 255, 128], new ThumbnailPixels(4, 4, halfClear).Fit(2).Rgba[..4]);
        Assert.Equal((3, 1), new ThumbnailPixels(10, 1, new byte[40]).Fit(3) is var thin ? (thin.Width, thin.Height) : default);
    }

    [Fact]
    public void A_file_with_no_picture_or_a_broken_one_keeps_the_drawing()
    {
        using var host = Start("", project =>
        {
            project.WriteFile("content/broken.png", "12345");
            project.WriteFile("content/empty.png", "");
            project.WriteFile("content/drip.ogg", "12345");
        });

        UntilRest(host);
        host.Run.Ticks(2);

        Assert.True(host.Has(ContentGridPanel.ItemId("broken.png")));
        Assert.Equal(0, host.Game.Thumbnails.Count);
    }

    [Fact]
    public void A_model_shows_what_the_game_was_built_with_in_the_middle_of_its_picture()
    {
        using var host = StartWithGame("models", "models/axe.glb", "models/broken.glb");

        var picture = Picture(host, "models/axe.glb");

        Assert.Equal((ThumbnailMaker.Side, ThumbnailMaker.Side), (picture.Width, picture.Height));
        var (left, top, right, bottom) = Solid(picture.ReadPixels(), picture.Width);
        Assert.InRange(left + right, picture.Width - 3, picture.Width + 3);
        Assert.InRange(top + bottom, picture.Height - 3, picture.Height + 3);
        Assert.InRange(Math.Max(right - left, bottom - top), picture.Width * 0.9f, picture.Width);
        UntilRest(host);
        Assert.False(HasPicture(host, "models/door.glb"));
    }

    [Fact]
    public void A_model_gets_its_picture_once_the_game_is_built()
    {
        using var host = StartWithGame("models");
        UntilRest(host);
        Assert.Equal(0, host.Game.Thumbnails.Count);

        ModelPreviewHost.Build(host.Project, "models/axe.glb");

        Picture(host, "models/axe.glb");
        Assert.Equal(1, host.Game.Thumbnails.Count);
    }

    [Fact]
    public void A_record_shows_the_model_it_names()
    {
        using var host = StartWithGame("items", "models/axe.glb");

        var record = Picture(host, "items/axe.json");
        UntilRest(host);
        Assert.False(HasPicture(host, "items/bread.json"));

        host.Game.Files.Enter("models");
        host.Run.Ticks(2);
        Assert.Equal(Picture(host, "models/axe.glb").ReadPixels(), record.ReadPixels());
    }

    [Fact]
    public void A_record_shows_a_model_that_is_named_inside_another_field_or_a_list()
    {
        const string model = """{ "type": "string", "x-super": { "kind": "modelRef" } }""";
        var project = Tests.Commands.CommandProject.Sample();
        project.WriteFile("content/.schemas/traps.schema.json", RecordHost.Schema($$"""
            "looks": { "type": "object", "properties": { "body": {{model}} } },
            "parts": { "type": "array", "items": {{model}} },
            "plain": { "type": "string" }
            """));
        project.WriteFile("content/traps/dart.json", """{ "id": "dart", "looks": { "body": "models/axe.glb" } }""");
        project.WriteFile("content/traps/pit.json", """{ "id": "pit", "parts": ["models/axe.glb"] }""");
        project.WriteFile("content/traps/rope.json", """{ "id": "rope", "plain": "models/axe.glb" }""");
        ModelPreviewHost.Build(project, "models/axe.glb");
        using var host = Show(new RecordHost(project, Editor.Start(project.Open(), GamePlay.For(project.Root))), "traps");

        Picture(host, "traps/dart.json");
        Picture(host, "traps/pit.json");
        UntilRest(host);
        Assert.False(HasPicture(host, "traps/rope.json"));
    }

    [Fact]
    public void A_file_that_changes_keeps_its_picture_until_it_has_the_new_one()
    {
        using var host = Start("textures", project => WritePicture(project, "textures/wall.tga", 8, 8, (_, _) => Red));
        Assert.Equal(Red, At(Picture(host, "textures/wall.tga"), 4, 4));

        WritePicture(host.Project, "textures/wall.tga", 8, 8, (_, _) => Blue);

        Until(host, () =>
        {
            Assert.True(HasPicture(host, "textures/wall.tga"));
            return At(Picture(host, "textures/wall.tga"), 4, 4).SequenceEqual(Blue);
        });
        Assert.Equal(1, host.Game.Thumbnails.Count);
    }

    [Fact]
    public void A_file_that_another_program_has_open_is_tried_again()
    {
        using var project = Tests.Commands.CommandProject.Sample();
        WritePicture(project, "textures/wall.tga", 8, 8, (_, _) => Red);
        using var held = new FileStream(Path.Combine(project.Root, "content", "textures", "wall.tga"), FileMode.Open, FileAccess.Read, FileShare.None);
        using var host = Show(new RecordHost(project, Editor.Start(project.Open())), "textures");
        UntilRest(host);
        Assert.False(HasPicture(host, "textures/wall.tga"));

        held.Dispose();

        Picture(host, "textures/wall.tga");
    }

    [Fact]
    public void Only_the_files_near_what_shows_get_a_picture_and_not_all_of_them_are_kept()
    {
        const int files = 1500;
        using var host = Start("many", project =>
        {
            for (int i = 0; i < files; i++)
            {
                WritePicture(project, $"many/{i}.tga", 2, 2, (x, y) => [(byte)i, (byte)(i >> 8), (byte)(x + y), 255]);
            }
        });
        Picture(host, "many/0.tga");
        UntilRest(host);
        int near = host.Game.Thumbnails.Count;
        Assert.InRange(near, host.Game.Files.Columns, files / 3);

        for (int i = 0; i < files; i += 100)
        {
            host.Game.Files.Select($"many/{i}.tga", reveal: true);
            Picture(host, $"many/{i}.tga");
            UntilRest(host);
        }

        Until(host, () => host.Game.Thumbnails.Count <= Thumbnails.Most + near * 2);
        Assert.True(host.Game.Thumbnails.Count >= Thumbnails.Most);

        // The first was let go meanwhile, and is there again when it's scrolled back to.
        host.Game.Files.Select("many/0.tga", reveal: true);
        Assert.Equal([0, 0, 0, 255], At(Picture(host, "many/0.tga"), 0, 0));
    }

    [Fact]
    public void A_picture_is_kept_for_the_next_start_and_made_again_when_its_file_is_broken()
    {
        using var project = Tests.Commands.CommandProject.Sample();
        WritePicture(project, "textures/wall.tga", 8, 8, (_, _) => Red);
        string key = ThumbnailCache.KeyOf("texture", Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(Path.Combine(project.Root, "content", "textures", "wall.tga")))));
        string file = Path.Combine(project.Root, StateFolder.Name, ThumbnailCache.Name, key);
        byte[] Shown()
        {
            // The host would delete the project with it.
            using var run = Editor.Start(project.Open());
            var host = Show(new RecordHost(project, run), "textures");
            byte[] shown = At(Picture(host, "textures/wall.tga"), 4, 4);
            UntilRest(host);
            return shown;
        }

        Assert.Equal(Red, Shown());
        Assert.True(File.Exists(file));

        // Another picture under its name shows that the second start doesn't make it.
        new ThumbnailCache(ProjectFolder.Of(project.Open().Folder!)).Write(key, new ThumbnailPixels(8, 8, [.. Enumerable.Repeat(Blue, 64).SelectMany(pixel => pixel)]));
        Assert.Equal(Blue, Shown());

        byte[] kept = File.ReadAllBytes(file);
        foreach (byte[] broken in new byte[][] { [], [1, 2, 3], kept[..^4], [.. kept[..^4], 0, 0, 0, 0] })
        {
            File.WriteAllBytes(file, broken);
            Assert.Equal(Red, Shown());
            Assert.NotEqual(broken, File.ReadAllBytes(file));
        }
    }

    [Fact]
    public void What_is_nearer_hides_the_rest_and_a_texture_gives_a_model_its_colours()
    {
        // A small red card is in front of the blue half of a big one, whose other half is clear. The red one is drawn first,
        // so it only shows when what's behind it doesn't go over it.
        var picture = ThumbnailModel.Draw(new ModelData
        {
            Vertices = [.. Card(4f, 0f, 0f), .. Card(1f, -2f, 1f)],
            Indices = [0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7],
            Parts = [new ModelPart { FirstIndex = 6, IndexCount = 6, Material = 1 }, new ModelPart { IndexCount = 6 }],
            Materials =
            [
                new ModelMaterial { BaseColor = Vector4.One, AlphaCutoff = 0.5f, BaseColorTexture = 0, NormalTexture = -1, SurfaceTexture = -1, EmissiveTexture = -1 },
                new ModelMaterial { BaseColor = new Vector4(1f, 0f, 0f, 1f), BaseColorTexture = -1, NormalTexture = -1, SurfaceTexture = -1, EmissiveTexture = -1 },
            ],
            Textures = [new TextureData { Width = 2, Height = 1, Kind = TextureKind.Color, Mips = [[.. Blue, .. Clear]] }],
        }, 64);

        Assert.NotNull(picture);
        int Count(Func<byte[], bool> fits) => picture.Rgba.Chunk(4).Count(fits);
        int red = Count(pixel => pixel is [> 100, 0, 0, 255]);
        int blue = Count(pixel => pixel is [0, 0, > 100, 255]);
        Assert.InRange(red, 50, blue / 2);
        Assert.DoesNotContain(picture.Rgba.Chunk(4), pixel => pixel[1] > 0);
        Assert.Contains(picture.Rgba.Chunk(4), pixel => pixel[3] == 0);
    }

    [Fact]
    public void A_model_with_no_size_has_no_picture()
    {
        var model = new ModelData
        {
            Vertices = new Vertex[3],
            Indices = [0, 1, 2],
            Parts = [new ModelPart { IndexCount = 3 }],
            Materials = [new ModelMaterial { BaseColor = Vector4.One, BaseColorTexture = -1, EmissiveTexture = -1 }],
            Textures = [],
        };

        Assert.Null(ThumbnailModel.Draw(model, 32));
    }

    /// <summary>A square that faces the front, reaching this far each way from a point this far to the right and forward.</summary>
    private static Vertex[] Card(float reach, float right, float forward) =>
    [
        new(new Vector3(right - reach, -reach, forward), Vector3.UnitZ, default, new Vector2(0f, 1f)),
        new(new Vector3(right + reach, -reach, forward), Vector3.UnitZ, default, new Vector2(0.999f, 1f)),
        new(new Vector3(right + reach, reach, forward), Vector3.UnitZ, default, new Vector2(0.999f, 0f)),
        new(new Vector3(right - reach, reach, forward), Vector3.UnitZ, default, new Vector2(0f, 0f)),
    ];

    /// <summary>The box round what isn't clear, in pixels.</summary>
    private static (int Left, int Top, int Right, int Bottom) Solid(byte[] rgba, int width)
    {
        var solid = Enumerable.Range(0, rgba.Length / 4).Where(i => rgba[i * 4 + 3] > 0).Select(i => (X: i % width, Y: i / width)).ToArray();
        Assert.NotEmpty(solid);
        return (solid.Min(at => at.X), solid.Min(at => at.Y), solid.Max(at => at.X), solid.Max(at => at.Y));
    }
}
