using System.Numerics;
using Super;
using Super.Testing;
using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Tests.Commands;
using static SuperEditor.Tests.RunHelp;

namespace SuperEditor.Tests.Records;

/// <summary>The editor on a copy of the sample project, and what a person does with its records.</summary>
internal sealed class RecordHost : IDisposable
{
    private RecordHost(TempProject project, SceneSession session, HeadlessRun<EditorGame> run)
    {
        Project = project;
        Session = session;
        Run = run;
    }

    public TempProject Project { get; }

    public SceneSession Session { get; }

    public HeadlessRun<EditorGame> Run { get; }

    /// <summary>Starts the editor with a record's form showing, or with the open scene for null. Without a runner, the commands are the real ones.</summary>
    /// <param name="before">What to do to the project's files first.</param>
    public static RecordHost Start(string? record = null, ICommandRunner? commands = null, Action<TempProject>? before = null)
    {
        var project = CommandProject.Sample();
        before?.Invoke(project);
        var session = project.Open();
        var host = new RecordHost(project, session, Editor.Start(session, commands: commands));
        if (record is not null)
        {
            host.Run.Game.Records.Reveal(record);
            host.Run.Ticks(3);
        }

        return host;
    }

    public string FileOf(string item) => Path.Combine(Project.Root, "content", "items", item + ".json");

    public string Text(string item) => File.ReadAllText(FileOf(item));

    /// <summary>Changes the text of an item's file as a text editor does, and gives the editor time to see it.</summary>
    public void Rewrite(string item, string was, string now)
    {
        string text = Text(item);
        Assert.Contains(was, text);
        TempFolder.Write(FileOf(item), text.Replace(was, now));
        Run.Ticks(130);
    }

    /// <summary>What the control for a field has in it.</summary>
    public string? Value(string field) => Run.Element("edit:" + field).Value;

    public bool Has(string id) => RunHelp.Has(Run, id);

    public bool Shows(string text) => Run.ShownText.Any(shown => shown.Text == text);

    public void Click(string id) => ClickAt(Run, Middle(Run.FrameOf(id)));

    /// <summary>Clicks a field and types this in place of what it had, and stays in it.</summary>
    public void Type(string field, string text)
    {
        Click("edit:" + field);
        PressWithControl(Key.A);
        if (text.Length == 0)
        {
            Press(Key.Backspace);
        }

        Run.Input.Type(text);
        Run.Ticks(2);
    }

    public void Enter(string field, string text)
    {
        Type(field, text);
        Press(Key.Enter);
    }

    /// <summary>Picks one from the list that a field's control opens.</summary>
    public void Pick(string field, string choice)
    {
        Click("edit:" + field);
        ClickAt(Run, Middle(Run.Elements.Single(element => element.Role == UiRole.MenuItem && element.Label == choice).Frame));
    }

    public void Press(Key key)
    {
        Run.Input.Press(key);
        Run.Ticks(3);
    }

    public void PressWithControl(Key key)
    {
        Run.Input.Hold(Key.LeftControl);
        Run.Input.Press(key);
        Run.Ticks(1);
        Run.Input.Release(Key.LeftControl);
        Run.Ticks(3);
    }

    /// <summary>Presses a slider this far along it, from 0 to 1, and leaves the button down.</summary>
    public void Hold(string field, float along)
    {
        MoveTo(field, along);
        Run.Input.Hold(MouseButton.Left);
        Run.Ticks(3);
    }

    public void MoveTo(string field, float along)
    {
        var frame = Run.FrameOf("slide:" + field);
        Run.Input.MoveMouse(new Vector2(frame.X + frame.Width * along, frame.Y + frame.Height / 2f) * Run.UiScale);
        Run.Ticks(3);
    }

    public void Release()
    {
        Run.Input.Release(MouseButton.Left);
        Run.Ticks(3);
    }

    public void Dispose()
    {
        Run.Dispose();
        Project.Dispose();
    }
}
