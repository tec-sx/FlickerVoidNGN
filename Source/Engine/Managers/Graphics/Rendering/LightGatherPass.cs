using System;
using System.Numerics;

using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Services.SLMath;

namespace Straylight.Engine.Managers.Graphics.Rendering;

/// <summary>Turns the scene's point and spot lights into the lights the shaders read, with the ball each reaches, in scene order: points, then spots.</summary>
internal static class LightGatherPass
{
    // A point light shines all round: its cone's cosines lie below -1, so every direction is inside it.
    private const float PointCosOuter = -3;
    private const float PointCosInner = -2;

    public static void Prepare(RenderContext context)
    {
        if (!context.LocalLights)
        {
            return;
        }

        PointLights points = context.Scene.PointLights;
        for (int row = 0; row < points.Count; row++)
        {
            GpuLight light = new GpuLight();
            light.Position = new Vector3(points.X[row], points.Y[row], points.Z[row]);
            light.Range = points.Range[row];
            light.Color = points.Color[row] * points.Intensity[row];
            light.CosOuter = PointCosOuter;
            light.Direction = -Vector3.UnitZ;
            light.CosInner = PointCosInner;
            light.Right = Vector3.UnitX;
            light.Cookie = GpuLight.None;
            light.Shadow = GpuLight.None;
            light.SourceRadius = points.SourceRadius[row];
            light.RayShadow = GpuLight.None;
            BoundingSphere sphere = new BoundingSphere(light.Position, light.Range);
            context.AddLight(light, sphere);
        }

        SpotLights spots = context.Scene.SpotLights;
        for (int row = 0; row < spots.Count; row++)
        {
            Quaternion rotation = spots.Rotation[row];
            GpuLight light = new GpuLight();
            light.Position = new Vector3(spots.X[row], spots.Y[row], spots.Z[row]);
            light.Range = spots.Range[row];
            light.Color = spots.Color[row] * spots.Intensity[row];
            float outer = float.DegreesToRadians(spots.OuterConeAngle[row]);
            float inner = float.DegreesToRadians(spots.InnerConeAngle[row]);
            light.CosOuter = MathF.Cos(outer);
            light.Direction = Vector3.Transform(-Vector3.UnitZ, rotation);
            light.CosInner = MathF.Cos(inner);
            light.Right = Vector3.Transform(Vector3.UnitX, rotation);
            light.Cookie = GetIndexOrNone(context.Textures, spots.Cookie[row]);
            light.Shadow = GpuLight.None;
            light.SourceRadius = spots.SourceRadius[row];
            light.RayShadow = GpuLight.None;
            BoundingSphere sphere = new BoundingSphere(light.Position, light.Range);
            context.AddLight(light, sphere);
        }
    }

    /// <summary>The texture's bindless index, or <see cref="GpuLight.None"/> for no texture, as the shaders tell an empty slot.</summary>
    internal static uint GetIndexOrNone(TextureTable textures, TextureHandle texture)
    {
        if (texture.IsNone)
        {
            return GpuLight.None;
        }

        return textures.GetIndex(texture);
    }
}
