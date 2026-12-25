using SuperEditor.Commands;

namespace SuperEditor.Tests.Commands;

/// <summary>A command that's only there to be looked up, so tests of a lookup keep their answers as the editor gets more commands.</summary>
internal sealed record ListedCommand(string Name, string Arguments = "", string Summary = "")
    : EditorCommand(Name, Arguments, Summary, Name, _ => throw new InvalidOperationException($"{Name} is only there to be looked up."), CommandEffect.None);
