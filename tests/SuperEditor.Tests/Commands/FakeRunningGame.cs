using SuperEditor.Commands;

namespace SuperEditor.Tests.Commands;

/// <summary>Stands in for a game that's running, with these entities as a scene.</summary>
internal sealed class FakeRunningGame(string scene, params LeftOut[] leftOut) : IRunningGame
{
    /// <summary>How often it was asked for them.</summary>
    public int Captures { get; private set; }

    /// <summary>What it was told of files that commands changed, with the names of each command on a line.</summary>
    public List<string> Written { get; } = [];

    public void Wrote(ProjectFolder project, IEnumerable<string> names) => Written.Add(string.Join(' ', names.Order(StringComparer.Ordinal)));

    /// <summary>The entity it was last asked for alone.</summary>
    public string? Asked { get; private set; }

    public GameCapture Capture(string entity)
    {
        Asked = entity;
        return Capture();
    }

    public GameCapture Capture()
    {
        Captures++;
        return new GameCapture(scene, leftOut);
    }
}
