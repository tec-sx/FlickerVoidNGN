using System;
using System.Numerics;

namespace Straylight.Framework.Gameplay.Animation.Tests;

/// <summary>Approximate comparisons of the vector types the animation code works in.</summary>
internal static class Approximately
{
    public static void BeApproximately(this AwesomeAssertions.Primitives.ObjectAssertions assertions, Vector3 expected, float precision, string because = "")
    {
        Vector3 actual = (Vector3)assertions.Subject!;
        Vector3.Distance(actual, expected).Should().BeLessThanOrEqualTo(precision, $"{actual} should be near {expected} {because}");
    }

    public static void BeApproximately(this AwesomeAssertions.Primitives.ObjectAssertions assertions, Matrix4x4 expected, float precision)
    {
        Matrix4x4 actual = (Matrix4x4)assertions.Subject!;
        for (int row = 0; row < 4; row++)
        {
            for (int column = 0; column < 4; column++)
            {
                actual[row, column].Should().BeApproximately(expected[row, column], precision, $"{actual} should be near {expected}");
            }
        }
    }

    public static void BeApproximately(this AwesomeAssertions.Primitives.ObjectAssertions assertions, Quaternion expected, float precision)
    {
        Quaternion actual = (Quaternion)assertions.Subject!;
        float dot = MathF.Abs(Quaternion.Dot(actual, expected));
        dot.Should().BeGreaterThanOrEqualTo(1 - precision, $"{actual} should turn as {expected}");
    }
}
