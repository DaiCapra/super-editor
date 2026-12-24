namespace SuperEditor.Tests;

/// <summary>Tests that each have a project of their own to change, which is deleted when the test is done.</summary>
public abstract class ProjectTests : IDisposable
{
    private protected ProjectTests(TempProject project) => Project = project;

    private protected TempProject Project { get; }

    public void Dispose() => Project.Dispose();
}
