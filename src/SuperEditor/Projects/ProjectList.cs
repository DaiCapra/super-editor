using SuperEditor.Play;
using SuperEditor.Remembering;
using SuperEditor.Scenes;

namespace SuperEditor.Projects;

/// <summary>A project in the list, with what its folder says of it now.</summary>
/// <param name="Folder">The project's folder.</param>
/// <param name="Name">What its game is called, or the folder's name when it has no game that says.</param>
/// <param name="Opened">When it was last opened, or null when it never was.</param>
/// <param name="Missing">Whether the folder isn't there, such as on a drive that isn't plugged in.</param>
public sealed record ListedProject(string Folder, string Name, DateTime? Opened, bool Missing);

/// <summary>
/// The projects that were opened or added before, the last opened one first. The list is the person's own: taking a
/// project out of it leaves the project's files alone.
/// </summary>
/// <remarks>
/// What's remembered shows at once. The folders are read in the background, each by itself, as one on a drive that's
/// asleep or a network that's gone can take many seconds. Everything else is called from the window's own thread.
/// </remarks>
public sealed class ProjectList
{
    private const string ContentFolder = "content";

    private static readonly StringComparison SameFolder = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private readonly Remembered<KeptProjects> _kept;
    private readonly TimeProvider _clock;

    /// <summary>The folders that are being read.</summary>
    private readonly Dictionary<string, Task<FolderFacts>> _reads = new(StringComparer.FromComparison(SameFolder));

    /// <summary>The folders that weren't there when they were last read.</summary>
    private readonly HashSet<string> _missing = new(StringComparer.FromComparison(SameFolder));

    public ProjectList(Remembered<KeptProjects> kept, TimeProvider? clock = null)
    {
        _kept = kept;
        _clock = clock ?? TimeProvider.System;
        Projects = List();
    }

    /// <summary>What a folder said of its project.</summary>
    private readonly record struct FolderFacts(string? Name, bool Missing);

    /// <summary>The projects as far as they're known. It's a new list whenever anything in it changes.</summary>
    public IReadOnlyList<ListedProject> Projects { get; private set; }

    /// <summary>Whether any folder is still being read.</summary>
    public bool Reading => _reads.Count > 0;

    /// <summary>
    /// The project a folder is or is in, or null when it's in none. A project has a <c>launcher.json</c> or a
    /// <c>content</c> folder.
    /// </summary>
    public static string? RootOf(string folder)
    {
        string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        if (!Directory.Exists(full))
        {
            return null;
        }

        if (File.Exists(Path.Combine(full, GameProfile.FileName)) || Directory.Exists(Path.Combine(full, ContentFolder)))
        {
            return full;
        }

        return GameProfile.FindRoot(full) ?? (SceneFolder.Locate(full).Folder.Project is { } project && Directory.Exists(Path.Combine(project, ContentFolder)) ? project : null);
    }

    /// <summary>Has the folders read again, as one can have come, gone or got another name. <see cref="Update"/> takes what they say.</summary>
    public void Refresh()
    {
        foreach (var project in Kept())
        {
            Read(project.Folder);
        }
    }

    /// <summary>Takes in the folders that have been read since the last time, and says whether there were any.</summary>
    public bool Update()
    {
        var done = _reads.Where(read => read.Value.IsCompleted).ToList();
        if (done.Count == 0)
        {
            return false;
        }

        var named = new List<(KeptProject Project, string Name)>();
        foreach (var (folder, read) in done)
        {
            _reads.Remove(folder);
            var facts = read.Result;
            if (facts.Missing)
            {
                _missing.Add(folder);
            }
            else
            {
                _missing.Remove(folder);
            }

            if (facts.Name is { } name && Find(folder) is { } project && project.Name != name)
            {
                named.Add((project, name));
            }
        }

        if (named.Count > 0)
        {
            _kept.Change(_ => named.ForEach(each => each.Project.Name = each.Name));
        }

        Projects = List();
        return true;
    }

    /// <summary>Puts a project in the list, unless it's there already.</summary>
    public void Add(string folder)
    {
        if (Find(folder) is null)
        {
            Change(projects => projects.Add(new KeptProject { Folder = folder }));
            Read(folder);
        }
    }

    /// <summary>Notes that a project was opened now, which puts it first.</summary>
    public void Open(string folder) => Change(projects =>
    {
        string? name = Find(folder)?.Name;
        projects.RemoveAll(project => IsAt(project, folder));
        projects.Add(new KeptProject { Folder = folder, Name = name, Opened = _clock.GetUtcNow().UtcDateTime });
    });

    /// <summary>Takes a project out of the list. Its files stay.</summary>
    public void Remove(string folder) => Change(projects => projects.RemoveAll(project => IsAt(project, folder)));

    private static bool IsAt(KeptProject? project, string folder) => string.Equals(project?.Folder, folder, SameFolder);

    private KeptProject? Find(string folder) => _kept.Value.Projects?.Find(project => IsAt(project, folder));

    private void Read(string folder)
    {
        if (!_reads.ContainsKey(folder))
        {
            _reads.Add(folder, Task.Run(() => FactsOf(folder)));
        }
    }

    private void Change(Action<List<KeptProject>> change)
    {
        // A file edited by hand can have null in the list's place.
        _kept.Change(value => change(value.Projects ??= []));
        Projects = List();
    }

    private IEnumerable<KeptProject> Kept() => (_kept.Value.Projects ?? []).Where(project => !string.IsNullOrWhiteSpace(project?.Folder));

    private IReadOnlyList<ListedProject> List() =>
    [
        .. Kept()
            .Select(project => new ListedProject(
                project.Folder,
                string.IsNullOrWhiteSpace(project.Name) ? Path.GetFileName(Path.TrimEndingDirectorySeparator(project.Folder)) : project.Name,
                project.Opened,
                _missing.Contains(project.Folder)))
            .OrderByDescending(project => project.Opened ?? DateTime.MinValue)
            .ThenBy(project => project.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(project => project.Folder, StringComparer.Ordinal),
    ];

    private static FolderFacts FactsOf(string folder) => !Directory.Exists(folder)
        ? new FolderFacts(null, Missing: true)
        : new FolderFacts(File.Exists(Path.Combine(folder, GameProfile.FileName)) ? GameProfile.Read(folder).Profile?.Name : null, Missing: false);
}
