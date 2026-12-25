using System.Numerics;
using Super;
using Super.Testing;
using SuperEditor.Commands;

namespace SuperEditor.Tests;

/// <summary>The editor, or a part of it, on a project of a test's own, and what a person does in any part of it.</summary>
internal class EditorHost<TGame>(TempProject project, HeadlessRun<TGame> run) : IDisposable
    where TGame : class, IGame
{
    public TempProject Project => project;

    public HeadlessRun<TGame> Run => run;

    public TGame Game => run.Game;

    public SceneSession Session => run.Service<SceneSession>();

    /// <summary>The commands of a host that only notes them.</summary>
    public NotingRunner Commands => (NotingRunner)run.Service<ICommandRunner>();

    public bool Has(string id) => run.Has(id);

    public bool Shows(string text) => run.Shows(text);

    public void Press(params Key[] keys) => run.Press(keys);

    public void PressWithControl(Key key) => run.PressWith(Key.LeftControl, key);

    /// <summary>Types this into what has the keyboard.</summary>
    public void Type(string text) => run.Type(text);

    /// <summary>Types this in place of what the field with the keyboard has.</summary>
    public void Retype(string text)
    {
        PressWithControl(Key.A);
        Press(Key.Backspace);
        Type(text);
    }

    /// <summary>Types this in place of what the field with the keyboard has, and presses Enter.</summary>
    public void Enter(string text)
    {
        Retype(text);
        Press(Key.Enter);
    }

    public void Click(string id) => ClickAt(run.FrameOf(id).Middle);

    public virtual void ClickAt(Vector2 place) => run.ClickAt(place);

    /// <summary>What a field of a form has in it, as the text a person sees and would edit.</summary>
    public string? Value(string field) => run.Element("edit:" + field).Value;

    /// <summary>Clicks a field of a form and types this in place of what it had, and stays in it.</summary>
    public void Type(string field, string text)
    {
        Click("edit:" + field);
        Retype(text);
    }

    /// <summary>Types this in a field of a form and presses Enter.</summary>
    public void Enter(string field, string text)
    {
        Type(field, text);
        Press(Key.Enter);
    }

    public void Dispose()
    {
        run.Dispose();
        project.Dispose();
    }
}
