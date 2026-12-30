namespace SuperEditor.Projects;

/// <summary>
/// What the projects window does: it shows the projects that match what's typed, has one of them selected, and opens,
/// adds and removes them.
/// </summary>
/// <param name="projects">The projects to pick from.</param>
/// <param name="program">What starts the editor on the one that's picked.</param>
/// <param name="opened">What happens once the editor was started.</param>
public sealed class ProjectPicker(ProjectList projects, EditorProgram program, Action opened)
{
    private string? _picked;
    private bool _opened;

    /// <summary>The folder whose project is being looked for.</summary>
    private (string Folder, Task<string?> Root)? _finding;

    /// <summary>The project that's being opened, and why it couldn't be, once that's known.</summary>
    private (string Folder, Task<string?> Problem)? _opening;

    /// <summary>What's typed in the search field.</summary>
    public string Query { get; private set; } = "";

    /// <summary>Why the last thing asked for wasn't done, or null when it was.</summary>
    public string? Problem { get; private set; }

    /// <summary>Whether something is still being done in the background.</summary>
    public bool Working => projects.Reading || _finding is not null || _opening is not null;

    /// <summary>Whether a project is being opened.</summary>
    public bool Opening => _opened || _opening is not null;

    /// <summary>Whether there are any projects at all, whatever is typed.</summary>
    public bool Any => projects.Projects.Count > 0;

    /// <summary>The projects whose name or folder has what's typed in it.</summary>
    public IReadOnlyList<ListedProject> Shown { get; private set; } = projects.Projects;

    /// <summary>The project that Enter opens: the one that was picked, or else the first that shows.</summary>
    public ListedProject? Selected => Shown.FirstOrDefault(project => project.Folder == _picked) ?? Shown.FirstOrDefault();

    public void Search(string query)
    {
        Query = query;
        _picked = null;
        Filter();
    }

    public void Select(string folder) => _picked = folder;

    /// <summary>Selects the project this many rows further down, or up for a negative number.</summary>
    public void Step(int rows)
    {
        if (Selected is { } selected)
        {
            int at = Shown.ToList().IndexOf(selected);
            _picked = Shown[Math.Clamp(at + rows, 0, Shown.Count - 1)].Folder;
        }
    }

    /// <summary>Has the projects' folders read again, in the background.</summary>
    public void Refresh() => projects.Refresh();

    /// <summary>Takes in what was done in the background since the last tick.</summary>
    public void Update()
    {
        if (projects.Update())
        {
            Filter();
        }

        if (_finding is { Root.IsCompleted: true } found)
        {
            _finding = null;
            Take(found.Folder, found.Root.Result);
        }

        if (_opening is { Problem.IsCompleted: true } opening)
        {
            _opening = null;
            End(opening.Folder, opening.Problem.Result);
        }
    }

    /// <summary>
    /// Finds the project a folder is in, puts it in the list and selects it. It's opened with <see cref="Open"/>. The last
    /// folder counts when another is still being looked at.
    /// </summary>
    public void Add(string folder)
    {
        Problem = null;
        _finding = (folder, Task.Run(() => ProjectList.RootOf(folder)));
    }

    private void Take(string folder, string? root)
    {
        if (root is null)
        {
            Problem = $"There's no Super project in {folder}. A project's folder has a launcher.json or a content folder in it.";
            return;
        }

        projects.Add(root);
        Search("");

        // It can be in the list already, written in another case.
        _picked = Shown.FirstOrDefault(project => string.Equals(project.Folder, root, StringComparison.OrdinalIgnoreCase))?.Folder;
    }

    /// <summary>Says why something wasn't done.</summary>
    public void Refuse(string problem) => Problem = problem;

    public void Remove(string folder)
    {
        Problem = null;
        projects.Remove(folder);
        Filter();
    }

    /// <summary>Starts the editor on the selected project, in the background, as the folder can be slow to answer.</summary>
    public void Open()
    {
        // The window is still there for a moment, and a second Enter shouldn't open a second editor.
        if (_opened || _opening is not null || Selected is not { } project)
        {
            return;
        }

        Problem = null;
        string folder = project.Folder;
        _opening = (folder, Task.Run(() => Directory.Exists(folder) ? program.Start(folder) : $"There's no folder {folder}. It may have been moved."));
    }

    private void End(string folder, string? problem)
    {
        Problem = problem;
        if (problem is not null)
        {
            Refresh();
            return;
        }

        _opened = true;
        projects.Open(folder);
        opened();
    }

    private void Filter()
    {
        string query = Query.Trim();
        Shown =
        [
            .. projects.Projects.Where(project =>
                project.Name.Contains(query, StringComparison.OrdinalIgnoreCase) || project.Folder.Contains(query, StringComparison.OrdinalIgnoreCase)),
        ];
    }
}
