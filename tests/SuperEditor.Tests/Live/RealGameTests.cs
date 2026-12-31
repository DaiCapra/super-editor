using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using SuperEditor.Commands;
using SuperEditor.Hierarchy;
using SuperEditor.Live;
using SuperEditor.Properties;
using SuperEditor.Records;
using SuperEditor.Scenes;

namespace SuperEditor.Tests.Live;

/// <summary>
/// Plays the real crypt inside a window no one sees, and changes a copy of its scenes. Its own content stays as it was, so
/// whatever changes in the game came over the link and from no cook.
/// </summary>
public class RealGameTests
{
    /// <summary>A test that needs a graphics card and a built game, so it only runs when it's told where that is.</summary>
    private sealed class RealGameFactAttribute : FactAttribute
    {
        public const string Variable = "SUPER_EDITOR_CRYPT";

        public RealGameFactAttribute()
        {
            if (!File.Exists(Environment.GetEnvironmentVariable(Variable)))
            {
                Skip = $"Build samples/crypt/src/Crypt and set {Variable} to its Crypt.exe to run this.";
            }
        }
    }

    [RealGameFact]
    public void Has_every_edit_at_once_while_it_plays_and_while_it_is_paused()
    {
        using var crypt = new Crypt();
        double slowest = 0;
        for (int i = 0; i < 2; i++)
        {
            var pillar = crypt.Find("pillars/pillar-1");
            Vector3 was = Place(pillar);
            slowest = Math.Max(slowest, crypt.Run($"scene set crypt pillars/pillar-1 transform.position [{i + 1}, 0, 7]", () => Place(crypt.Find("pillars/pillar-1")) == new Vector3(i + 1, 0f, 7f)));
            Assert.Equal(pillar.Id, crypt.Find("pillars/pillar-1").Id);
            crypt.Run("undo", () => Place(crypt.Find("pillars/pillar-1")) == was);
            crypt.Run("redo", () => Place(crypt.Find("pillars/pillar-1")) == new Vector3(i + 1, 0f, 7f));

            crypt.Run("""scene add crypt box { "transform": { "position": [0, 5, 0] } }""", () => crypt.Has("box"));
            crypt.Run("scene move crypt box pillars", () => crypt.Has("pillars/box") && !crypt.Has("box"));
            crypt.Run("scene remove crypt pillars/box", () => !crypt.Has("pillars/box"));
            crypt.Run("undo", () => crypt.Has("pillars/box"));
            crypt.Run("undo", () => crypt.Has("box") && !crypt.Has("pillars/box"));
            crypt.Run("undo", () => !crypt.Has("box"));

            // Every torch in the crypt is a copy of the prefab.
            int flames = crypt.Flames(6f);
            Assert.True(flames > 1, $"The crypt has {flames} torches.");
            crypt.Run("scene set props/torch.prefab torch/flame pointLight.range 9", () => crypt.Flames(9f) == flames);
            crypt.Run("undo", () => crypt.Flames(6f) == flames);

            Assert.Equal(i == 1, crypt.Game.Paused);
            crypt.Game.Pause();
            crypt.Until(() => crypt.Game.Paused, "the pause");
        }

        Assert.True(crypt.Game.CanTakeFiles);
        Assert.True(slowest < 250, $"An edit took {slowest:0} ms.");
    }

    /// <summary>What the game changed by itself stays when the file only changes something else.</summary>
    [RealGameFact]
    public void Keeps_where_something_went_in_the_game_when_it_is_turned_in_the_scene()
    {
        using var crypt = new Crypt();
        string id = crypt.Find("sarcophagus").Id;
        crypt.Game.Set(id, "transform", """{ "position": [1, 0, 2] }""", why => Assert.Null(why));
        crypt.Until(() => Place(crypt.Find("sarcophagus")) == new Vector3(1f, 0f, 2f), "the sarcophagus to move");

        crypt.Run("scene set crypt sarcophagus transform.rotation [0, 90, 0]", () => MathF.Abs(Values(crypt.Find("sarcophagus")).Rotation.Y - 90f) < 0.01f);

        Assert.Equal(new Vector3(1f, 0f, 2f), Place(crypt.Find("sarcophagus")));
    }

    [RealGameFact]
    public void Shows_a_lights_range_while_it_is_dragged_and_puts_it_back_while_it_is_paused_too()
    {
        using var crypt = new Crypt();
        var live = new LiveView(crypt.Game, crypt.Session);
        var moves = new LiveMoves(live, crypt.Session, crypt.Commands);
        string flame = crypt.Session.Whole!.Scene.All.First(entity => entity.Components.ContainsKey("pointLight")).Path;
        int flames = crypt.Flames(6f);

        for (int i = 0; i < 2; i++)
        {
            crypt.Session.Try([new TriedField(flame, "pointLight", "range", "9")]);
            Reaches(() => crypt.Flames(9f) == 1 && crypt.Flames(6f) == flames - 1, "one light to reach further");
            crypt.Session.StopTrying();
            Reaches(() => crypt.Flames(9f) == 0 && crypt.Flames(6f) == flames, "the light to be as it was");
            crypt.Game.Pause();
            crypt.Until(() => crypt.Game.Paused, "the pause");
        }

        void Reaches(Func<bool> done, string what) => crypt.Until(() =>
        {
            live.Follow();
            moves.Update();
            return done();
        }, what);
    }

