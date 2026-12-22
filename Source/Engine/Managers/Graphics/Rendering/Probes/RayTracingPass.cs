using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Straylight.Engine.Managers.Graphics.AccelerationStructures;
using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Materials;
using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Rendering.Geometry;
using Straylight.Engine.Managers.Graphics.Rendering.Skinning;
using Straylight.Engine.Managers.Graphics.Scene;

namespace Straylight.Engine.Managers.Graphics.Rendering.Probes;

/// <summary>
/// Builds the scene as rays see it while the frame traces rays: the parts' bottom-level structures (<see cref="MeshStructures"/>),
/// then the top-level one placing every draw that casts a shadow, in the view or not, each with its draw's number as its id and
/// cutout draws not opaque, so shaders test their paint. Rays pass through glass and see a batch's own model rather than its shadow
/// mesh. An instanced skin places each of its copies where it stands as the mesh's part unposed, one structure for them all. A
/// batch's part places each of its copies, the batches nearest the focus first, until <see cref="MaxTracedCopies"/> are placed. It
/// runs after skinning, so posed parts are traced in this frame's pose; without ray tracing it holds nothing.
/// </summary>
internal sealed class RayTracingPass : IDisposable
{
    /// <summary>The most batch copies the scene places, so a field of grass can't fill it.</summary>
    public const int MaxTracedCopies = 1 << 16;

    private const int MinimumInstances = 64;

    private readonly GraphicsDevice _device;
    private readonly MeshTable _meshes;
    private readonly SkinningPass _skinning;
    private readonly MeshStructures _structures;
    private readonly GpuBuffer?[] _instances;
    private AccelerationStructureInstance[] _placed = Array.Empty<AccelerationStructureInstance>();
    private float[] _batchDistance = new float[16];
    private int[] _batchOrder = new int[16];
    private int[] _tracedCopies = new int[16];
    private GpuAccelerationStructure? _scene;

    public RayTracingPass(GraphicsDevice device, MeshTable meshes, SkinningPass skinning, int framesInFlight)
    {
        _device = device;
        _meshes = meshes;
        _skinning = skinning;
        _structures = new MeshStructures(device, framesInFlight);
        _instances = new GpuBuffer?[framesInFlight];
    }

    /// <summary>The most bytes the parts' structures no draw uses any more may take together before the longest unused are released.</summary>
    public long StructureBudget
    {
        get { return _structures.Budget; }
        set { _structures.Budget = value; }
    }

    /// <summary>After every draw is listed: plans the batches' copies and makes sure the top-level structure holds them all.</summary>
    public void Prepare(RenderContext context)
    {
        if (!context.RayTracing)
        {
            Release();
            return;
        }

        int copies = PlanCopies(context);
        int skins = CountSkins(context);
        context.AccelerationStructure = EnsureScene(context.Draws.Count + skins + copies);
    }

    public void Execute(RenderContext context)
    {
        GpuAccelerationStructure? scene = context.AccelerationStructure;
        if (scene == null)
        {
            return;
        }

        CommandList commands = context.Commands;
        _structures.Begin(commands, context.FrameSlot);
        DrawList draws = context.Draws;
        MeshInstances meshes = context.Scene.Meshes;
        int count = 0;
        for (int index = 0; index < context.SkinDrawStart; index++)
        {
            if (!draws.Casts[index])
            {
                continue;
            }

            int row = draws.Row[index];
            MeshHandle mesh = draws.Mesh[index];
            int partNumber = draws.Part[index];
            ReadOnlySpan<MeshPart> parts = _meshes.GetParts(mesh);
            ref readonly MeshPlace place = ref _meshes.GetPlace(mesh);
            GpuAccelerationStructure? structure;
            if (draws.Posed[index])
            {
                structure = _structures.GetPosed(meshes.Id[row], partNumber, parts[partNumber], draws.Vertices[index], place);
            }
            else
            {
                structure = _structures.GetShared(mesh, partNumber, parts[partNumber], place);
            }

            if (structure == null)
            {
                continue;
            }

            bool opaque = (draws.MaterialFlags[index] & MaterialFlags.Cutout) == 0;
            _placed[count] = new AccelerationStructureInstance(meshes.World[row], (uint)index, structure, 0xFF, opaque);
            count++;
        }

        count = PlaceSkins(context, count);
        count = PlaceBatches(context, count);
        _structures.ReleaseUnused();
        RenderStatistics statistics = context.Statistics;
        statistics.RayStructuresBuilt = _structures.Built;
        statistics.RayStructuresWaiting = _structures.Waiting;
        statistics.RayStructuresUnused = _structures.UnusedCount;
        statistics.RayStructureBytesUnused = _structures.UnusedBytes;
        _structures.Record(commands);
        GpuBuffer instances = EnsureInstances(context.FrameSlot);
        ReadOnlySpan<AccelerationStructureInstance> placed = new ReadOnlySpan<AccelerationStructureInstance>(_placed, 0, count);
        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(placed);
        instances.Write(bytes);
        commands.BuildTopLevel(scene, instances, count);
    }

