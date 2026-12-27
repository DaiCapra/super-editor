using Super;
using Super.Testing;
using Super.Ui;
using SuperEditor.Browser;
using SuperEditor.Play;
using SuperEditor.SceneView;
using SuperEditor.Tests.Commands;
using SuperEditor.Tests.SceneView;
using SuperEditor.Docking;

namespace SuperEditor.Tests.Browser;

/// <summary>What shows of the selected file itself. A test has no window, so there's no picture to look at, but what's asked to be drawn and played is known.</summary>
public class FilePreviewTests
{
    private const string Axe = "models/axe.glb";
    private const string Wall = "looks/wall.tga";
    private const string Drip = "looks/drip.wav";

    /// <summary>The editor on a project whose game was built with the axe, showing a folder with a file of every kind.</summary>
    private sealed class Host(TempProject project, HeadlessRun<EditorGame> run) : EditorHost<EditorGame>(project, run)
    {
        public ContentBrowser Files => Game.Files;

        /// <summary>The game that turns the model, or null while there's none.</summary>
        public InnerGame<ModelPreviewGame>? Model => Run.Service<InnerGames>().Running.OfType<InnerGame<ModelPreviewGame>>().SingleOrDefault();

        /// <summary>What there is to see of the selected file.</summary>
        public FileLooks Looks => Game.Preview.Look(Files.Item!);

        public static Host Start(bool hasGame = true)
        {
            var project = CommandProject.Sample();
            project.WriteBytes(Wall, Tga(40, 20, alpha: 255));
            project.WriteBytes("looks/glass.tga", Tga(10, 10, alpha: 128));
            project.WriteBytes(Drip, Wav(seconds: 2f));
            project.WriteFile("content/looks/sky.hdr", "no picture");
            project.WriteFile("content/looks/torn.wav", "RIFF1234WAVE");
            project.WriteFile("content/looks/notes.txt", "a");
            ModelPreviewHost.Build(project, Axe);
            var host = new Host(project, Editor.Start(project.Open(), play: hasGame ? GamePlay.For(project.Root) : null));
            host.Click(DockHeader.TabId(EditorPanel.Files));
            return host;
        }

        /// <summary>Selects a file as a click does.</summary>
        public void Pick(string path)
        {
            Files.Enter(ContentFolder.Above(path));
            Run.Ticks(200);
            Click(ContentGridPanel.ItemId(path));
            Run.Ticks(1);
        }

        /// <summary>Plays until something is so, as files are read beside the game.</summary>
        public void Until(Func<bool> so)
        {
            for (int i = 0; i < 5000 && !so(); i++)
            {
                Run.Ticks(1);
                Thread.Sleep(1);
            }

            Assert.True(so());
        }

        /// <summary>Selects a texture and waits for its picture.</summary>
        public GameImage PictureOf(string path)
        {
            Pick(path);
            Until(() => Looks.Picture is not null);
            Run.Ticks(1);
            return Looks.Picture!;
        }

        /// <summary>Selects the sound and plays it with the panel's button.</summary>
        public void PlayDrip()
        {
            Pick(Drip);
            Until(() => Has(FilePreviewView.PlayId));
            Click(FilePreviewView.PlayId);
            Until(() => Run.Sounds.Count == 1);
        }

        public void AssertSilent()
        {
            Run.Ticks(10);
            Assert.Empty(Run.Sounds);
        }

        public bool IsLetGo(GameImage image)
        {
            try
            {
                Run.Service<Content>().UiImages.Unload(image);
                return false;
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException)
            {
                return true;
            }
        }
    }

    [Fact]
    public void A_texture_shows_as_wide_as_the_panel_in_its_own_shape_with_its_size_in_pixels()
    {
        using var host = Host.Start();

        host.PictureOf(Wall);

        var frame = host.Run.FrameOf(FilePreviewView.PictureId);
        Assert.Equal(276f, frame.Width);
        Assert.Equal(138f, frame.Height);
        Assert.True(host.Shows("40 × 20 pixels"));
        Assert.False(host.Looks.SeeThrough);

        host.PictureOf("looks/glass.tga");
        Assert.True(host.Looks.SeeThrough);
        Assert.True(host.Shows("10 × 10 pixels"));
    }