    [RealGameFact]
    public void Shows_a_part_of_an_open_prefab_in_every_copy_while_it_is_dragged()
    {
        using var crypt = new Crypt();
        crypt.Session.Open("props/torch.prefab");
        var live = new LiveView(crypt.Game, crypt.Session);
        var moves = new LiveMoves(live, crypt.Session, crypt.Commands);
        int copies = live.Origins.CopiesOf("torch/flame").Count;
        Assert.Equal(crypt.Flames(6f), copies);
        Assert.True(copies > 1, $"The crypt has {copies} torches.");

        crypt.Session.Try("torch/flame", new Vector3(0f, 0.9f, 0f));
        Reaches(() => At(0.9f) == copies, "every flame to go up");
        crypt.Session.StopTrying();
        Reaches(() => At(0.481f) == copies, "every flame to be back");

        int At(float height) => live.Origins.CopiesOf("torch/flame").Count(copy => MathF.Abs(Place(crypt.Game.World.Entities[copy.Id]).Y - height) < 1e-3f);

        void Reaches(Func<bool> done, string what) => crypt.Until(() =>
        {
            live.Follow();
            moves.Update();
            return done();
        }, what);
    }

    [RealGameFact]
    public void Keeps_only_what_the_game_changed()
    {
        using var crypt = new Crypt();
        var live = new LiveView(crypt.Game, crypt.Session);
        var components = new ComponentSubject(crypt.Session, new HierarchyEdits(crypt.Session, crypt.Commands), new RecordFolder(ProjectFolder.Of(crypt.Session.Folder!)));
        var keep = new LiveKeep(live, new LiveValues(live, crypt.Session), crypt.Session, components, crypt.Commands);
        string[] all = [.. crypt.Session.Whole!.Scene.All.Select(entity => entity.Path)];
        Assert.True(all.Count(keep.Has) > 10, "The game has what the scene has.");
        Assert.Null(components.Problem);
        var before = all.SelectMany(Differing).ToList();
        Assert.True(before.Count == 0, string.Join('\n', before));

        string id = crypt.Find("sarcophagus").Id;
        crypt.Game.Set(id, "transform", """{ "position": [1, 0, 2] }""", why => Assert.Null(why));
        crypt.Until(() => Place(crypt.Find("sarcophagus")) == new Vector3(1f, 0f, 2f), "the sarcophagus to move");
        Assert.Equal(["sarcophagus transform.position"], Differing("sarcophagus").Select(line => line.Split(':')[0]));
        keep.Ask("sarcophagus");
        keep.Keep();

        Assert.True(crypt.Commands.Last is { Ok: true });
        Assert.Equal(new Vector3(1f, 0f, 2f), SceneTransform.Values(crypt.Session.Scene!.Find("sarcophagus")!)!.Value.Position);

        List<string> Differing(string key)
        {
            keep.Ask(key);
            return [.. keep.Differences.Select(one => $"{key} {one.Field}: {one.Saved} is {one.Now}")];
        }
    }

    [RealGameFact]
    public void Brings_one_entity_of_the_game_into_the_scene()
    {
        using var crypt = new Crypt();
        string id = crypt.Find("sarcophagus").Id;
        crypt.Game.Set(id, "transform", """{ "position": [1, 0, 2] }""", why => Assert.Null(why));
        crypt.Until(() => Place(crypt.Find("sarcophagus")) == new Vector3(1f, 0f, 2f), "the sarcophagus to move");

        crypt.Run($"scene bring crypt {id} coffin", () => crypt.Has("coffin"));

        Assert.Equal(new Vector3(1f, 0f, 2f), Place(crypt.Find("coffin")));
        Assert.Equal(
            crypt.Session.Scene!.Find("sarcophagus")!.Children.Select(child => child.Name),
            crypt.Session.Scene.Find("coffin")!.Children.Select(child => child.Name));
    }

    private static TransformValues Values(LiveEntity entity) => SceneTransform.Values(JsonDocument.Parse(entity.Components["transform"]).RootElement);

    private static Vector3 Place(LiveEntity entity) => Values(entity).Position;

    /// <summary>The crypt as it plays, with commands on a copy of its content.</summary>
    private sealed class Crypt : IDisposable
    {
        private readonly TempFolder _folder = new();
        private readonly HiddenWindow _window = new();
        private readonly StringBuilder _said = new();
        private readonly Process _process;

