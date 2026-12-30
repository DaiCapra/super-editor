using Super;
using SuperEditor.Projects;
using SuperEditor.Remembering;

namespace SuperEditor.Tests.Projects;

public sealed class ProjectListTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly SetClock _clock = new();

    public void Dispose() => _folder.Dispose();

    private string Kept => Path.Combine(_folder.Root, "kept");

    /// <summary>The list as another run of the editor would read it.</summary>
    private ProjectList Read() => new(new EditorMemory(new UserData(Kept)).Of<KeptProjects>("The list of projects"), _clock);

    /// <summary>The same once its folders have been read.</summary>
    private ProjectList ReadAll()
    {
        var list = Read();
        list.Refresh();
        Wait(list);
        return list;
    }

    private static void Wait(ProjectList list) => Assert.True(SpinWait.SpinUntil(() =>
    {
        list.Update();
        return !list.Reading;
    }, TimeSpan.FromSeconds(10)));

    private string Game(string name, string? called = null)
    {
        _folder.WriteFile($"{name}/launcher.json", $$"""{ "name": "{{called ?? name}}", "gameProject": "src/{{name}}.csproj" }""");
        return Path.Combine(_folder.Root, name);
    }

    [Fact]
    public void Lists_the_last_opened_project_first_and_keeps_that_for_the_next_run()
    {
        var (first, second, added) = (Game("first", "First Game"), Game("second"), Game("added"));
        var list = Read();
        list.Add(added);
        list.Open(first);
        _clock.Now += TimeSpan.FromMinutes(1);
        list.Open(second);
        Assert.Equal([second, first, added], Read().Projects.Select(project => project.Folder));

        _clock.Now += TimeSpan.FromMinutes(1);
        list.Open(first);
        list.Refresh();
        Wait(list);
        var kept = Read().Projects;
        Assert.Equal([first, second, added], kept.Select(project => project.Folder));
        Assert.Equal("First Game", kept[0].Name);
        Assert.Equal(_clock.Now.UtcDateTime, kept[0].Opened);
        Assert.Null(kept[2].Opened);
    }

    [Fact]
    public void Still_says_a_folder_is_gone_once_it_is_opened_by_its_name_in_other_letters()
    {
        // Only Windows takes the two for one folder.
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        string gone = Path.Combine(_folder.Root, "gone");
        var list = Read();
        list.Add(gone);
        Wait(list);

        list.Open(gone.ToUpperInvariant());

        Assert.True(Assert.Single(list.Projects).Missing);
    }

    [Fact]
    public void Adding_a_project_that_is_listed_changes_nothing()
    {
        string game = Game("game");
        var list = Read();
        list.Open(game);
        list.Add(game);

        Assert.NotNull(Assert.Single(list.Projects).Opened);
    }

    [Fact]
    public void Says_which_folder_is_gone_and_removes_a_project_without_its_files()
    {
        string game = Game("game");
        string gone = Path.Combine(_folder.Root, "gone");
        var list = Read();
        list.Add(game);
        list.Add(gone);
        Wait(list);
        Assert.True(list.Projects.Single(project => project.Folder == gone).Missing);
        Assert.False(list.Projects.Single(project => project.Folder == game).Missing);

        list.Remove(game);
        Assert.Equal([gone], Read().Projects.Select(project => project.Folder));
        Assert.True(File.Exists(Path.Combine(game, "launcher.json")));
    }

    [Fact]
    public void Shows_what_it_remembers_until_the_folders_have_been_read()
    {
        string game = Game("game", "Old Name");
        var before = Read();
        before.Add(game);
        Assert.Equal("game", Assert.Single(before.Projects).Name);
        Wait(before);
        Game("game", "New Name");

        var list = Read();
        Assert.Equal("Old Name", Assert.Single(list.Projects).Name);
        list.Refresh();
        Assert.Equal("Old Name", Assert.Single(list.Projects).Name);
        Wait(list);
        Assert.Equal("New Name", Assert.Single(list.Projects).Name);

        // Opening it keeps the name for the next run too.
        list.Open(game);
        Assert.Equal("New Name", Assert.Single(Read().Projects).Name);
    }

    [Theory]
    [InlineData("""{ "Projects": null }""")]
    [InlineData("""{ "Projects": [null, { "Folder": null }, { "Folder": "" }] }""")]
    public void Starts_with_no_projects_from_a_file_that_was_edited_badly(string json)
    {
        _folder.WriteFile("kept/KeptProjects.json", json);
        var list = ReadAll();
        Assert.Empty(list.Projects);

        string game = Game("game");
        list.Open(game);
        Assert.Equal([game], Read().Projects.Select(project => project.Folder));
    }

    [Fact]
    public void Finds_the_project_a_folder_is_in()
    {
        string game = Game("game");
        _folder.WriteFile("game/src/Game.cs", "");
        _folder.WriteFile("plain/content/scenes/yard.scene", "{}");
        string plain = Path.Combine(_folder.Root, "plain");
        _folder.WriteFile("other/notes.txt", "");

        Assert.Equal(game, ProjectList.RootOf(game + Path.DirectorySeparatorChar));
        Assert.Equal(game, ProjectList.RootOf(Path.Combine(game, "src")));
        Assert.Equal(plain, ProjectList.RootOf(plain));
        Assert.Equal(plain, ProjectList.RootOf(Path.Combine(plain, "content", "scenes")));
        Assert.Null(ProjectList.RootOf(Path.Combine(_folder.Root, "other")));
        Assert.Null(ProjectList.RootOf(Path.Combine(_folder.Root, "nowhere")));
    }

    private sealed class SetClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
