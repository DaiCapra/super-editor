using System.Numerics;
using Super;
using Super.Testing;
using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Play;
using SuperEditor.Docking;
using SuperEditor.Records;
using SuperEditor.Tests.Commands;

namespace SuperEditor.Tests.Records;

/// <summary>The editor on a copy of the sample project, and what a person does with its records.</summary>
internal sealed class RecordHost(TempProject project, HeadlessRun<EditorGame> run) : EditorHost<EditorGame>(project, run)
{
    public RecordSession Records => Game.Records;

    /// <summary>Starts the editor with a record's form showing, or with the open scene for null. Without a runner, the commands are the real ones.</summary>
    /// <param name="before">What to do to the project's files first.</param>
    public static RecordHost Start(string? record = null, ICommandRunner? commands = null, Action<TempProject>? before = null, GamePlay? play = null)
    {
        var project = CommandProject.Sample();
        before?.Invoke(project);
        var host = new RecordHost(project, Editor.Start(project.Open(), play, commands));
        if (record is not null)
        {
            host.Widen();
            host.Reveal(record);
        }

        return host;
    }

    /// <summary>Puts the hierarchy away, so that the table of a catalog has room for all its columns.</summary>
    public void Widen() => Game.Panels.Close(EditorPanel.Hierarchy);

    /// <summary>A catalog's schema with these fields after the id. That has to be set, and so do the others that are named.</summary>
    public static string Schema(string fields, params string[] required) =>
        $$"""{ "type": "object", "properties": { "id": { "type": "string" }, {{fields}} }, "required": ["{{string.Join("\", \"", required.Prepend("id"))}}"] }""";

    /// <summary>Starts the editor on a record that the sample doesn't have, and gives its catalog a schema when that isn't there either.</summary>
    public static RecordHost StartOn(string record, string json, ICommandRunner? commands = null, string? schema = null) => Start(record, commands, project =>
    {
        project.WriteFile($"content/{record}.json", json);
        if (schema is not null)
        {
            project.WriteFile($"content/.schemas/{Path.GetDirectoryName(record)}.schema.json", schema);
        }
    });

    /// <summary>The file of a record such as <c>traps/dart</c>. One with no catalog is an item.</summary>
    public string FileOf(string record) => Path.Combine(Project.Root, "content", record.Contains('/') ? "" : "items", record + ".json");

    public string Text(string record) => File.ReadAllText(FileOf(record));

    /// <summary>Changes the text of a record's file as a text editor does, and gives the editor time to see it.</summary>
    public void Rewrite(string record, string was, string now)
    {
        string text = Text(record);
        Assert.Contains(was, text);
        Project.WriteFile(FileOf(record), text.Replace(was, now));
        Run.Ticks(130);
    }

    /// <summary>The ids in the list, called <c>records</c>, or in the table, called <c>catalog</c>, from top to bottom.</summary>
    public string[] Ids(string panel)
    {
        var frame = Run.FrameOf(panel);
        return [.. Run.Elements
            .Where(element => element.Role == UiRole.Option && element.Frame.X >= frame.X && element.Frame.X < frame.X + frame.Width)
            .OrderBy(element => element.Frame.Y)
            .Select(element => element.Label)];
    }

    /// <summary>Shows a record's form.</summary>
    public void Reveal(string record)
    {
        Records.Reveal(record);
        Run.Ticks(3);
    }

    /// <summary>Picks one from the list that a field's control opens.</summary>
    public void Pick(string field, string choice)
    {
        Click("edit:" + field);
        Run.PickItem(choice);
    }

    /// <summary>Picks one from the menu that a right click on something opens.</summary>
    public void PickFromMenu(string id, string choice)
    {
        Run.Click(id, MouseButton.Right);
        Run.PickItem(choice);
    }

    public void Undo(int times = 1)
    {
        for (int i = 0; i < times; i++)
        {
            PressWithControl(Key.Z);
        }
    }

    /// <summary>Where the slider of a field is this far along, from 0 to 1.</summary>
    public Vector2 Slider(string field, float along)
    {
        var frame = Run.FrameOf("slide:" + field);
        return new Vector2(frame.X + frame.Width * along, frame.Middle.Y);
    }
}
