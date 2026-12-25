using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Architect.Making;

namespace Straylight.Extensions.Architect.Tests;

/// <summary>An outline to fold, given as x and z of each corner, holes after it.</summary>
internal sealed class StraightSkeletonTestsBuilder
{
    private readonly List<Vector2> _points = new();
    private readonly List<int> _sizes = new();

    public float Area { get; private set; }

    public IReadOnlyList<Vector2> Points => _points;

    public StraightSkeletonTestsBuilder With(params float[] corners)
    {
        for (int i = 0; i < corners.Length; i += 2)
        {
            _points.Add(new Vector2(corners[i], corners[i + 1]));
        }

        _sizes.Add(corners.Length / 2);
        Area += PlanGeometry.SignedArea(_points.ToArray().AsSpan(_points.Count - (corners.Length / 2)));
        return this;
    }

    public StraightSkeleton Build()
    {
        StraightSkeleton skeleton = new();
        if (!skeleton.Build(_points.ToArray(), _sizes.ToArray()))
        {
            throw new InvalidOperationException(skeleton.Problem);
        }

        return skeleton;
    }
}