        public Crypt()
        {
            foreach (string file in Directory.EnumerateFiles(Path.Combine(Repository.Sample, "content"), "*", SearchOption.AllDirectories))
            {
                string copy = Path.Combine(_folder.Root, Path.GetRelativePath(Repository.Sample, file));
                Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                File.Copy(file, copy);
            }

            Session = SceneSession.Start(_folder.Root);
            Commands = new EditorCommands(Session, author: "daniel", running: Game);
            string exe = Environment.GetEnvironmentVariable(RealGameFactAttribute.Variable)!;
            var link = Game.Open(exe);
            Assert.NotEmpty(link);
            var start = new ProcessStartInfo(exe, [.. link, "--parent-window", $"{_window.Handle}", "--user-data", Path.Combine(_folder.Root, "user"), "--size", "320x180"])
            {
                WorkingDirectory = Path.GetDirectoryName(exe)!,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            _process = Process.Start(start)!;
            _process.OutputDataReceived += (_, line) => Note(line.Data);
            _process.ErrorDataReceived += (_, line) => Note(line.Data);
            _process.BeginOutputReadLine();
            _process.BeginErrorReadLine();
            Game.Watch(true);
            Until(() => Has("pillars/pillar-1"), "the crypt to open", seconds: 60);
        }

        public LiveGame Game { get; } = new();

        public SceneSession Session { get; }

        public EditorCommands Commands { get; }

        public LiveEntity Find(string path) => Game.World.Entities.Values.Single(entity => entity.Scene == "crypt" && entity.Path == path);

        public bool Has(string path) => Game.World.Entities.Values.Any(entity => entity.Scene == "crypt" && entity.Path == path);

        /// <summary>How many of the prefab's flames in the crypt shine this far.</summary>
        public int Flames(float range) => Game.World.Entities.Values.Count(entity =>
            entity.Components.TryGetValue("pointLight", out string? light) && light.Contains($"\"range\":{range:0}", StringComparison.Ordinal));

        /// <summary>Runs a command, waits until the game tells of what it did, and gives how many milliseconds that took.</summary>
        public double Run(string command, Func<bool> done)
        {
            Assert.False(done(), $"The game has it before: {command}");
            long from = Stopwatch.GetTimestamp();
            var result = Commands.Run(command);
            Assert.True(result.Ok, result.Text);
            Until(done, command);
            return Stopwatch.GetElapsedTime(from).TotalMilliseconds;
        }

        public void Until(Func<bool> done, string what, int seconds = 10)
        {
            var limit = DateTime.UtcNow.AddSeconds(seconds);
            for (Game.Update(); !done(); Game.Update())
            {
                Assert.True(DateTime.UtcNow < limit && !_process.HasExited, $"Waited for: {what}. The game said:\n{Said()}");
                Thread.Sleep(1);
            }
        }

        public void Dispose()
        {
            Game.Dispose();
            if (!_process.HasExited)
            {
                _process.Kill(entireProcessTree: true);
            }

            _process.WaitForExit();
            _process.Dispose();
            _window.Dispose();
            _folder.Dispose();
        }

        private string Said()
        {
            lock (_said)
            {
                return _said.ToString();
            }
        }

        private void Note(string? line)
        {
            lock (_said)
            {
                _said.AppendLine(line);
            }
        }
    }

    /// <summary>A window that's never shown, for the game's own to open inside, on a thread that answers for it.</summary>
    private sealed class HiddenWindow : IDisposable
    {
        private const uint Popup = 0x80000000;
        private const uint ClipChildren = 0x02000000;
        private const uint Quit = 0x0012;

        private readonly Thread _thread;
        private uint _id;

        public HiddenWindow()
        {
            using var made = new ManualResetEventSlim();
            _thread = new Thread(() =>
            {
                Handle = CreateWindowExW(0, "STATIC", "", Popup | ClipChildren, 0, 0, 320, 180, 0, 0, 0, 0);
                _id = GetCurrentThreadId();
                made.Set();
                while (GetMessageW(out var message, 0, 0, 0) > 0)
                {
                    DispatchMessageW(ref message);
                }

                DestroyWindow(Handle);
            }) { IsBackground = true };
            _thread.Start();
            made.Wait();
            Assert.NotEqual(0, Handle);
        }

        public nint Handle { get; private set; }

        public void Dispose()
        {
            PostThreadMessageW(_id, Quit, 0, 0);
            _thread.Join();
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Message
        {
            public nint Window;
            public uint Kind;
            public nint First;
            public nint Second;
            public uint Time;
            public int X;
            public int Y;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern nint CreateWindowExW(uint extended, string kind, string title, uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint data);

        [DllImport("user32.dll")]
        private static extern bool DestroyWindow(nint window);

        [DllImport("user32.dll")]
        private static extern int GetMessageW(out Message message, nint window, uint first, uint last);

        [DllImport("user32.dll")]
        private static extern nint DispatchMessageW(ref Message message);

        [DllImport("user32.dll")]
        private static extern bool PostThreadMessageW(uint thread, uint kind, nint first, nint second);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();
    }
}
