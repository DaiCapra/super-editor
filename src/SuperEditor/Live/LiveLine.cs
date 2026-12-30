using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Text;

namespace SuperEditor.Live;

/// <summary>
/// The line to a running game: it calls the socket file the game was told to listen at until the game answers, and then
/// passes lines both ways. A thread of its own waits for the game, so asking and reading here never does. It waits on
/// the socket's asynchronous calls, as closing one under a blocking call can wait for good on a Mac.
/// </summary>
internal sealed class LiveLine : IDisposable
{
    /// <summary>
    /// How many lines wait for the editor. With that many it reads no more, and then the game leaves out what's between:
    /// an editor in the background gets fewer steps of the world and not a growing pile of old ones.
    /// </summary>
    private const int MostLines = 50_000;

    private static readonly TimeSpan CallAgain = TimeSpan.FromMilliseconds(50);

    private readonly string _path;
    private readonly string _opening;
    private readonly BlockingCollection<string> _lines = new(MostLines);
    private readonly CancellationTokenSource _ended = new();
    private volatile Socket? _socket;

    /// <param name="path">Where the game listens.</param>
    /// <param name="opening">What's said the moment the game answers, which is before it plays its first tick.</param>
    public LiveLine(string path, string opening = "")
    {
        _path = path;
        _opening = opening;
        new Thread(Run) { IsBackground = true, Name = "Game link" }.Start();
    }

    /// <summary>Whether the game hung up and everything it said has been read.</summary>
    public bool Gone => _lines.IsCompleted;

    /// <summary>The next line the game said, if there is one.</summary>
    public bool TryRead(out string line) => _lines.TryTake(out line!);

    /// <summary>Says a line to the game. A game that's gone doesn't hear it.</summary>
    public void Send(string line)
    {
        try
        {
            _socket?.Send(Encoding.UTF8.GetBytes(line + "\n"));
        }
        catch (Exception gone) when (gone is SocketException or ObjectDisposedException)
        {
            // The reader finds that out too, and says so.
        }
    }

    public void Dispose()
    {
        _ended.Cancel();
        _socket?.Dispose();
    }

    private void Run()
    {
        try
        {
            using var socket = Call();
            using var reader = new StreamReader(new NetworkStream(socket), Encoding.UTF8);
            while (reader.ReadLineAsync(_ended.Token).AsTask().GetAwaiter().GetResult() is { } line)
            {
                _lines.Add(line, _ended.Token);
            }
        }
        catch (Exception ended) when (ended is IOException or SocketException or ObjectDisposedException or OperationCanceledException)
        {
            // The game is gone, or the editor let go.
        }

        _lines.CompleteAdding();
    }

    /// <summary>Calls until the game answers, as it takes a moment to start.</summary>
    private Socket Call()
    {
        while (true)
        {
            _ended.Token.ThrowIfCancellationRequested();
            var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            try
            {
                socket.ConnectAsync(new UnixDomainSocketEndPoint(_path), _ended.Token).AsTask().GetAwaiter().GetResult();
                if (_opening.Length > 0)
                {
                    socket.Send(Encoding.UTF8.GetBytes(_opening));
                }

                _socket = socket;
                if (_ended.IsCancellationRequested)
                {
                    socket.Dispose();
                }

                return socket;
            }
            catch (SocketException)
            {
                socket.Dispose();
                _ended.Token.WaitHandle.WaitOne(CallAgain);
            }
        }
    }
}
