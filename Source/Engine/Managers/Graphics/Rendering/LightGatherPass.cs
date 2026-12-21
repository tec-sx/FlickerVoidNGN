using System;
using System.Numerics;

using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Services.SLMath;

namespace Straylight.Engine.Managers.Graphics.Rendering;

/// <summary>
/// Turns the scene's point and spot lights into the lights the shaders read, with the ball each reaches, in scene order: points,
/// then spots; and hands out their shadows: the sun's first, then shadow atlas tiles to the shadow-casting lamps in scene order
/// while tiles last, six for a point light, one for a spot. While the frame traces rays, the first shadow-casting lamps take the
/// traced shadows' channels after the sun's, and the sun and those lamps draw no shadow map unless the air needs one. A lamp with
/// a number that is none, or a range not above 0, is left out, and one too small for a shadow's view is lit without a shadow.
/// </summary>
internal sealed class LightGatherPass
{
    // A point light shines all round: its cone's cosines lie below -1, so every direction is inside it.
    private const float PointCosOuter = -3;
    private const float PointCosInner = -2;

    // How far beyond the view toward the sun shadow casters are still drawn, in world units.
    private const float SunCasterReach = 50;

    // Texels between a filtered shadow lookup and its tile's edge, so filtering never reads a neighbouring tile.
    private const float TileInset = 2;

    // How far the sun turns before its shadow is drawn again: a quarter of a degree moves the edge of a 10 unit caster's shadow by
    // 4 hundredths of a unit, under a texel of the sun's map at street sizes.
    // The cosine of a quarter of a degree.
    private const float SunTurnCosine = 0.99999048f;

    // The light tables take any number the level above writes (a slider dragged to 0, a range animated down for a flicker), and a
    // frame must be drawn whatever they hold. A lamp is left out when one of its numbers is not a number or its range is not above 0:
    // the sum of them all is finite only when each is, which is one test a lamp. A lamp gets a shadow only when its range is above
    // twice its shadow views' near plane, as no view fits into less, and a spot only when its cone is above 0.
    private const float MinShadowRange = 2 * ShadowProjections.LocalNearPlane;

    private readonly ShadowAtlas _atlas = new ShadowAtlas();
    private bool _followsSun;
    private Vector3 _sunShadowDirection;