    public void Dispose()
    {
        Release();
        _structures.Dispose();
    }

    /// <summary>Whether the batch draw draws the batch's own model, which rays see, rather than its shadow mesh or glass.</summary>
    private static bool IsTraced(RenderContext context, int draw)
    {
        DrawList draws = context.Draws;
        ReadOnlySpan<BatchDraw> batches = context.Batches;
        BatchDraw batch = batches[draws.Batch[draw]];
        return draws.Mesh[draw] == batch.Mesh && (draws.MaterialFlags[draw] & MaterialFlags.Transparent) == 0;
    }

    /// <summary>How many copies each batch draw places, the batches nearest the focus first; gives the sum.</summary>
    private int PlanCopies(RenderContext context)
    {
        DrawList draws = context.Draws;
        ReadOnlySpan<BatchDraw> batches = context.Batches;
        int first = context.BatchDrawStart;
        int drawCount = draws.Count - first;
        if (_tracedCopies.Length < drawCount)
        {
            int size = (int)BitOperations.RoundUpToPowerOf2((uint)drawCount);
            _tracedCopies = new int[size];
            _batchDistance = new float[size];
            _batchOrder = new int[size];
        }

        Vector3 focus = context.Camera.Position;
        if (context.HasFocus)
        {
            focus = context.Focus;
        }

        int planned = 0;
        for (int at = 0; at < drawCount; at++)
        {
            int draw = first + at;
            _tracedCopies[at] = 0;
            if (!IsTraced(context, draw))
            {
                continue;
            }

            BatchDraw batch = batches[draws.Batch[draw]];
            _batchDistance[planned] = Vector3.Distance(batch.Box.Center, focus);
            _batchOrder[planned] = at;
            planned++;
        }

        Array.Sort(_batchDistance, _batchOrder, 0, planned);
        int left = MaxTracedCopies;
        int total = 0;
        for (int index = 0; index < planned; index++)
        {
            int at = _batchOrder[index];
            BatchDraw batch = batches[draws.Batch[first + at]];
            int copies = Math.Min(batch.CopyCount, left);
            _tracedCopies[at] = copies;
            left -= copies;
            total += copies;
        }

        return total;
    }

    /// <summary>How many copies the instanced skins that cast a shadow place.</summary>
    private static int CountSkins(RenderContext context)
    {
        DrawList draws = context.Draws;
        ReadOnlySpan<SkinnedCopyDraw> skinned = context.SkinnedCopies;
        int first = context.SkinDrawStart;
        int total = 0;
        for (int at = 0; at < skinned.Length; at++)
        {
            if (draws.Casts[first + at])
            {
                total += skinned[at].Count;
            }
        }

        return total;
    }

    /// <summary>
    /// Places every copy of each instanced skin that casts a shadow where it stands, as its mesh's part unposed, after the instances
    /// already placed; gives how many are placed in all.
    /// </summary>
    private int PlaceSkins(RenderContext context, int count)
    {
        DrawList draws = context.Draws;
        ReadOnlySpan<SkinnedCopyDraw> skinned = context.SkinnedCopies;
        ReadOnlySpan<GpuSkinnedCopy> copies = _skinning.Copies;
        int first = context.SkinDrawStart;
        for (int at = 0; at < skinned.Length; at++)
        {
            int draw = first + at;
            if (!draws.Casts[draw])
            {
                continue;
            }

            MeshHandle mesh = draws.Mesh[draw];
            int partNumber = draws.Part[draw];
            ReadOnlySpan<MeshPart> parts = _meshes.GetParts(mesh);
            ref readonly MeshPlace place = ref _meshes.GetPlace(mesh);
            GpuAccelerationStructure? structure = _structures.GetShared(mesh, partNumber, parts[partNumber], place);
            if (structure == null)
            {
                continue;
            }

            bool opaque = (draws.MaterialFlags[draw] & MaterialFlags.Cutout) == 0;
            SkinnedCopyDraw drawn = skinned[at];
            int end = drawn.First + drawn.Count;
            for (int copy = drawn.First; copy < end; copy++)
            {
                Matrix4x4 world = copies[copy].GetWorld();
                _placed[count] = new AccelerationStructureInstance(world, (uint)draw, structure, 0xFF, opaque);
                count++;
            }
        }

        return count;
    }

