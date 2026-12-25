using Super.Ui;
using SuperEditor.Logging;

namespace SuperEditor.Checking;

/// <summary>The button beside a problem that runs the command that fixes it, which its tooltip shows.</summary>
internal sealed record FixButton(string Id, string Fix, Action Run) : UiView
{
    protected override UiView Build() => new LogButton(Id, "Fix", Fix, Run, new Text("Fix").FontSize(12f).Padding(8f, 0f));
}
