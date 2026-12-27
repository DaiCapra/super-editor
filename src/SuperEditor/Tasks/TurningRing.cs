using System.Diagnostics;
using Super.Ui;

namespace SuperEditor.Tasks;

/// <summary>
/// A small ring that turns while something runs. It turns in steps, as each needs the whole window drawn again, and a
/// build that runs has better use for the machine.
/// </summary>
internal sealed record TurningRing(float Size) : UiView
{
    private const int StepsPerTurn = 12;
    private const double TurnSeconds = 1.2;
    private const float Width = 2f;

    protected override UiView Build()
    {
        int step = Use(() => (int)(Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency / TurnSeconds * StepsPerTurn % StepsPerTurn));
        var colors = Environment.Theme.Colors;
        return new ZStack
        {
            new Arc(0f, 1f, Width).Fill(colors.Muted),
            new Arc((float)step / StepsPerTurn, 0.25f, Width).Fill(colors.Foreground),
        }
        .Frame(Size, Size);
    }
}