    /// <summary>Places the planned copies of each batch draw after the instances already placed; gives how many are placed in all.</summary>
    private int PlaceBatches(RenderContext context, int count)
    {
        DrawList draws = context.Draws;
        InstanceBatches batches = context.Scene.InstanceBatches;
        ReadOnlySpan<BatchDraw> frameBatches = context.Batches;
        int first = context.BatchDrawStart;
        for (int draw = first; draw < draws.Count; draw++)
        {
            int copies = _tracedCopies[draw - first];
            if (copies == 0)
            {
                continue;
            }

            BatchDraw batch = frameBatches[draws.Batch[draw]];
            MeshHandle mesh = draws.Mesh[draw];
            int partNumber = draws.Part[draw];
            ReadOnlySpan<MeshPart> parts = _meshes.GetParts(mesh);
            ref readonly MeshPlace place = ref _meshes.GetPlace(mesh);
            GpuAccelerationStructure? structure = _structures.GetShared(mesh, partNumber, parts[partNumber], place);
            if (structure == null)
            {
                continue;
            }

            bool opaque = (draws.MaterialFlags[draw] & MaterialFlags.Cutout) == 0;
            ReadOnlySpan<Instance> placed = batches.GetCopies(batch.Row);
            float minScale = batches.MinScale[batch.Row];
            float maxScale = batches.MaxScale[batch.Row];
            for (int copy = 0; copy < copies; copy++)
            {
                Matrix4x4 world = placed[copy].ToMatrix(minScale, maxScale);
                _placed[count] = new AccelerationStructureInstance(world, (uint)draw, structure, 0xFF, opaque);
                count++;
            }
        }

        return count;
    }

    /// <summary>A top-level structure for at least that many instances; a larger one replaces a smaller one, released once the GPU is done with it.</summary>
    private GpuAccelerationStructure EnsureScene(int instanceCount)
    {
        if (_scene != null && _placed.Length >= instanceCount)
        {
            return _scene;
        }

        if (_scene != null)
        {
            _scene.Dispose();
        }

        int wanted = Math.Max(instanceCount, MinimumInstances);
        int capacity = (int)BitOperations.RoundUpToPowerOf2((uint)wanted);
        TopLevelDescription description = new TopLevelDescription(capacity);
        description.Name = "Scene";
        _scene = _device.CreateTopLevel(description);
        _placed = new AccelerationStructureInstance[capacity];
        return _scene;
    }

    /// <summary>The frame slot's buffer of instances, big enough for the top-level structure's.</summary>
    private GpuBuffer EnsureInstances(int slot)
    {
        long size = (long)_placed.Length * Unsafe.SizeOf<AccelerationStructureInstance>();
        GpuBuffer? instances = _instances[slot];
        if (instances != null && instances.Description.Size >= size)
        {
            return instances;
        }

        if (instances != null)
        {
            instances.Dispose();
        }

        BufferDescription description = new BufferDescription(size, BufferUsage.AccelerationStructureInput, MemoryLocation.Upload);
        description.Name = "Scene instances";
        instances = _device.CreateBuffer(description);
        _instances[slot] = instances;
        return instances;
    }

    private void Release()
    {
        if (_scene == null)
        {
            return;
        }

        _structures.Clear();
        _scene.Dispose();
        _scene = null;
        _placed = Array.Empty<AccelerationStructureInstance>();
        for (int slot = 0; slot < _instances.Length; slot++)
        {
            GpuBuffer? instances = _instances[slot];
            if (instances != null)
            {
                instances.Dispose();
            }

            _instances[slot] = null;
        }
    }
}
