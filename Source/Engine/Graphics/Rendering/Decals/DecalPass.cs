using System;
using System.Numerics;
using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Pipelines;
using Straylight.Engine.Graphics.Rendering.Geometry;
using Straylight.Engine.Graphics.Rendering.Lights;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Rendering.Decals;

/// <summary>
/// Finds the scene's decals in the view, topmost first, and the draws they lie on, which the geometry and the transparent pass then
/// draw by their laid shaders (Laying.hlsl), and has the GPU list them by light cluster (LightCull.hlsl), so that a pixel asks only
/// the few that reach its own. While none in view lies on anything it does nothing on the GPU, and nothing is drawn by a laid
/// shader for them. Each frame in flight has its own cluster buffer: the ranges first, then each cluster's decals in a span of
/// <see cref="MostInCluster"/>.
/// </summary>
internal sealed class DecalPass : IDisposable
{
    /// <summary>The most decals a cluster lists; of more that reach it, those on top stay.</summary>
    public const int MostInCluster = 32;

    private const int BufferSize = (LightClusters.Count * 8) + (LightClusters.Count * MostInCluster * sizeof(uint));
    private const MeshFlags Unseen = MeshFlags.ShadowOnly | MeshFlags.OutlineOnly;

    private readonly GraphicsDevice _device;
    private readonly GpuPipeline _pipeline;
    private readonly GpuBuffer?[] _buffers;
    private readonly DecalBoxes _boxes = new DecalBoxes();
    private int[] _seen = Array.Empty<int>();
    private int[] _rows = Array.Empty<int>();
    private long[] _depths = Array.Empty<long>();
    private Bounds[] _bounds = Array.Empty<Bounds>();
    private int[] _carriers = Array.Empty<int>();

    public DecalPass(GraphicsDevice device, ShaderLibrary shaders, int framesInFlight)
    {
        _device = device;
        _buffers = new GpuBuffer?[framesInFlight];
        ShaderBytecode shader = shaders.Load("LightCull", "DecalMain");
        ComputePipelineDescription description = new ComputePipelineDescription(shader);
        description.Name = "Decals";
        _pipeline = device.CreateComputePipeline(description);
    }

    /// <summary>Marks the draws decals lie on and hands the context the decals and their cluster buffer, after the frame's draws are gathered.</summary>
    public void Prepare(RenderContext context)
    {
        context.DecalClusterBuffer = null;
        context.DecalCount = 0;
        DecalInstances decals = context.Scene.Decals;
        context.Statistics.Decals = decals.Count;
        if (!context.DrawsDecals || decals.Count == 0)
        {
            return;
        }

        int count = FindSeen(context, decals);
        if (count == 0)
        {
            return;
        }

        for (int index = 0; index < count; index++)
        {
            Bounds box;
            WriteRow(context, decals, _rows[index], ref context.Decals[index], out box);
            _bounds[index] = box;
            _carriers[index] = decals.Carrier[_rows[index]];
        }

        ReadOnlySpan<Bounds> bounds = new ReadOnlySpan<Bounds>(_bounds, 0, count);
        ReadOnlySpan<int> carriers = new ReadOnlySpan<int>(_carriers, 0, count);
        _boxes.Fill(bounds, carriers);
        if (!MarkDraws(context))
        {
            return;
        }

        context.DecalCount = count;
        context.DecalClusterBuffer = EnsureBuffer(context.FrameSlot);
        context.Statistics.DecalsDrawn = count;
    }

    public void Execute(RenderContext context)
    {
        GpuBuffer? clusters = context.DecalClusterBuffer;
        if (clusters == null)
        {
            return;
        }

        LightCullConstants constants = LightCullConstants.Of(context, clusters, context.DecalCount);
        CommandList commands = context.Commands;
        commands.Barrier(clusters, ResourceState.ShaderWrite);
        commands.SetPipeline(_pipeline);
        commands.PushConstants(constants);
        commands.Dispatch(LightClusters.Count);
        commands.Barrier(clusters, ResourceState.ShaderRead);
    }

    public void Dispose()
    {
        for (int slot = 0; slot < _buffers.Length; slot++)
        {
            GpuBuffer? buffer = _buffers[slot];
            if (buffer != null)
            {
                buffer.Dispose();
            }

            _buffers[slot] = null;
        }

        _pipeline.Dispose();
    }