    [Fact]
    public void A_file_that_can_not_be_read_says_why()
    {
        using var host = Host.Start();

        host.Pick("looks/sky.hdr");
        host.Until(() => host.Has(FilePreviewView.NoteId));
        Assert.Contains(host.Run.ShownText, text => text.Text.StartsWith("sky.hdr isn't a picture this can read"));
        Assert.False(host.Has(FilePreviewView.PictureId));

        host.Pick("looks/torn.wav");
        host.Until(() => host.Shows("torn.wav isn't a sound this can read. Use WAV, OGG or MP3."));
        Assert.False(host.Has(FilePreviewView.PlayId));
    }

    [Fact]
    public void A_texture_that_changes_on_disk_shows_anew_and_the_old_picture_is_let_go()
    {
        using var host = Host.Start();
        var before = host.PictureOf(Wall);

        host.Project.WriteBytes(Wall, Tga(30, 60, alpha: 255));
        host.Until(() => host.Shows("30 × 60 pixels"));

        Assert.NotSame(before, host.Looks.Picture);
        Assert.Equal((30, 60), (host.Looks.Picture!.Width, host.Looks.Picture.Height));
        Assert.True(host.IsLetGo(before));
    }

    [Fact]
    public void A_picture_is_let_go_when_another_file_is_selected_or_the_files_go_away()
    {
        using var host = Host.Start();
        var wall = host.PictureOf(Wall);
        var glass = host.PictureOf("looks/glass.tga");
        Assert.True(host.IsLetGo(wall));

        host.Session.Select("door");
        host.Run.Ticks(3);
        Assert.True(host.IsLetGo(glass));

        host.Pick("looks/glass.tga");
        host.Until(() => host.Looks.Picture is not null);
    }

    [Fact]
    public void A_big_texture_is_shown_smaller_and_says_its_own_size()
    {
        using var host = Host.Start();
        host.Project.WriteBytes("looks/big.tga", Tga(4100, 10, alpha: 255));

        var picture = host.PictureOf("looks/big.tga");

        Assert.Equal((2048, 5), (picture.Width, picture.Height));
        Assert.True(host.Shows("4100 × 10 pixels"));
        Assert.Equal(new byte[] { 200, 100, 50, 255 }, picture.ReadPixels()[..4]);
    }

    [Fact]
    public void A_clear_pixel_lends_no_colour_to_a_picture_made_smaller()
    {
        using var host = Host.Start();
        byte[] file = Tga(4096, 2, alpha: 255);
        for (int i = 18; i < file.Length; i += 8)
        {
            (file[i], file[i + 1], file[i + 2], file[i + 3]) = (0, 255, 0, 0);
        }

        host.Project.WriteBytes("looks/half.tga", file);

        var picture = host.PictureOf("looks/half.tga");

        Assert.Equal((2048, 1), (picture.Width, picture.Height));
        Assert.Equal(new byte[] { 200, 100, 50, 128 }, picture.ReadPixels()[..4]);
    }

    [Fact]
    public void A_model_turns_and_rests_once_nothing_shows_it()
    {
        using var host = Host.Start();
        Assert.Null(host.Model);

        host.Pick(Axe);
        host.Until(() => host.Model is { Hidden: false });
        Assert.Equal(Axe, host.Model!.Game.Shown);
        Assert.True(host.Has(FilePreviewView.PictureId));
        var before = host.Model.Game.Place.Rotation;
        host.Run.Ticks(10);
        Assert.NotEqual(before, host.Model.Game.Place.Rotation);

        host.Pick(Wall);
        host.Run.Ticks(ModelPreview.RestAfter + 2);
        Assert.True(host.Model is { Hidden: true, Paused: true });

        host.Pick(Axe);
        host.Until(() => host.Model is { Hidden: false });
        host.Session.Select("door");
        host.Run.Ticks(ModelPreview.RestAfter + 3);
        Assert.True(host.Model is { Hidden: true, Paused: true });
    }

    [Fact]
    public void A_model_says_so_when_the_game_was_never_built_or_there_is_none()
    {
        using (var host = Host.Start())
        {
            host.Pick("models/bread.glb");
            host.Until(() => host.Shows("The game's last build doesn't have this model. Play the game to see it here."));
        }

        using (var host = Host.Start(hasGame: false))
        {
            host.Pick(Axe);
            Assert.True(host.Has(FilePreviewView.NoteId));
            Assert.Null(host.Model);
        }
    }

