using System;
using System.Numerics;
using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Rendering.Lights;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Rendering.Water;

/// <summary>
/// The water surfaces a frame needs, those in view and those near enough for the simulation, the lowest first, as the shaders read them
/// and as they are drawn.
/// </summary>
internal sealed class WaterRows
{
    // The coarsest cell of a following grid, by whose whole steps it moves, so its vertices never slide over the waves.
    private const float FollowingStep = 16;

    public readonly GpuWater[] Data = new GpuWater[WaterSurfaces.Capacity];
    public readonly bool[] InView = new bool[WaterSurfaces.Capacity];

    /// <summary>Whether the eye may be under the row.</summary>
    public readonly bool[] OverEye = new bool[WaterSurfaces.Capacity];

    /// <summary>Whether any row is near enough for the simulation, and any in view.</summary>
    public bool AnyNear;
    public bool AnyInView;
    public int Count;

    private readonly int[] _order = new int[WaterSurfaces.Capacity];
    private readonly GpuBuffer?[] _indices = new GpuBuffer?[WaterSurfaces.Capacity];
    private readonly int[] _firstIndex = new int[WaterSurfaces.Capacity];
    private readonly int[] _indexCount = new int[WaterSurfaces.Capacity];

    /// <summary>Gathers the surfaces in view, those over the window (least and most x and z) and those over an eye in the water.</summary>
    public void Gather(RenderContext context, Vector4 window, Underwater under)
    {
        Count = 0;
        AnyNear = false;
        AnyInView = false;
        WaterSurfaces waters = context.Scene.Waters;
        int ordered = Order(context, waters);
        Frustum frustum = new Frustum(context.View.ViewProjection);
        for (int index = 0; index < ordered; index++)
        {
            int row = _order[index];
            bool follows = waters.Type[row] == WaterSurfaceType.Following;
            ref readonly MeshPlace place = ref context.Meshes.GetPlace(waters.Mesh[row]);
            if (place.Buffer == null)
            {
                continue;
            }

            Bounds box = waters.Box[row];
            bool near = follows || (box.Min.X < window.Z && box.Max.X > window.X && box.Min.Z < window.W && box.Max.Z > window.Y);
            bool inView = follows || frustum.Intersects(box);
            bool over = context.EyeInWater && under.IsOver(waters, row);
            if (!near && !inView && !over)
            {
                continue;
            }

            AnyNear |= near;
            AnyInView |= inView;
            InView[Count] = inView;
            OverEye[Count] = over;
            _indices[Count] = place.Buffer;
            _firstIndex[Count] = place.FirstIndex;
            _indexCount[Count] = place.IndexCount;
            ref GpuWater gpu = ref Data[Count];
            gpu = Read(context, waters, row, in place);
            if (follows)
            {
                gpu.Origin = FindOrigin(context, gpu.Level);
            }

            Count++;
        }
    }

    public void Draw(CommandList commands, WaterConstants constants, int row)
    {
        constants.Row = (uint)row;
        commands.PushConstants(constants);
        commands.SetIndexBuffer(_indices[row]!, IndexFormat.UInt32);
        commands.DrawIndexed(_indexCount[row], 1, _firstIndex[row]);
    }

    private static GpuWater Read(RenderContext context, WaterSurfaces waters, int row, in MeshPlace place)
    {
        GpuWater gpu = new GpuWater();
        gpu.Waves = waters.Waves[row];
        gpu.Look = waters.Look[row];
        gpu.Level = waters.Level[row];
        gpu.Share = waters.Share[row];
        gpu.Drift = waters.Drift[row];
        gpu.MapPlace = waters.MapPlace[row];
        gpu.Map = LightGatherPass.GetIndexOrNone(context.Textures, waters.Map[row]);
        gpu.NormalMap = LightGatherPass.GetIndexOrNone(context.Textures, waters.NormalMap[row]);
        gpu.FoamMap = LightGatherPass.GetIndexOrNone(context.Textures, waters.FoamMap[row]);
        gpu.Type = (uint)waters.Type[row];
        gpu.Vertices = place.Buffer!.BindlessIndex;
        gpu.Positions = place.Vertices.Positions;
        gpu.Attributes = place.Vertices.Attributes;
        return gpu;
    }

    // The rows whose numbers are whole by their levels, so that where two lie over each other the higher is written last.
    private int Order(RenderContext context, WaterSurfaces waters)
    {
        int ordered = 0;
        for (int row = 0; row < waters.Count; row++)
        {
            if (!waters.IsWhole(row))
            {
                context.Odd.Waters++;
                continue;
            }

            int at = ordered;
            while (at > 0 && waters.Level[_order[at - 1]] > waters.Level[row])
            {
                _order[at] = _order[at - 1];
                at--;
            }

            _order[at] = row;
            ordered++;
        }

        return ordered;
    }

    // A following grid stands round the point the view looks at.
    private static Vector2 FindOrigin(RenderContext context, float level)
    {
        Vector3 center = WaterSimulation.FindCenter(context, level);
        float x = MathF.Round(center.X / FollowingStep) * FollowingStep;
        float z = MathF.Round(center.Z / FollowingStep) * FollowingStep;
        return new Vector2(x, z);
    }
}
