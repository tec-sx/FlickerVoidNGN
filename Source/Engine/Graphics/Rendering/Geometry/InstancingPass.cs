using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Pipelines;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Rendering.Geometry;

/// <summary>
/// Turns the scene's instance batches into draws, one for each part of the level of detail their size on screen asks for, placed at the
/// identity with their copies on the GPU, culled as a whole against the view (counted in <see cref="RenderStatistics"/>) and drawing
/// their stand-in beyond its distance from the focus; a batch that thins draws fewer, larger copies once the coarsest level is too
/// fine for it. Then it culls the copies of the batches in view one by one on the GPU (Instancing.hlsl), which
/// writes the indirect arguments the geometry pass draws them with, and tallies the copies it keeps, read back when the frame's
/// slot comes round again. Shadows draw every copy of a batch whose box reaches into them, unless it casts none, through its shadow
/// mesh when it has one, else at its finest level, so a shadow never changes with the view.
/// </summary>
internal sealed class InstancingPass : IDisposable
{
    private const int GroupSize = 64;

    /// <summary>The least share of its copies a batch that thins draws, and the most its copies grow for it.</summary>
    private const float LeastShare = 0.125f;
    private const float MostGrowth = 2;

    private readonly GraphicsDevice _device;
    private readonly MeshTable _meshes;
    private readonly MaterialTable _materials;
    private readonly GpuPipeline _cull;
    private readonly GpuPipeline _finish;
    private readonly GpuPipeline _clear;
    private readonly GpuBuffer[] _counted;
    private readonly bool[] _counting;
    private readonly Dictionary<int, BatchBuffers> _buffers = new Dictionary<int, BatchBuffers>();
    private int[] _gone = new int[16];
    private int _frame;

    public InstancingPass(GraphicsDevice device, ShaderLibrary shaders, MeshTable meshes, MaterialTable materials, int framesInFlight)
    {
        _device = device;
        _meshes = meshes;
        _materials = materials;
        _cull = CreatePipeline(shaders, "CullMain", "Instance cull");
        _finish = CreatePipeline(shaders, "FinishMain", "Instance cull finish");
        _clear = CreatePipeline(shaders, "ClearMain", "Instance tally clear");
        _counted = new GpuBuffer[framesInFlight];
        _counting = new bool[framesInFlight];
        for (int slot = 0; slot < framesInFlight; slot++)
        {
            BufferDescription description = new BufferDescription(4, BufferUsage.ShaderWrite, MemoryLocation.Readback);
            description.Name = "Instance tally";
            _counted[slot] = device.CreateBuffer(description);
        }
    }

    /// <summary>
    /// After the view's cull, before the lights are gathered: picks each batch's mesh, finds the box round its copies and whether the
    /// camera sees it, grows the world's box by those it sees, and readies its buffers.
    /// </summary>
    public void Cull(RenderContext context)
    {
        ReadTally(context);
        _frame++;
        InstanceBatches batches = context.Scene.InstanceBatches;
        RenderStatistics statistics = context.Statistics;
        Frustum view = new Frustum(context.View.ViewProjection);
        Vector3 focus = context.Camera.Position;
        if (context.HasFocus)
        {
            focus = context.Focus;
        }

        Bounds world = context.World;
        for (int row = 0; row < batches.Count; row++)
        {
            MeshHandle mesh = batches.Mesh[row];
            if (batches.CopyCount[row] == 0 || _meshes.GetLevelCount(mesh) == 0)
            {
                continue;
            }

            BatchBuffers buffers = GetBuffers(batches.Id[row]);
            buffers.LastFrame = _frame;
            BoundingSphere sphere = _meshes.GetBounds(mesh);
            Bounds box = buffers.FindBox(batches, row, sphere);
            Vector2 scales = new Vector2(batches.MinScale[row], batches.MaxScale[row]);
            if (!buffers.IsWhole || !Finite.Is(scales))
            {
                // A copy's place or the batch's scales hold a number that is not finite: the batch is left out, as its box is.
                context.Odd.Batches++;
                continue;
            }

            MeshHandle standIn = batches.StandIn[row];
            float distance = DistanceTo(box, focus);
            if (!standIn.IsNone && distance > batches.StandInDistance[row] && _meshes.GetLevelCount(standIn) > 0)
            {
                mesh = standIn;
                sphere = _meshes.GetBounds(standIn);
            }

            // What sways and turns to the camera reaches past its mesh at rest.
            ref readonly SwayProfile sway = ref batches.Sway[row];
            float radius = sphere.Radius;
            float swing = (sway.Height * (sway.Bend + sway.Touch) / 2) + sway.Branch + sway.Flutter;
            sphere = new BoundingSphere(sphere.Center, sphere.Radius + swing);
            Vector3 reach = new Vector3(swing * batches.MaxScale[row]);
            box = new Bounds(box.Min - reach, box.Max + reach);
            bool inView = view.Intersects(box);
            if (inView)
            {
                statistics.BatchesDrawn++;
                statistics.CopiesSubmitted += batches.CopyCount[row];
                world = world.Include(box);
            }
            else
            {
                statistics.BatchesCulled++;
            }

            BatchDraw batch = new BatchDraw();
            batch.Row = row;
            batch.Mesh = mesh;
            batch.Copies = buffers.Update(batches, row, _meshes, mesh, context.FrameSlot);
            batch.Visible = buffers.Visible!;
            batch.Arguments = buffers.Arguments!;
            batch.CopyCount = batches.CopyCount[row];
            float growth = PickLevel(context, buffers, ref batch, batches, radius);
            batch.Scales = batches.PackScales(row, growth);
            batch.MiddleScale = (batches.MinScale[row] + batches.MaxScale[row]) / 2;
            batch.Sphere = sphere;
            batch.Box = box;
            batch.InView = inView;
            context.AddBatch(batch);
        }

        context.World = world;
        ReleaseGone();
    }