    [Fact]
    public void A_sound_plays_once_and_its_button_stops_it()
    {
        using var host = Host.Start();
        host.PlayDrip();
        Assert.True(host.Shows("2.0 seconds"));
        Assert.True(host.Shows("Stop"));
        Assert.Equal("drip.wav", Assert.Single(host.Run.Sounds).Clip);

        host.Click(FilePreviewView.PlayId);
        host.AssertSilent();
        Assert.True(host.Shows("Play"));

        // It starts from its beginning again, and ends by itself.
        host.Click(FilePreviewView.PlayId);
        host.Until(() => host.Run.Sounds.Count == 1);
        int ticks = 0;
        for (double at = 0; host.Run.Sounds is [var sound]; at = sound.Seconds)
        {
            Assert.True(sound.Seconds >= at, "It started over.");
            Assert.InRange(++ticks, 0, 3 * host.Run.Time.TicksPerSecond);
            host.Run.Ticks(1);
        }

        Assert.InRange(ticks / (double)host.Run.Time.TicksPerSecond, 1.8, 2.1);
        Assert.True(host.Shows("Play"));
    }

    [Fact]
    public void A_sound_ends_when_another_file_is_selected_or_the_files_go_away()
    {
        using var host = Host.Start();
        host.PlayDrip();
        host.Pick(Wall);
        host.AssertSilent();

        host.PlayDrip();
        host.Session.Select("door");
        host.Run.Ticks(2);
        host.AssertSilent();
        host.Pick(Drip);
        host.AssertSilent();
    }

    [Fact]
    public void A_sound_that_changed_plays_as_it_is_now()
    {
        using var host = Host.Start();
        host.PlayDrip();

        host.Project.WriteBytes(Drip, Wav(seconds: 0.5f));
        host.Until(() => host.Shows("0.5 seconds"));
        host.AssertSilent();
        host.Click(FilePreviewView.PlayId);

        host.Until(() => host.Run.Sounds.Count == 1);
        host.Until(() => host.Run.Sounds.Count == 0);
    }

    [Fact]
    public void A_sound_the_engine_refuses_says_why_when_it_is_played()
    {
        using var host = Host.Start();
        byte[] deep = Wav(seconds: 1f);
        deep[34] = 24;
        host.Project.WriteBytes("looks/deep.wav", deep);
        host.Pick("looks/deep.wav");
        host.Until(() => host.Has(FilePreviewView.PlayId));

        host.Click(FilePreviewView.PlayId);

        host.Until(() => host.Has(FilePreviewView.NoteId));
        Assert.Contains(host.Run.ShownText, text => text.Text.StartsWith("deep.wav: only 16-bit PCM"));
        Assert.True(host.Shows("Play"));
    }

    [Theory]
    [InlineData(0.25f, "0.25 seconds")]
    [InlineData(12f, "12.0 seconds")]
    [InlineData(59.97f, "1:00")]
    [InlineData(205.4f, "3:25")]
    public void Says_a_length_to_read_at_a_glance(float seconds, string text)
    {
        using var host = Host.Start();
        host.Project.WriteBytes(Drip, Wav(seconds));

        host.Pick(Drip);

        host.Until(() => host.Shows(text));
    }

    [Fact]
    public void Space_shows_the_file_large_and_space_escape_or_a_click_beside_it_closes_it()
    {
        using var host = Host.Start();
        Assert.False(host.Has(LargePreview.WindowId));
        host.Press(Key.Space);
        Assert.False(host.Has(LargePreview.WindowId));

        host.PictureOf(Wall);
        foreach (var close in new Action[]
        {
            () => host.Press(Key.Space),
            () => host.Press(Key.Escape),
            () => host.Click(LargePreview.CloseId),
            () => host.ClickAt(host.Run.FrameOf(LargePreview.ScrimId) is var all ? new(all.X + 4f, all.Y + 4f) : default),
        })
        {
            host.Press(Key.Space);
            host.Run.Ticks(1);
            Assert.True(host.Has(LargePreview.WindowId));
            Assert.Contains(host.Run.ShownText, text => text.Text == "wall.tga" && text.Frame.Y < host.Run.FrameOf(LargePreview.PictureId).Y);
            Assert.True(host.Run.FrameOf(LargePreview.PictureId).Width > 500f);

            close();
            host.Run.Ticks(1);
            Assert.False(host.Has(LargePreview.WindowId));
            Assert.Equal(Wall, host.Files.Selected);
        }

        host.Press(Key.Escape);
        Assert.Null(host.Files.Selected);
    }