    public void Prepare(RenderContext context)
    {
        _atlas.Reset();
        LightingMood mood = context.Mood;
        DirectionalLight directional = DirectionalLight.Of(mood);
        bool sunShines = directional.Light.X > 0 || directional.Light.Y > 0 || directional.Light.Z > 0;
        if (mood.SunShadowDistance > 0 && sunShines)
        {
            Vector3 travel = Vector3.Normalize(directional.Direction);
            Vector3 sunDirection = FollowSun(travel);
            Matrix4x4 sun;
            if (ShadowProjections.TryFitSun(context.Camera.Projection, context.View, sunDirection, mood.SunShadowDistance, SunCasterReach, context.World, out sun))
            {
                context.SunReach = sun;
                context.HasSunReach = context.RayTracing;
                if (MapsShadows(context, false))
                {
                    context.SunShadow = AddShadow(context, sun, ShadowAtlas.Sun, true);
                }
            }
        }

        if (!context.LocalLights)
        {
            return;
        }

        AddPointLights(context);
        AddSpotLights(context);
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

    private void AddPointLights(RenderContext context)
    {
        PointLights points = context.Scene.PointLights;
        for (int row = 0; row < points.Count; row++)
        {
            Vector3 position = new Vector3(points.X[row], points.Y[row], points.Z[row]);
            float range = points.Range[row];
            Vector3 color = points.Color[row] * points.Intensity[row];
            float numbers = position.X + position.Y + position.Z + range + color.X + color.Y + color.Z + points.SourceRadius[row];
            if (!Finite.Is(numbers))
            {
                context.Odd.Lights++;
                continue;
            }

            if (!(range > 0))
            {
                continue;
            }

            bool shadowed = points.CastsShadows[row] && range > MinShadowRange;
            uint shadow = GpuLight.None;
            uint raySlot = TakeRaySlot(context, shadowed);
            bool mapped = MapsShadows(context, raySlot == GpuLight.None);
            if (shadowed && mapped && _atlas.FreeTiles >= ShadowProjections.PointFaces)
            {
                shadow = (uint)context.ShadowCount;
                for (int face = 0; face < ShadowProjections.PointFaces; face++)
                {
                    ShadowTile tile;
                    _atlas.TryAllocate(out tile);
                    Matrix4x4 faceView = ShadowProjections.PointFace(position, face, range);
                    AddShadow(context, faceView, tile, false);
                }
            }

            GpuLight light = new GpuLight();
            light.Position = position;
            light.Range = range;
            light.Color = color;
            light.CosOuter = PointCosOuter;
            light.Direction = -Vector3.UnitZ;
            light.CosInner = PointCosInner;
            light.Right = Vector3.UnitX;
            light.Cookie = GpuLight.None;
            light.Shadow = shadow;
            light.SourceRadius = points.SourceRadius[row];
            light.RayShadow = raySlot;
            BoundingSphere sphere = new BoundingSphere(position, range);
            context.AddLight(light, sphere);
        }
    }

    private void AddSpotLights(RenderContext context)
    {
        SpotLights spots = context.Scene.SpotLights;
        for (int row = 0; row < spots.Count; row++)
        {
            Vector3 position = new Vector3(spots.X[row], spots.Y[row], spots.Z[row]);
            Quaternion rotation = spots.Rotation[row];
            float range = spots.Range[row];
            Vector3 color = spots.Color[row] * spots.Intensity[row];
            float cones = spots.InnerConeAngle[row] + spots.OuterConeAngle[row];
            float turn = rotation.X + rotation.Y + rotation.Z + rotation.W;
            float numbers = position.X + position.Y + position.Z + range + color.X + color.Y + color.Z + spots.SourceRadius[row] + cones + turn;
            if (!Finite.Is(numbers))
            {
                context.Odd.Lights++;
                continue;
            }

            if (!(range > 0))
            {
                continue;
            }

            bool shadowed = spots.CastsShadows[row] && range > MinShadowRange && spots.OuterConeAngle[row] > 0;
            uint shadow = GpuLight.None;
            uint raySlot = TakeRaySlot(context, shadowed);
            bool mapped = MapsShadows(context, raySlot == GpuLight.None);
            ShadowTile tile;
            if (shadowed && mapped && _atlas.TryAllocate(out tile))
            {
                Matrix4x4 spotView = ShadowProjections.Spot(position, rotation, spots.OuterConeAngle[row], range);
                shadow = AddShadow(context, spotView, tile, false);
            }

            float outer = float.DegreesToRadians(spots.OuterConeAngle[row]);
            float inner = float.DegreesToRadians(spots.InnerConeAngle[row]);
            GpuLight light = new GpuLight();
            light.Position = position;
            light.Range = range;
            light.Color = color;
            light.CosOuter = MathF.Cos(outer);
            light.Direction = Vector3.Transform(-Vector3.UnitZ, rotation);
            light.CosInner = MathF.Cos(inner);
            light.Right = Vector3.Transform(Vector3.UnitX, rotation);
            light.Cookie = GetIndexOrNone(context.Textures, spots.Cookie[row]);
            light.Shadow = shadow;
            light.SourceRadius = spots.SourceRadius[row];
            light.RayShadow = raySlot;
            BoundingSphere sphere = new BoundingSphere(position, range);
            context.AddLight(light, sphere);
        }
    }

    /// <summary>
    /// Whether a light's shadow is drawn into the atlas: always while it isn't traced, and while it is, still for the fog and the
    /// sun's beams, which read the atlas as they walk through the air.
    /// </summary>
    private static bool MapsShadows(RenderContext context, bool untraced)
    {
        return untraced || !context.RayTracing || FogVolumePass.HasFog(context) || context.Mood.BeamIntensity > 0;
    }

    /// <summary>
    /// The next light's channel of the traced shadows (the sun's is 0) while the frame traces rays and lamp channels are free, else
    /// <see cref="GpuLight.None"/>.
    /// </summary>
    private static uint TakeRaySlot(RenderContext context, bool castsShadows)
    {
        if (!castsShadows || !context.RayTracing || context.RayShadowLampCount >= ShadowRayPass.LampSlots)
        {
            return GpuLight.None;
        }

        return context.AddRayShadowLamp((uint)context.LightCount);
    }

    /// <summary>The direction the sun's shadow is drawn along: the sun's own once it has turned far enough from the last one.</summary>
    private Vector3 FollowSun(Vector3 direction)
    {
        if (!_followsSun || Vector3.Dot(_sunShadowDirection, direction) < SunTurnCosine)
        {
            _followsSun = true;
            _sunShadowDirection = direction;
        }

        return _sunShadowDirection;
    }

    private static uint AddShadow(RenderContext context, in Matrix4x4 viewProjection, in ShadowTile tile, bool orthographic)
    {
        Matrix4x4 toTile = ShadowProjections.ToAtlasTile(tile);
        float inset = TileInset / ShadowAtlas.Size;
        float start = (float)tile.X / ShadowAtlas.Size;
        float top = (float)tile.Y / ShadowAtlas.Size;
        float size = (float)tile.Size / ShadowAtlas.Size;

        // The projection's x scale is 1 / half the view's width (orthographic) or 1 / tan(half the field of view) (perspective).
        Vector3 xAxis = new Vector3(viewProjection.M11, viewProjection.M21, viewProjection.M31);
        float texel = 2 / (xAxis.Length() * tile.Size);
        GpuShadow shadow = new GpuShadow();
        shadow.WorldToAtlas = viewProjection * toTile;
        shadow.Rect = new Vector4(start + inset, top + inset, start + size - inset, top + size - inset);
        if (orthographic)
        {
            shadow.TexelPerDistance = 0;
            shadow.TexelConstant = texel;
        }
        else
        {
            shadow.TexelPerDistance = texel;
            shadow.TexelConstant = 0;
        }

        ShadowView view = new ShadowView(viewProjection, tile);
        return context.AddShadow(view, shadow);
    }
}
