using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Super;
using Super.Testing;
using SuperEditor.Projects;

namespace SuperEditor.Tests.Projects;

public sealed class ProjectsWindowTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly List<string[]> _started = [];
    private readonly string _forest;
    private readonly string _harbour;
    private HeadlessRun<ProjectsGame>? _run;

    public ProjectsWindowTests()
    {
        _forest = Game("forest", "Forest");
        _harbour = Game("harbour", "Harbour");
    }

    private HeadlessRun<ProjectsGame> Run => _run ??= Start();

    public void Dispose()
    {
        _run?.Dispose();
        _folder.Dispose();
    }

    private string Game(string folder, string name)
    {
        _folder.WriteFile($"{folder}/launcher.json", $$"""{ "name": "{{name}}", "gameProject": "Game.csproj" }""");
        return Path.Combine(_folder.Root, folder);
    }

    private HeadlessRun<ProjectsGame> Start(Action<ProcessStartInfo>? start = null, FolderDialog? dialog = null)
    {
        var run = HeadlessGame.Create<ProjectsGame>(1, services => services
            .AddSingleton(new Graphics { Screen = { UnfocusedMaxFramesPerSecond = 10 } })
            .AddSingleton(new UserData(Path.Combine(_folder.Root, "kept")))
            .AddSingleton(new EditorProgram(start ?? (info => _started.Add([.. info.ArgumentList]))))
            .AddSingleton(dialog ?? new FolderDialog(_ => null)));
        run.Ticks(2);
        return run;
    }

    /// <summary>Lets the window go on until nothing is being done in the background.</summary>
    private void Settle()
    {
        Assert.True(SpinWait.SpinUntil(() =>
        {
            Run.Ticks(1);
            return !Run.Game.Picker.Working;
        }, TimeSpan.FromSeconds(10)));
        Run.Ticks(2);
    }

    private void Add(string folder)
    {
        Run.Game.Picker.Add(folder);
        Settle();
    }

    /// <summary>Adds both games, and leaves the search field as it starts. They're listed by name, as neither was opened.</summary>
    private void AddBoth()
    {
        Add(_harbour);
        Add(_forest);
    }

    /// <summary>The project the editor was started on. A test run by .NET's own program has the editor's file before it.</summary>
    private string Started() => Assert.Single(_started)[^1];

    [Fact]
    public void Opens_a_project_with_a_double_click_and_closes()
    {
        AddBoth();
        Run.Click(ProjectsWindow.RowId(_harbour));
        Assert.Equal(_harbour, Run.Game.Picker.Selected!.Folder);
        Assert.Empty(_started);

        // Long after the first, a second click is a single one again.
        Run.Ticks(60);
        Run.Click(ProjectsWindow.RowId(_harbour));
        Assert.Empty(_started);
        Run.Click(ProjectsWindow.RowId(_harbour));
        Settle();

        Assert.Equal(_harbour, Started());
        Assert.True(Run.Game.Closed);
        Assert.Equal(_harbour, new UserData(Path.Combine(_folder.Root, "kept")).Get<KeptProjects>().Projects.Single(project => project.Opened is not null).Folder);
    }

    [Fact]
    public void Goes_on_while_a_project_is_slow_to_open_and_opens_it_once()
    {
        using var answer = new ManualResetEventSlim();
        int starts = 0;
        _run = Start(_ =>
        {
            Interlocked.Increment(ref starts);
            answer.Wait(TimeSpan.FromSeconds(10));
        });
        AddBoth();
        try
        {
            Run.Press(Key.Enter, Key.Enter);
            Assert.True(Run.Shows("Opening…"));
            Assert.False(Run.Game.Closed);
        }
        finally
        {
            answer.Set();
        }

        Settle();
        Assert.True(Run.Game.Closed);
        Assert.Equal(1, starts);
    }

    [WindowsFact]
    public void Keeps_to_its_full_speed_while_the_folder_dialog_is_open_and_adds_what_is_picked()
    {
        using var answer = new ManualResetEventSlim();
        _run = Start(dialog: new FolderDialog(_ =>
        {
            answer.Wait(TimeSpan.FromSeconds(10));
            return _forest;
        }));
        var screen = Run.Service<Graphics>().Screen;
        int before = screen.UnfocusedMaxFramesPerSecond;
        Assert.NotEqual(-1, before);
        try
        {
            Run.Click(ProjectsWindow.AddId);
            Run.Ticks(5);
            Assert.Equal(-1, screen.UnfocusedMaxFramesPerSecond);
            Assert.False(Run.Has(ProjectsWindow.RowId(_forest)));
        }
        finally
        {
            answer.Set();
        }

        Assert.True(SpinWait.SpinUntil(() =>
        {
            Run.Ticks(1);
            return Run.Has(ProjectsWindow.RowId(_forest));
        }, TimeSpan.FromSeconds(10)));
        Assert.Equal(before, screen.UnfocusedMaxFramesPerSecond);
    }

    [Fact]
    public void Opens_the_selected_project_with_its_button()
    {
        AddBoth();
        Run.Click(ProjectsWindow.RowId(_harbour));
        Run.Click(ProjectsWindow.OpenId);
        Settle();

        Assert.Equal(_harbour, Started());
    }

    [Fact]
    public void Finds_a_project_as_it_is_typed_and_opens_it_once_with_Enter()
    {
        AddBoth();
        Run.Type("HARB");
        Assert.True(Run.Has(ProjectsWindow.RowId(_harbour)));
        Assert.False(Run.Has(ProjectsWindow.RowId(_forest)));

        Run.Press(Key.Enter, Key.Enter);
        Settle();
        Assert.Equal(_harbour, Started());
    }

    [Fact]
    public void Says_that_nothing_matches_and_opens_nothing()
    {
        AddBoth();
        Run.Type("zebra");
        Run.Press(Key.Enter);
        Settle();

        Assert.True(Run.Shows("No projects match."));
        Assert.Empty(_started);
    }

    [Fact]
    public void Moves_through_the_projects_with_the_arrows_and_stops_at_the_ends()
    {
        AddBoth();
        Run.Press(Key.Up, Key.Up);
        Assert.Equal(_forest, Run.Game.Picker.Selected!.Folder);
        Run.Press(Key.Down, Key.Down, Key.Down);
        Assert.Equal(_harbour, Run.Game.Picker.Selected!.Folder);
        Run.Press(Key.Up, Key.Enter);
        Settle();

        Assert.Equal(_forest, Started());
    }

    [Fact]
    public void Takes_a_project_out_of_the_list_with_its_button()
    {
        AddBoth();
        Run.Click(ProjectsWindow.RemoveId(_forest));

        Assert.False(Run.Has(ProjectsWindow.RowId(_forest)));
        Assert.True(Run.Has(ProjectsWindow.RowId(_harbour)));
        Assert.True(Directory.Exists(_forest));
        Assert.Empty(_started);
    }

    [Fact]
    public void Refuses_a_folder_with_no_project_in_it()
    {
        Assert.True(Run.Has(ProjectsWindow.EmptyId));
        _folder.WriteFile("other/notes.txt", "");
        string other = Path.Combine(_folder.Root, "other");
        Add(other);

        Assert.True(Run.Shows($"There's no Super project in {other}. A project's folder has a launcher.json or a content folder in it."));
        Assert.True(Run.Has(ProjectsWindow.EmptyId));

        Add(_forest);
        Assert.False(Run.Has(ProjectsWindow.ProblemId));
    }

    [Fact]
    public void Says_when_a_projects_folder_is_gone_and_opens_nothing()
    {
        AddBoth();
        Directory.Delete(_forest, recursive: true);
        Run.Press(Key.Enter);
        Settle();

        Assert.True(Run.Shows($"There's no folder {_forest}. It may have been moved."));
        Assert.True(Run.Shows("Folder not found"));
        Assert.Empty(_started);
        Assert.False(Run.Game.Closed);
    }

    [Fact]
    public void Stays_open_and_says_why_when_the_editor_cannot_start()
    {
        _run = Start(_ => throw new Win32Exception("Access is denied."));
        AddBoth();
        Run.Press(Key.Enter);
        Settle();

        Assert.True(Run.Shows("The editor couldn't be started: Access is denied."));
        Assert.False(Run.Game.Closed);
        Assert.All(Run.Game.Picker.Shown, project => Assert.Null(project.Opened));
    }

    [WindowsFact]
    public void Finds_each_button_of_its_title_bar_where_it_is_drawn()
    {
        float width = Run.ScreenSize.X;
        foreach (var (id, part) in new[] { ("minimize", TitleBarPart.Minimize), ("maximize", TitleBarPart.Maximize), ("close", TitleBarPart.Close) })
        {
            var frame = Run.FrameOf(id);
            Assert.Equal(part, ProjectsTitleBar.PartAt(frame.X + 1f, frame.Y + 1f, width));
            Assert.Equal(part, ProjectsTitleBar.PartAt(frame.Right - 1f, frame.Bottom - 1f, width));
            Assert.NotEqual(part, ProjectsTitleBar.PartAt(frame.X - 1f, frame.Y + 1f, width));
        }
    }

    [Fact]
    public void Says_when_a_project_was_opened_by_the_persons_own_clock()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("da-DK");
            var zone = TimeZoneInfo.CreateCustomTimeZone("two", TimeSpan.FromHours(2), "two", "two");
            var now = new DateTime(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);

            Assert.Equal("Not opened yet", ProjectRow.When(null, now, zone));

            // Half past midnight on the 4th there, and still the 3rd in UTC.
            Assert.Equal("Today 00:30", ProjectRow.When(new DateTime(2026, 5, 3, 22, 30, 0), now, zone));
            Assert.Equal("Yesterday", ProjectRow.When(new DateTime(2026, 5, 3, 21, 30, 0), now, zone));
            Assert.Equal("1 May 2026", ProjectRow.When(new DateTime(2026, 5, 1, 12, 0, 0), now, zone));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Goes_back_to_the_projects_from_the_editor(bool withKeys)
    {
        using var editor = Editor.Start(program: new EditorProgram(info => _started.Add([.. info.ArgumentList])));
        if (withKeys)
        {
            editor.Input.Hold(Key.LeftShift);
            editor.PressWith(Key.LeftControl, Key.O);
        }
        else
        {
            editor.Click("open-projects");
        }

        Assert.DoesNotContain(Assert.Single(_started), argument => !argument.EndsWith(".dll", StringComparison.Ordinal));
    }

    [WindowsFact]
    public void Has_Windows_dialog_pick_folders()
    {
        if (OperatingSystem.IsWindows())
        {
            // Showing it would open a window, so this stops at the dialog as it's made for that.
            object?[] options = [0u];
            var thread = new Thread(() =>
            {
                object dialog = typeof(FolderDialog).GetMethod("Make", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, null)!;
                typeof(FolderDialog).GetNestedType("IFileDialog", BindingFlags.NonPublic)!.GetMethod("GetOptions")!.Invoke(dialog, options);
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.Equal(0x60u, (uint)options[0]! & 0x60u);
        }
    }
}
