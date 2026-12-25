using System;
using System.Numerics;
using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Rendering.Geometry;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Rendering.Coats;

/// <summary>
/// Finds the draws that have paint of their coat on them, which the geometry and the transparent pass then draw by their laid
/// shaders (Laying.hlsl), and hands on the coats those need, each with its bricks sent to the GPU as they are now. What has no
/// paint within its box is drawn as if it had no coat.
/// </summary>
internal sealed class CoatPass
{
    private const MeshFlags Unseen = MeshFlags.ShadowOnly | MeshFlags.OutlineOnly;
    private const int NotWritten = -1;

    private readonly GraphicsDevice _device;
    private Bounds[] _boxes = Array.Empty<Bounds>();
    private int[] _places = Array.Empty<int>();

    public CoatPass(GraphicsDevice device)
    {
        _device = device;
    }

    /// <summary>Gives every draw with paint on it its coat's place among the frame's, after the frame's draws are gathered.</summary>
    public void Prepare(RenderContext context)
    {
        context.CoatCount = 0;
        CoatInstances coats = context.Scene.Coats;
        context.Statistics.Coats = coats.Count;
        if (!context.DrawsCoats || coats.Count == 0)
        {
            return;
        }

        FindBoxes(context, coats);
        DrawList draws = context.Draws;
        MeshInstances meshes = context.Scene.Meshes;
        for (int draw = 0; draw < context.SkinDrawStart; draw++)
        {
            int row = draws.Row[draw];
            int coat = meshes.Coat[row];
            if (coat < 0 || coat >= coats.Count || !draws.InView[draw] || draws.Posed[draw] || (meshes.Flags[row] & Unseen) != 0)
            {
                continue;
            }

            if (!_boxes[coat].Intersects(in draws.Box[draw]))
            {
                continue;
            }

            if (_places[coat] == NotWritten)
            {
                _places[coat] = context.CoatCount;
                WriteRow(context, coats, coat, ref context.Coats[context.CoatCount]);
                context.CoatCount++;
            }

            draws.Coat[draw] = _places[coat];
            draws.Laid[draw] = true;
        }

        context.Statistics.CoatsDrawn = context.CoatCount;
    }

    /// <summary>The box round each row's paint in the world, empty for a row that is not whole, which is counted.</summary>
    private void FindBoxes(RenderContext context, CoatInstances coats)
    {
        if (_boxes.Length < coats.Count)
        {
            int capacity = TableArrays.Grown(_boxes.Length, coats.Count);
            _boxes = new Bounds[capacity];
            _places = new int[capacity];
            context.Coats = new GpuCoat[capacity];
        }

        for (int row = 0; row < coats.Count; row++)
        {
            _places[row] = NotWritten;
            _boxes[row] = Bounds.Empty;
            if (!coats.IsWhole(row))
            {
                context.Odd.Coats++;
                continue;
            }

            Bounds own = coats.Coat[row].GetBox();
            _boxes[row] = own.Transform(in coats.World[row]);
        }
    }

    private void WriteRow(RenderContext context, CoatInstances coats, int row, ref GpuCoat record)
    {
        Coat coat = coats.Coat[row];
        GpuBuffer buffer = coat.Send(_device);
        Matrix4x4 cells = coat.GetWorldToCells(in coats.World[row]);
        record.X = new Vector4(cells.M11, cells.M21, cells.M31, cells.M41);
        record.Y = new Vector4(cells.M12, cells.M22, cells.M32, cells.M42);
        record.Z = new Vector4(cells.M13, cells.M23, cells.M33, cells.M43);
        record.Buffer = buffer.BindlessIndex;
        record.Shift = (uint)coat.Shift;
        record.Samples = (uint)coat.SamplesStart;
        record.Cell = coat.Cell;
        record.Layers[0] = GpuCoat.NoLayer;
        ReadOnlySpan<MaterialHandle> layers = coats.GetLayers(row);
        for (int layer = 0; layer < layers.Length; layer++)
        {
            ushort place = GpuCoat.NoLayer;
            if (!layers[layer].IsNone)
            {
                place = (ushort)context.Materials.GetPlace(layers[layer]);
            }

            record.Layers[layer + 1] = place;
        }
    }
}
