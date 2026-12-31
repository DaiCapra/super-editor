using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Text;
using SuperEditor.Play;
using SuperEditor.Tests.Play;

namespace SuperEditor.Tests.Live;

/// <summary>
/// Stands in for a running game with a link: it listens where the editor told the game to, says what a test has it say
/// and notes what the editor asks. The project around it is a <see cref="TempGame"/>.
/// </summary>
internal sealed class FakeLinkedGame : IDisposable
{
    private readonly ConcurrentQueue<string> _asked = new();
    private readonly CancellationTokenSource _ended = new();
    private readonly ConcurrentDictionary<string, string[]> _answers = new();
    private Socket? _listener;
    private Socket? _editor;

    public FakeLinkedGame(string launcher = TempGame.Launcher) => Project = new TempGame(launcher);

    public TempGame Project { get; }

    public GamePlay Play => Project.Play;

    /// <summary>Where the game was told to listen.</summary>
    public string Path { get; private set; } = "";

    /// <summary>
    /// What the editor asked since the last look, without the files it sent. Those have a number as any request has.
    /// </summary>
    public string[] TakeAsked() => [.. TakeAll().Where(line => !line.StartsWith("files ", StringComparison.Ordinal))];

    /// <summary>Everything the editor asked since the last look.</summary>
    public string[] TakeAll()
    {
        var asked = new List<string>();
        while (_asked.TryDequeue(out string? line))
        {
            asked.Add(line);
        }

        return [.. asked];
    }

    /// <summary>Has the game say these lines as soon as it's asked this, for an editor that waits for them.</summary>
    public void Answer(string request, params string[] lines) => _answers[request] = lines;

    /// <summary>Plays the game and answers the editor's call.</summary>
    /// <param name="step">What moves the editor on, or null when it's only the game's own part of it.</param>
    public void Start(Action? step = null, string hello = "super-link 1\ngame \"Demo\" 60\nplaying")
    {
        Listen();
        Say(hello.Split('\n'));
        Until(() => Play.Live.Linked, "the editor to have the link", step);
    }

    /// <summary>Plays the game and waits for the editor to call, and says nothing yet.</summary>
    public void Listen()
    {
        // What a build leaves beside a game with content.
        Project.WriteFile(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Project.Exe)!, "content.dev.json"), "{}");
        var arguments = Project.PlayThroughBuild().Command.Arguments;
        Path = arguments[arguments.ToList().IndexOf("--link") + 1];
        _listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        _listener.Bind(new UnixDomainSocketEndPoint(Path));
        _listener.Listen();
        _editor = _listener.Accept();
        var reader = new StreamReader(new NetworkStream(_editor), Encoding.UTF8);
        new Thread(() =>
        {
            try
            {
                while (reader.ReadLineAsync(_ended.Token).AsTask().GetAwaiter().GetResult() is { } line)
                {
                    _asked.Enqueue(line);
                    if (_answers.TryGetValue(line, out string[]? answer))
                    {
                        Say(answer);
                    }
                }
            }
            catch (Exception ended) when (ended is IOException or OperationCanceledException or ObjectDisposedException)
            {
                // The editor hung up, or the test is over.
            }
        }) { IsBackground = true }.Start();
    }

    public void Say(params string[] lines) => _editor!.Send(Encoding.UTF8.GetBytes(string.Concat(lines.Select(line => line + "\n"))));

    /// <summary>Waits for the editor to ask for the entities and answers with these lines, as of a tick.</summary>
    public void Tell(int request, Action? step, params string[] lines)
    {
        Until(() => _asked.Contains("watch entities"), "the editor to ask for the entities", step);
        TakeAsked();
        Say([$"ok {request}", .. lines, "tick 10"]);
        Until(() => Play.Live.World.Tick == 10, "the editor to hear of the entities", step);
    }

    public void Until(Func<bool> done, string what, Action? step = null) => TempGame.Until(Play, done, what, step);

    /// <summary>Hangs up, as a game that ends does.</summary>
    public void HangUp()
    {
        _ended.Cancel();
        _editor?.Dispose();
        _listener?.Dispose();
    }

    public void Dispose()
    {
        HangUp();
        Play.Dispose();
        Project.Dispose();
    }
}