    [Fact]
    public void The_arrows_step_to_the_next_file_while_it_shows_large()
    {
        using var host = Host.Start();
        host.Files.Size = 0f;
        host.Pick(Drip);
        host.Press(Key.Space);
        host.Until(() => host.Has(LargePreview.PlayId));

        // By name: drip, glass, notes, sky, torn and wall. A list goes on with the arrows to the sides too.
        host.Press(Key.Down);
        Assert.Equal("looks/glass.tga", host.Files.Selected);
        host.Until(() => host.Looks.Picture is not null);
        Assert.True(host.Has(LargePreview.PictureId));

        host.Press(Key.Right);
        host.Run.Ticks(1);
        Assert.Equal("looks/notes.txt", host.Files.Selected);
        Assert.True(host.Shows("There's no preview of a file."));

        host.Press(Key.Down);
        host.Until(() => host.Has(LargePreview.NoteId));
        host.Press(Key.Left);
        host.Press(Key.Left);
        host.Press(Key.Left);
        Assert.Equal(Drip, host.Files.Selected);
        Assert.True(host.Has(LargePreview.WindowId));
    }

    [Fact]
    public void The_large_preview_closes_when_the_files_go_away()
    {
        using var host = Host.Start();
        host.PictureOf(Wall);
        host.Press(Key.Space);
        host.Run.Ticks(1);
        Assert.True(host.Has(LargePreview.WindowId));

        host.Session.Select("door", reveal: true);
        host.Game.Panels.Show(EditorPanel.Scene);
        host.Run.Ticks(3);
        Assert.False(host.Has(LargePreview.WindowId));

        host.Click(DockHeader.TabId(EditorPanel.Files));
        Assert.False(host.Has(LargePreview.WindowId));
        Assert.Equal(Wall, host.Files.Selected);
    }

    [Theory]
    [InlineData(Axe)]
    [InlineData(Wall)]
    [InlineData(Drip)]
    public void A_double_click_enter_or_the_button_opens_the_large_preview(string path)
    {
        using var host = Host.Start();
        host.Pick(path);
        host.Click(ContentGridPanel.ItemId(path));
        host.Run.Ticks(2);
        Assert.True(host.Has(LargePreview.WindowId));
        Assert.True(host.Files.Showing);

        host.Press(Key.Escape);
        host.Press(Key.Enter);
        host.Run.Ticks(1);
        Assert.True(host.Has(LargePreview.WindowId));

        host.Press(Key.Escape);
        host.Click(FilePanel.OpenId);
        host.Run.Ticks(1);
        Assert.True(host.Has(LargePreview.WindowId));
    }

    [Fact]
    public void One_game_draws_the_model_in_the_panel_and_large()
    {
        using var host = Host.Start();
        host.Pick(Axe);
        host.Until(() => host.Model is { Hidden: false });
        var small = host.Model;

        host.Press(Key.Space);
        host.Run.Ticks(5);

        Assert.True(host.Has(LargePreview.PictureId));
        Assert.Same(small, host.Model);
        Assert.False(small!.Hidden);
    }

    [Fact]
    public void A_sound_plays_from_the_large_preview_too()
    {
        using var host = Host.Start();
        host.Pick(Drip);
        host.Press(Key.Space);
        host.Until(() => host.Has(LargePreview.PlayId));

        host.Click(LargePreview.PlayId);
        host.Until(() => host.Run.Sounds.Count == 1);
        Assert.True(host.Has(LargePreview.WindowId));

        host.Click(LargePreview.PlayId);
        host.AssertSilent();
    }

    /// <summary>A picture in one colour as a TGA file, which has its pixels as they are.</summary>
    internal static byte[] Tga(int width, int height, byte alpha)
    {
        byte[] file = new byte[18 + width * height * 4];
        file[2] = 2;
        file[12] = (byte)width;
        file[13] = (byte)(width >> 8);
        file[14] = (byte)height;
        file[15] = (byte)(height >> 8);
        file[16] = 32;
        file[17] = 8;
        for (int i = 18; i < file.Length; i += 4)
        {
            (file[i], file[i + 1], file[i + 2], file[i + 3]) = (50, 100, 200, alpha);
        }

        return file;
    }

    private static byte[] Wav(float seconds) => TestWav.Make(8000, 1, [.. Enumerable.Range(0, (int)(8000 * seconds)).Select(i => MathF.Sin(i * 0.3f) * 0.5f)], asFloat: false);
}

/// <summary>Files that aren't text, for the previews' tests.</summary>
internal static class ProjectBytes
{
    /// <summary>Writes a file in the project's content folder.</summary>
    public static void WriteBytes(this TempProject project, string path, byte[] bytes)
    {
        string file = Path.Combine(project.Root, "content", path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file, bytes);
    }
}
