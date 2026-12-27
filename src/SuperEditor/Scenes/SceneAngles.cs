using System.Numerics;

namespace SuperEditor.Scenes;

/// <summary>
/// Turns the three angles a scene file has for a rotation. Different angles can be the same rotation, so of those it takes
/// the ones nearest to what the file had, and an angle that needn't change keeps its number to the last digit. It works in
/// double precision, as angles straight from single precision come out like 89.99999.
/// </summary>
public static class SceneAngles
{
    /// <summary>How many digits after the point an angle that was worked out is written with.</summary>
    private const int Digits = 3;

    /// <summary>
    /// How near to straight up or down the turn round x is when the other two turn round the same line, as the cosine of
    /// it. Any two that add up right are the same rotation then, so the one round z stays what it was.
    /// </summary>
    private const double Straight = 1e-5;

    /// <summary>
    /// An angle in degrees as a file has it: short, and less than a whole turn, as a turn more is the same rotation.
    /// </summary>
    public static float Tidy(double degrees) => (float)Math.Round(degrees % 360.0, Digits);

    /// <summary>
    /// The angles of what's turned by <paramref name="degrees"/> once it's turned further, round an axis one unit long
    /// that's counted as those angles are.
    /// </summary>
    public static Vector3 Turned(Vector3 degrees, Vector3 axis, float by)
    {
        var (x, y, z) = (Rad(degrees.X), Rad(degrees.Y), Rad(degrees.Z));

        // Where the three axes point as the entity is turned now, which are the columns of its rotation.
        double[][] own =
        [
            [Math.Cos(y) * Math.Cos(z) + Math.Sin(y) * Math.Sin(x) * Math.Sin(z), Math.Cos(x) * Math.Sin(z), Math.Cos(y) * Math.Sin(x) * Math.Sin(z) - Math.Sin(y) * Math.Cos(z)],
            [Math.Sin(y) * Math.Sin(x) * Math.Cos(z) - Math.Cos(y) * Math.Sin(z), Math.Cos(x) * Math.Cos(z), Math.Sin(y) * Math.Sin(z) + Math.Cos(y) * Math.Sin(x) * Math.Cos(z)],
            [Math.Sin(y) * Math.Cos(x), -Math.Sin(x), Math.Cos(y) * Math.Cos(x)],
        ];
        return Nearest([.. own.Select(way => Turned(way, axis, Rad(by)))], degrees);
    }

    /// <summary>The angles of a rotation, as near as they can be to what a file has now.</summary>
    public static Vector3 Of(Quaternion rotation, Vector3 was) =>
        Nearest([.. new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ }.Select(axis => Vector3.Transform(axis, rotation)).Select(way => new double[] { way.X, way.Y, way.Z })], was);

    /// <summary>A direction turned round an axis one unit long by an angle in radians.</summary>
    private static double[] Turned(double[] way, Vector3 axis, double by)
    {
        double[] round = [axis.X, axis.Y, axis.Z];
        double[] across = [round[1] * way[2] - round[2] * way[1], round[2] * way[0] - round[0] * way[2], round[0] * way[1] - round[1] * way[0]];
        double along = round[0] * way[0] + round[1] * way[1] + round[2] * way[2];
        return [.. Enumerable.Range(0, 3).Select(i => way[i] * Math.Cos(by) + across[i] * Math.Sin(by) + round[i] * along * (1.0 - Math.Cos(by)))];
    }

    /// <summary>The angles that turn the three axes to where these point, as near as they can be to <paramref name="was"/>.</summary>
    private static Vector3 Nearest(double[][] own, Vector3 was)
    {
        double level = Math.Sqrt(own[0][1] * own[0][1] + own[1][1] * own[1][1]);
        double x = Math.Atan2(-own[2][1], level);
        if (level < Straight)
        {
            double z = Rad(was.Z);
            double y = Math.Atan2(own[1][2] * Math.Sin(z) - own[0][2] * Math.Cos(z), own[0][0] * Math.Cos(z) - own[1][0] * Math.Sin(z));
            return Near([Deg(x), Deg(y), was.Z], was).Angles;
        }

        // The same rotation the other way over: past straight up, and half a turn round the other two.
        double[] one = [Deg(x), Deg(Math.Atan2(own[2][0], own[2][2])), Deg(Math.Atan2(own[0][1], own[1][1]))];
        double[] other = [180.0 - one[0], one[1] + 180.0, one[2] + 180.0];
        return new[] { Near(one, was), Near(other, was) }.MinBy(angles => angles.Off).Angles;
    }

    /// <summary>
    /// These angles, each with as many whole turns more or less as bring it nearest to what it was, and how far off that
    /// all three are.
    /// </summary>
    private static (Vector3 Angles, double Off) Near(double[] degrees, Vector3 was)
    {
        var angles = was;
        double off = 0.0;
        for (int i = 0; i < 3; i++)
        {
            double by = Math.IEEERemainder(degrees[i] - was[i], 360.0);
            off += Math.Abs(by);
            if (Math.Abs(by) >= 0.5 * Math.Pow(10.0, -Digits))
            {
                angles[i] = Tidy(was[i] + by);
            }
        }

        return (angles, off);
    }

    private static double Rad(double degrees) => degrees * Math.PI / 180.0;

    private static double Deg(double radians) => radians * 180.0 / Math.PI;
}
