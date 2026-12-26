using System.Numerics;
using SuperEditor.Scenes;

namespace SuperEditor.Tests.Scenes;

public class SceneAnglesTests
{
    /// <summary>The turn these degrees are to the game.</summary>
    private static Quaternion Rotation(Vector3 degrees) => SceneTransform.Of(new TransformValues(Vector3.Zero, degrees, Vector3.One)).Rotation;

    [Fact]
    public void Turns_any_rotation_round_any_axis_as_the_game_would()
    {
        var random = new Random(7);
        float Next(float most) => (random.NextSingle() * 2f - 1f) * most;
        for (int i = 0; i < 500; i++)
        {
            // Every fifth is tipped straight up or down, where two of the numbers turn round the same line.
            var degrees = new Vector3(i % 5 == 0 ? (i % 2 == 0 ? 90f : -90f) : Next(180f), Next(180f), Next(360f));
            var axis = Vector3.Normalize(new Vector3(Next(1f), Next(1f), Next(1f)));
            float by = Next(180f);

            var expected = Quaternion.CreateFromAxisAngle(axis, float.DegreesToRadians(by)) * Rotation(degrees);
            var turned = SceneAngles.Turned(degrees, axis, by);
            Assert.True(MathF.Abs(Quaternion.Dot(expected, Rotation(turned))) > 0.99999f, $"{degrees} turned {by} round {axis} came out as {turned}.");
        }
    }

    [Theory]
    [InlineData(0f, 0f, 0f, 0f, 90f, 0f)]
    [InlineData(0f, 45f, 0f, 0f, 135f, 0f)]
    [InlineData(12.3456f, 30f, -7.00001f, 12.3456f, 120f, -7.00001f)]
    [InlineData(90f, 10f, 20f, 90f, 100f, 20f)]
    [InlineData(120f, 0f, 0f, 120f, 90f, 0f)]
    [InlineData(0f, 350f, 0f, 0f, 80f, 0f)]
    public void Changes_only_the_number_for_y_with_a_quarter_turn_round_y(float x, float y, float z, float toX, float toY, float toZ)
    {
        Assert.Equal(new Vector3(toX, toY, toZ), SceneAngles.Turned(new Vector3(x, y, z), Vector3.UnitY, 90f));
    }

    [Fact]
    public void Stays_near_what_the_file_had_past_straight_up()
    {
        // Eighty and twenty more is a hundred, and not eighty again with the other two half a turn round.
        Assert.Equal(new Vector3(100f, 0f, 0f), SceneAngles.Turned(new Vector3(80f, 0f, 0f), Vector3.UnitX, 20f));
        Assert.Equal(new Vector3(0f, 0f, 200f), SceneAngles.Turned(new Vector3(0f, 0f, 170f), Vector3.UnitZ, 30f));
    }

    [Theory]
    [InlineData(89.99999, 90f)]
    [InlineData(12.34567, 12.346f)]
    [InlineData(360.0, 0f)]
    [InlineData(-450.0, -90f)]
    public void Writes_an_angle_short_and_within_a_whole_turn(double angle, float expected)
    {
        Assert.Equal(expected, SceneAngles.Tidy(angle));
    }
}
