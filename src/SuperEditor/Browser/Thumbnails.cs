using System.Collections.Concurrent;
using Super;
using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Play;
using SuperEditor.Records;

namespace SuperEditor.Browser;

/// <summary>
/// Small pictures of the project's files, for the content browser to show in place of a drawing of their kind. A picture
/// is made beside the interface once a view asks for it, so there are only ever some of the files near what shows.
/// </summary>
public sealed class Thumbnails
{
    /// <summary>
    /// How many ticks after it was last asked for a picture still counts as near what shows. A view asks once a frame, and
    /// a window in the background has fewer of those than ticks.
    /// </summary>
    public const int NearFor = 30;

    /// <summary>How many pictures are kept for when they're scrolled back to, besides those that are near.</summary>
    public const int Most = 200;

    /// <summary>How many are made one after the other before what's asked for by then goes first.</summary>
    private const int Together = 4;

    /// <summary>How many ticks pass between looks at whether the game was built again, and tries of a file that couldn't be read.</summary>
    private const int LookEvery = 120;

    private readonly Content _content;
    private readonly ThumbnailMaker? _maker;
    private readonly string? _manifest;
    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private readonly List<Entry> _waiting = [];
    private readonly ConcurrentQueue<(Entry Entry, MadeThumbnail Made)> _made = [];
    private Task _making = Task.CompletedTask;
    private FileStamp _build;
    private long _tick;

    public Thumbnails(SceneSession session, RecordSession records, GamePlay play, Content content)
    {
        _content = content;
        if (records.HasProject)
        {
            string? built = play.Profile?.ContentFolder(GameBuild.Configuration);
            _maker = new ThumbnailMaker(ProjectFolder.Of(session.Folder!), built, session.Folder);
            _manifest = built is null ? null : ThumbnailMaker.ManifestIn(built);
            LookAtBuild();
        }
    }

    /// <summary>How many files have a picture now, for a test to look at.</summary>
    public int Count => _entries.Values.Count(entry => entry.Picture is not null);

    /// <summary>Whether every picture that was asked for is made or can't be, for a test to wait for.</summary>
    public bool Rests => _waiting.Count == 0 && _making.IsCompleted && _made.IsEmpty;

    /// <summary>
    /// The picture of a file, or null while there's none. Asking is what has it made and keeps it, so a view asks again on
    /// every update. A file that changed keeps the picture it had until there's a new one.
    /// </summary>
    public GameImage? Of(ContentItem item)
    {
        if (_maker is null || item.Kind is not (FileKind.Texture or FileKind.Model or FileKind.Record or FileKind.Prefab))
        {
            return null;
        }

        if (!_entries.TryGetValue(item.Path, out var entry))
        {
            _entries.Add(item.Path, entry = new Entry(item.Path));
        }

        entry.Asked = _tick;
        var source = new Source(item, item.Kind == FileKind.Texture ? default : _build);
        if (entry.Source != source)
        {
            if (!_waiting.Contains(entry))
            {
                entry.Since = _tick;
                _waiting.Add(entry);
            }

            entry.Source = source;
        }

        return entry.Picture;
    }

    /// <summary>
    /// Takes in what was made in the background, which is a few pictures at most, and has the next ones made. It's called
    /// once a tick, so nothing more is made once the editor ends.
    /// </summary>
    public void Update()
    {
        if (_maker is null)
        {
            return;
        }

        _tick++;
        while (_made.TryDequeue(out var made))
        {
            Take(made.Entry, made.Made);
        }

        if (_tick % LookEvery == 0)
        {
            LookAtBuild();
            // A prefab can look otherwise after a change to another one that it places, which its own file doesn't tell.
            foreach (var entry in _entries.Values.Where(entry => entry.TryAgain || (entry.Source?.Item.Kind == FileKind.Prefab && IsNear(entry) && !_waiting.Contains(entry))))
            {
                entry.TryAgain = false;
                entry.Source = null;
            }

            LetGo();
        }

        if (_waiting.Count > 0 && _making.IsCompleted)
        {
            MakeNext(_maker);
        }
    }

    private void LookAtBuild() => _build = _manifest is null ? default : FileStamp.Of(_manifest);

    /// <summary>Has those made that were asked for last. What went out of sight before its turn came isn't made at all.</summary>
    private void MakeNext(ThumbnailMaker maker)
    {
        foreach (var gone in _waiting.Where(entry => !IsNear(entry)))
        {
            gone.Source = null;
        }

        _waiting.RemoveAll(entry => entry.Source is null);
        (Entry Entry, ContentItem Item)[] next = [.. _waiting.OrderByDescending(entry => entry.Since).Take(Together).Select(entry => (entry, entry.Source!.Value.Item))];
        _waiting.RemoveAll(entry => next.Any(taken => taken.Entry == entry));
        if (next.Length > 0)
        {
            _making = Task.Run(() =>
            {
                foreach (var (entry, item) in next)
                {
                    _made.Enqueue((entry, maker.Make(item)));
                }
            });
        }
    }

    /// <summary>
    /// Has a file show what was made of it. The views look at what they show before each frame is drawn, so none still
    /// has the picture that's let go.
    /// </summary>
    private void Take(Entry entry, MadeThumbnail made)
    {
        entry.TryAgain = made.TryAgain;
        if (made.TryAgain || made.Key == entry.Key || _entries.GetValueOrDefault(entry.Path) != entry)
        {
            return;
        }

        Drop(entry);
        entry.Key = made.Key;
        entry.Picture = made.Picture is { } picture ? _content.UiImages.Image(picture.Width, picture.Height, picture.Rgba) : null;
    }

    /// <summary>Lets go of the pictures that weren't asked for longest, when more than enough are kept.</summary>
    private void LetGo()
    {
        foreach (var entry in _entries.Values.Where(entry => !IsNear(entry)).OrderByDescending(entry => entry.Asked).Skip(Most).ToArray())
        {
            Drop(entry);
            _entries.Remove(entry.Path);
        }
    }

    private void Drop(Entry entry)
    {
        if (entry.Picture is { } picture)
        {
            _content.UiImages.Unload(picture);
            entry.Picture = null;
        }
    }

    private bool IsNear(Entry entry) => _tick - entry.Asked <= NearFor;

    /// <summary>What a picture is made from: the file as it was listed, and the game's build for one that shows a model.</summary>
    private readonly record struct Source(ContentItem Item, FileStamp Build);

    /// <summary>A file that a picture was asked for.</summary>
    private sealed class Entry(string path)
    {
        public string Path => path;

        /// <summary>What the picture was last asked for from, or null when it's to be asked for again.</summary>
        public Source? Source { get; set; }

        /// <summary>The tick it was last asked for in, and the one since which it waits for a new picture.</summary>
        public long Asked { get; set; }
        public long Since { get; set; }

        public string? Key { get; set; }
        public GameImage? Picture { get; set; }
        public bool TryAgain { get; set; }
    }
}
