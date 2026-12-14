using FlickerVoid.EngineLegacy.Rendering.Cameras;

namespace FlickerVoid.EngineLegacy.Rendering.Lighting;

/// <summary>
/// How a camera's depth splits into the clusters' slices: a depth's slice is floor(depth * Scale + Bias), with the depth's
/// logarithm when the slices are logarithmic (perspective), so near slices are no deeper than they are wide.
/// </summary>
public readonly record struct ClusterSlicing(bool Logarithmic, float Scale, float Bias)
{
    public static ClusterSlicing Of(in Camera camera)
    {
        float near = camera.NearPlane;
        float far = camera.FarPlane;
        if (camera.Projection == CameraProjection.Perspective)
        {
            float logRange = MathF.Log(far / near);
            return new ClusterSlicing(true, LightClusters.Slices / logRange, -LightClusters.Slices * MathF.Log(near) / logRange);
        }

        return new ClusterSlicing(false, LightClusters.Slices / (far - near), -LightClusters.Slices * near / (far - near));
    }
}
