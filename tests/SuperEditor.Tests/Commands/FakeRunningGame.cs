using SuperEditor.Commands;

namespace SuperEditor.Tests.Commands;

/// <summary>Stands in for a game that's running, with these entities as a scene.</summary>
internal sealed class FakeRunningGame(string scene, params LeftOut[] leftOut) : IRunningGame
{
    /// <summary>How often it was asked for them.</summary>
    public int Captures { get; private set; }

    public GameCapture Capture()
    {
        Captures++;
        return new GameCapture(scene, leftOut);
    }
}