    /// <summary>Puts the rows the camera sees into <see cref="_rows"/>, the one on top first, and returns how many; counts those that are not whole.</summary>
    private int FindSeen(RenderContext context, DecalInstances decals)
    {
        int all = decals.Count;
        EnsureRoom(context, all);
        ReadOnlySpan<float> x = new ReadOnlySpan<float>(decals.X, 0, all);
        ReadOnlySpan<float> y = new ReadOnlySpan<float>(decals.Y, 0, all);
        ReadOnlySpan<float> z = new ReadOnlySpan<float>(decals.Z, 0, all);
        ReadOnlySpan<float> reach = new ReadOnlySpan<float>(decals.Reach, 0, all);
        Frustum frustum = new Frustum(context.View.ViewProjection);
        Span<int> seen = new Span<int>(_seen, 0, all);
        int seenCount = frustum.CullSpheres(x, y, z, reach, seen);
        bool round = Finite.Is(x) && Finite.Is(y) && Finite.Is(z) && Finite.Is(reach);
        if (!round)
        {
            for (int row = 0; row < all; row++)
            {
                context.Odd.Decals += IsRound(decals, row) ? 0 : 1;
            }
        }

        // From the last row to the first, as the later of two of one order lies on top: rows as they were added need no sorting.
        int count = 0;
        long before = long.MinValue;
        bool sorted = true;
        for (int index = seenCount - 1; index >= 0; index--)
        {
            int row = seen[index];
            if (!decals.IsWhole(row))
            {
                context.Odd.Decals += IsRound(decals, row) ? 1 : 0;
                continue;
            }

            if (decals.Opacity[row] <= 0 || decals.Material[row].IsNone)
            {
                continue;
            }

            long depth = ~(((long)decals.Order[row] << 32) | (uint)decals.Added[row]);
            sorted &= depth >= before;
            before = depth;
            _depths[count] = depth;
            _rows[count] = row;
            count++;
        }

        if (!sorted)
        {
            Array.Sort(_depths, _rows, 0, count);
        }

        return count;
    }

    private static bool IsRound(DecalInstances decals, int row)
    {
        Vector4 ball = new Vector4(decals.X[row], decals.Y[row], decals.Z[row], decals.Reach[row]);
        return Finite.Is(ball);
    }

    private static void WriteRow(RenderContext context, DecalInstances decals, int row, ref GpuDecal decal, out Bounds box)
    {
        Vector3 middle = new Vector3(decals.X[row], decals.Y[row], decals.Z[row]);
        Vector3 size = decals.Size[row];
        Quaternion rotation = Quaternion.Normalize(decals.Rotation[row]);
        Matrix4x4 turn = Matrix4x4.CreateFromQuaternion(rotation);
        Vector3 across = new Vector3(turn.M11, turn.M12, turn.M13);
        Vector3 up = new Vector3(turn.M21, turn.M22, turn.M23);
        Vector3 toward = new Vector3(turn.M31, turn.M32, turn.M33);
        Vector3 reach = ((Vector3.Abs(across) * size.X) + (Vector3.Abs(up) * size.Y) + (Vector3.Abs(toward) * size.Z)) / 2;
        box = new Bounds(middle - reach, middle + reach);
        across /= size.X;
        up /= size.Y;
        toward /= size.Z;
        decal.X = new Vector4(across, -Vector3.Dot(across, middle));
        decal.Y = new Vector4(up, -Vector3.Dot(up, middle));
        decal.Z = new Vector4(toward, -Vector3.Dot(toward, middle));
        decal.Material = context.Materials.GetPlace(decals.Material[row]);
        if (decals.Premultiplied[row])
        {
            decal.Material |= GpuDecal.PremultipliedBit;
        }

        decal.Opacity = MathF.Min(decals.Opacity[row], 1);
        decal.Carrier = (uint)decals.Carrier[row];
        Vector2 tiling = decals.Tiling[row];
        decal.TilingX = (Half)tiling.X;
        decal.TilingY = (Half)tiling.Y;
    }

    /// <summary>Marks every single mesh's part in the view that a decal of its carrier meets, and says whether there is any.</summary>
    private bool MarkDraws(RenderContext context)
    {
        DrawList draws = context.Draws;
        MeshInstances meshes = context.Scene.Meshes;
        bool any = false;
        for (int draw = 0; draw < context.SkinDrawStart; draw++)
        {
            int row = draws.Row[draw];
            if (!draws.InView[draw] || (meshes.Flags[row] & Unseen) != 0)
            {
                continue;
            }

            bool met = _boxes.Meets(in draws.Box[draw], meshes.Carrier[row]);
            draws.Laid[draw] |= met;
            any |= met;
        }

        return any;
    }

    private void EnsureRoom(RenderContext context, int count)
    {
        if (_seen.Length >= count)
        {
            return;
        }

        int capacity = TableArrays.Grown(_seen.Length, count);
        _seen = new int[capacity];
        _rows = new int[capacity];
        _depths = new long[capacity];
        _bounds = new Bounds[capacity];
        _carriers = new int[capacity];
        context.Decals = new GpuDecal[capacity];
    }

    private GpuBuffer EnsureBuffer(int slot)
    {
        GpuBuffer? buffer = _buffers[slot];
        if (buffer == null)
        {
            BufferUsage usage = BufferUsage.ShaderRead | BufferUsage.ShaderWrite;
            BufferDescription description = new BufferDescription(BufferSize, usage);
            description.Name = "Decal clusters";
            buffer = _device.CreateBuffer(description);
            _buffers[slot] = buffer;
        }

        return buffer;
    }
}