    /// <summary>After the meshes' draws: adds each batch's parts, and its shadow mesh's parts, which are drawn into shadows alone.</summary>
    public void AddDraws(RenderContext context)
    {
        DrawList draws = context.Draws;
        InstanceBatches batches = context.Scene.InstanceBatches;
        context.BatchDrawStart = draws.Count;
        ReadOnlySpan<BatchDraw> frameBatches = context.Batches;
        for (int index = 0; index < frameBatches.Length; index++)
        {
            BatchDraw batch = frameBatches[index];
            MeshHandle shadowMesh = batches.ShadowMesh[batch.Row];
            bool casts = batches.CastsShadows[batch.Row];
            bool ownShadow = shadowMesh.IsNone || _meshes.GetLevelCount(shadowMesh) == 0;
            AddParts(draws, batches, index, batch, batch.Mesh, batch.Level, true, casts && ownShadow && batch.Level == 0);
            if (casts && !ownShadow)
            {
                AddParts(draws, batches, index, batch, shadowMesh, 0, false, true);
            }
            else if (casts && batch.Level > 0)
            {
                AddParts(draws, batches, index, batch, batch.Mesh, 0, false, true);
            }
        }
    }

    /// <summary>
    /// Clears the tally, then culls the copies of the batches the camera sees, once the frame is written: every batch's cull goes
    /// before the first finish, so the GPU works on all of them at once and waits between the two alone, for all the buffers together, not after each batch.
    /// </summary>
    public void Execute(RenderContext context)
    {
        CommandList commands = context.Commands;
        GpuBuffer counted = _counted[context.FrameSlot];
        commands.Barrier(counted, ResourceState.ShaderWrite);
        InstanceCullConstants clear = new InstanceCullConstants();
        clear.Frame = context.FrameBuffer;
        clear.Counted = counted.BindlessIndex;
        commands.SetPipeline(_clear);
        commands.PushConstants(clear);
        commands.Dispatch(1);
        _counting[context.FrameSlot] = true;
        ReadOnlySpan<BatchDraw> batches = context.Batches;
        commands.Barrier(ResourceState.ShaderRead, ResourceState.ShaderWrite);
        commands.Barrier(ResourceState.IndirectArgument, ResourceState.ShaderWrite);
        commands.SetPipeline(_cull);
        for (int index = 0; index < batches.Length; index++)
        {
            ref readonly BatchDraw batch = ref batches[index];
            if (batch.InView)
            {
                int groups = (batch.ViewCount + GroupSize - 1) / GroupSize;
                Dispatch(context, in batch, counted, groups);
            }
        }

        commands.Barrier(ResourceState.ShaderWrite, ResourceState.ShaderWrite);
        commands.SetPipeline(_finish);
        for (int index = 0; index < batches.Length; index++)
        {
            ref readonly BatchDraw batch = ref batches[index];
            if (batch.InView)
            {
                Dispatch(context, in batch, counted, 1);
            }
        }

        commands.Barrier(ResourceState.ShaderWrite, ResourceState.ShaderRead);
        commands.Barrier(ResourceState.ShaderWrite, ResourceState.IndirectArgument);
    }

    public void Dispose()
    {
        foreach (BatchBuffers buffers in _buffers.Values)
        {
            buffers.Dispose();
        }

        _buffers.Clear();
        for (int slot = 0; slot < _counted.Length; slot++)
        {
            _counted[slot].Dispose();
        }

        _clear.Dispose();
        _finish.Dispose();
        _cull.Dispose();
    }

    private void Dispatch(RenderContext context, in BatchDraw batch, GpuBuffer counted, int groups)
    {
        ReadOnlySpan<MeshPart> parts = _meshes.GetParts(batch.Mesh);
        InstanceCullConstants constants = new InstanceCullConstants();
        constants.Frame = context.FrameBuffer;
        constants.Copies = batch.Copies.BindlessIndex;
        constants.Visible = batch.Visible.BindlessIndex;
        constants.Arguments = batch.Arguments.BindlessIndex;
        constants.Count = (uint)batch.ViewCount;
        constants.Parts = (uint)parts.Length;
        constants.Counted = counted.BindlessIndex;
        constants.Scales = batch.Scales;
        constants.Center = batch.Sphere.Center;
        constants.Radius = batch.Sphere.Radius;
        context.Commands.PushConstants(constants);
        context.Commands.Dispatch(groups);
    }

