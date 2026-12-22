using System;

using Straylight.Engine.Managers.Graphics.Cameras;

namespace Straylight.Engine.Managers.Graphics.Rendering.Lights;

/// <summary>
/// How a camera's depth splits into the clusters' slices: a depth's slice is floor(depth * Scale + Bias), with the depth's
/// logarithm when the slices are logarithmic (perspective), so near slices are no deeper than they are wide.
/// </summary>
public readonly struct ClusterSlicing
{
    public readonly bool Logarithmic;
    public readonly float Scale;
    public readonly float Bias;

    public ClusterSlicing(bool logarithmic, float scale, float bias)
    {
        Logarithmic = logarithmic;
        Scale = scale;
        Bias = bias;
    }

    public static ClusterSlicing Of(in CameraProjection projection)
    {
        float near = projection.NearPlane;
        float far = projection.FarPlane;
        if (projection.Kind == ProjectionKind.Perspective)
        {
            float logRange = MathF.Log(far / near);
            float logNear = MathF.Log(near);
            return new ClusterSlicing(true, LightClusters.Slices / logRange, -LightClusters.Slices * logNear / logRange);
        }

        return new ClusterSlicing(false, LightClusters.Slices / (far - near), -LightClusters.Slices * near / (far - near));
    }
}
