using System;
using System.Numerics;
using AwesomeAssertions;
using Straylight.Extensions.Architect.Making;
using Xunit;

namespace Straylight.Extensions.Architect.Tests;

public sealed class StraightSkeletonTests
{
    [Theory]
    [InlineData("square", new float[] { 0, 0, 6, 0, 6, 6, 0, 6 })]
    [InlineData("rectangle", new float[] { 0, 0, 10, 0, 10, 6, 0, 6 })]
    [InlineData("equal L", new float[] { 0, 0, 10, 0, 10, 4, 4, 4, 4, 10, 0, 10 })]
    [InlineData("uneven L", new float[] { 0, 0, 12, 0, 12, 4, 6, 4, 6, 10, 0, 10 })]
    [InlineData("T", new float[] { 0, 0, 12, 0, 12, 4, 8, 4, 8, 9, 4, 9, 4, 4, 0, 4 })]
    [InlineData("uneven T", new float[] { 0, 0, 12, 0, 12, 4, 7, 4, 7, 9, 2, 9, 2, 4, 0, 4 })]
    [InlineData("U", new float[] { 0, 0, 12, 0, 12, 9, 8, 9, 8, 4, 4, 4, 4, 9, 0, 9 })]
    [InlineData("plus", new float[] { 4, 0, 8, 0, 8, 4, 12, 4, 12, 8, 8, 8, 8, 12, 4, 12, 4, 8, 0, 8, 0, 4, 4, 4 })]
    [InlineData("bay", new float[] { 0, 0, 10, 0, 10, 7, 7, 7, 6, 9, 4, 9, 3, 7, 0, 7 })]
    [InlineData("trapezoid", new float[] { 0, 0, 10, 0, 8, 5, 1, 5 })]
    [InlineData("steps", new float[] { 0, 0, 9, 0, 9, 3, 7, 3, 7, 5, 4, 5, 4, 8, 0, 8 })]
    public void TheFacesCoverTheOutlineAndEachPointIsAsFarFromItsEdgeAsTold(string shape, float[] corners)
    {
        StraightSkeletonTestsBuilder builder = new StraightSkeletonTestsBuilder().With(corners);
        StraightSkeleton skeleton = builder.Build();

        shape.Should().NotBeEmpty();
        CoversOutline(builder, skeleton);
    }

    [Fact]
    public void ACourtyardsRoofSlopesDownToBothItsRims()
    {
        StraightSkeletonTestsBuilder builder = new StraightSkeletonTestsBuilder().With(0, 0, 14, 0, 14, 12, 0, 12).With(4, 4, 4, 8, 10, 8, 10, 4);
        StraightSkeleton skeleton = builder.Build();

        CoversOutline(builder, skeleton);
        for (int e = 0; e < skeleton.EdgeCount; e++)
        {
            float highest = 0;
            foreach (float distance in skeleton.GetDistances(e))
            {
                highest = MathF.Max(highest, distance);
            }

            highest.Should().BeInRange(1.9f, 3f, "side {0}", e);
        }
    }

    private static void CoversOutline(StraightSkeletonTestsBuilder builder, StraightSkeleton skeleton)
    {
        float covered = 0;
        for (int e = 0; e < skeleton.EdgeCount; e++)
        {
            ReadOnlySpan<Vector2> face = skeleton.GetFace(e);
            ReadOnlySpan<float> distances = skeleton.GetDistances(e);
            float area = PlanGeometry.SignedArea(face);
            area.Should().BePositive("side {0}", e);
            covered += area;
            for (int i = 0; i < face.Length; i++)
            {
                skeleton.GetDistance(e, face[i]).Should().BeApproximately(distances[i], 0.005f, "side {0}, point {1}", e, i);
            }
        }

        covered.Should().BeApproximately(builder.Area, 0.05f);
    }
}