    /// <summary>How far the box is from the point: none from inside it.</summary>
    private static float DistanceTo(in Bounds box, Vector3 point)
    {
        Vector3 nearest = Vector3.Clamp(point, box.Min, box.Max);
        return Vector3.Distance(point, nearest);
    }

    private GpuPipeline CreatePipeline(ShaderLibrary shaders, string entryPoint, string name)
    {
        ShaderBytecode shader = shaders.Load("Instancing", entryPoint);
        ComputePipelineDescription description = new ComputePipelineDescription(shader);
        description.Name = name;
        return _device.CreateComputePipeline(description);
    }

    private BatchBuffers GetBuffers(int id)
    {
        BatchBuffers? buffers;
        if (!_buffers.TryGetValue(id, out buffers))
        {
            buffers = new BatchBuffers(_device, _counted.Length);
            _buffers.Add(id, buffers);
        }

        return buffers;
    }

    /// <summary>The copies the GPU kept the last time this frame's slot was drawn, once that frame is done.</summary>
    private void ReadTally(RenderContext context)
    {
        int slot = context.FrameSlot;
        if (!_counting[slot])
        {
            return;
        }

        Span<byte> bytes = stackalloc byte[4];
        _counted[slot].Read(bytes);
        context.Statistics.CopiesDrawn = BitConverter.ToInt32(bytes);
    }

    /// <summary>
    /// The level the batch draws at and how many of its copies the view takes, by how large a copy looks at the point of the batch's box
    /// nearest the camera; gives how much each copy grows for those left out.
    /// </summary>
    private float PickLevel(RenderContext context, BatchBuffers buffers, ref BatchDraw batch, InstanceBatches batches, float radius)
    {
        batch.Level = 0;
        batch.ViewCount = batch.CopyCount;
        float scale = batches.DetailScale[batch.Row];
        if (scale <= 0)
        {
            return 1;
        }

        int levels = _meshes.GetLevelCount(batch.Mesh);
        Vector3 nearest = Vector3.Clamp(context.Camera.Position, batch.Box.Min, batch.Box.Max);
        float size = LevelOfDetail.SizeOnScreen(nearest, radius * batches.MaxScale[batch.Row], context.View) * scale;
        batch.Level = LevelOfDetail.Pick(size, buffers.Level, levels);
        buffers.Level = batch.Level;
        float share = size * (1 << levels);
        if (!batches.Thins[batch.Row] || share >= 1)
        {
            return 1;
        }

        share = MathF.Max(share, LeastShare);
        batch.ViewCount = Math.Max((int)MathF.Ceiling(batch.CopyCount * share), 1);
        return MathF.Min(1 / MathF.Sqrt(share), MostGrowth);
    }

    /// <summary>Adds the parts of the mesh's level, drawn with the batch's copies; the shadow mesh's take no materials.</summary>
    private void AddParts(DrawList draws, InstanceBatches batches, int batchIndex, in BatchDraw batch, MeshHandle mesh, int level, bool drawn, bool casts)
    {
        ReadOnlySpan<MeshPart> parts = _meshes.GetParts(mesh);
        ReadOnlySpan<int> levelParts = _meshes.GetLevelParts(mesh, level);
        ref readonly MeshPlace place = ref _meshes.GetPlace(mesh);
        for (int at = 0; at < levelParts.Length; at++)
        {
            int partNumber = levelParts[at];
            MeshPart part = parts[partNumber];
            if (part.IndexCount == 0)
            {
                continue;
            }

            MaterialHandle material = MaterialHandle.None;
            if (drawn || mesh == batch.Mesh)
            {
                material = batches.GetMaterial(batch.Row, partNumber);
            }

            MaterialFlags flags = _materials.GetFlags(material);
            int draw = draws.Add(-1, partNumber, mesh, material);
            draws.Master[draw] = _materials.GetMaster(material);
            draws.MaterialFlags[draw] = flags;
            draws.Place(draw, place, part);
            draws.InView[draw] = drawn && batch.InView;
            draws.Posed[draw] = false;
            draws.Casts[draw] = casts && (flags & MaterialFlags.Transparent) == 0;
            draws.Batch[draw] = batchIndex;
            draws.Box[draw] = batch.Box;
        }
    }

    /// <summary>Releases the buffers of batches the scene no longer holds; the device frees them once the GPU is done with them.</summary>
    private void ReleaseGone()
    {
        int gone = 0;
        foreach (KeyValuePair<int, BatchBuffers> entry in _buffers)
        {
            if (entry.Value.LastFrame == _frame)
            {
                continue;
            }

            if (gone == _gone.Length)
            {
                Array.Resize(ref _gone, gone * 2);
            }

            _gone[gone] = entry.Key;
            gone++;
        }

        for (int index = 0; index < gone; index++)
        {
            int id = _gone[index];
            _buffers[id].Dispose();
            _buffers.Remove(id);
        }
    }
}
