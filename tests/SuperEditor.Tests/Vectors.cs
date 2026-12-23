using System.Numerics;

namespace SuperEditor.Tests;

/// <summary>Checks on vectors that were calculated, which come out a rounding error away from what they should be.</summary>
internal static class Vectors
{
    public static void AssertNear(Vector3 expected, Vector3 actual, float within = 1e-3f) =>
        Assert.True(Vector3.Distance(expected, actual) < within, $"Expected {expected}, and got {actual}.");
}
