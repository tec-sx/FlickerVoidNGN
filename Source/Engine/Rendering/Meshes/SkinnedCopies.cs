using System.Numerics;
using System.Runtime.InteropServices;

using FlickerVoid.Engine.Graphics.Buffers;
using FlickerVoid.Engine.Graphics.Devices;
using FlickerVoid.Engine.Rendering.Extraction;
using FlickerVoid.Engine.Rendering.Materials;
using FlickerVoid.Engine.Rendering.Outlines;
using FlickerVoid.Engine.Rendering.Pipeline;
using FlickerVoid.Engine.Runtime.Geometry;

namespace FlickerVoid.Engine.Rendering.Meshes;

/// <summary>
/// The frame's instanced skins (<see cref="InstancedSkin"/>): every skinned part drawn that way, gathered by part, material,
/// outline, flags and the most joints its vertices blend, each gathering a draw whose copies (<see cref="GpuSkinnedCopy"/>) are laid out in one buffer for the frame,
/// those the view sees first, so the view draws only them and shadows draw them all.
/// </summary>
internal sealed class SkinnedCopies(IGraphicsDevice device) : IDisposable
{
    private static readonly int CopySize = Marshal.SizeOf<GpuSkinnedCopy>();

    private readonly IBuffer?[] _buffers = new IBuffer?[SceneRenderer.MaxFramesInFlight];
    private readonly Dictionary<Key, Gathering> _gatherings = [];
    private readonly List<Gathering> _order = [];
    private readonly List<GpuSkinnedCopy> _copies = [];

    /// <summary>Starts a frame with no copies.</summary>
    public void Begin()
    {
        foreach (Gathering gathering in _order)
        {
            gathering.Clear();
        }

        _order.Clear();
    }

    /// <summary>
    /// Adds a copy of the part, its vertices blending at most <paramref name="maxWeights"/> joints, whose skin stays in
    /// <paramref name="bounds"/> in the world, seen by the view or not.
    /// </summary>
    public void Add(GpuMeshPart part, GpuMaterial material, Outline? outline, MeshFlags flags, int maxWeights, in GpuSkinnedCopy copy, in Bounds bounds, bool inView)
    {
        Vector3? color = outline?.Color;
        Key key = new(part, material, color, flags, maxWeights);
        if (!_gatherings.TryGetValue(key, out Gathering? gathering))
        {
            gathering = new Gathering(part, material, outline, flags, maxWeights);
            _gatherings.Add(key, gathering);
        }

        if (gathering.IsEmpty)
        {
            _order.Add(gathering);
        }

        gathering.Add(copy, bounds, inView);
    }

    /// <summary>Lays the frame's copies out, gathering by gathering, uploads them, and adds a draw for each gathering to the context's.</summary>
    public void AddDraws(RenderContext context)
    {
        _copies.Clear();
        foreach (Gathering gathering in _order)
        {
            gathering.First = _copies.Count;
            _copies.AddRange(gathering.Seen);
            _copies.AddRange(gathering.Unseen);
        }

        ForgetUnused();
        if (_copies.Count == 0)
        {
            return;
        }

        IBuffer buffer = Ensure(context.FrameSlot, _copies.Count * CopySize);
        ReadOnlySpan<GpuSkinnedCopy> copies = CollectionsMarshal.AsSpan(_copies);
        buffer.Write(MemoryMarshal.AsBytes(copies));
        foreach (Gathering gathering in _order)
        {
            int count = gathering.Seen.Count + gathering.Unseen.Count;
            SkinnedCopyDraw drawn = new(buffer, gathering.First, count, gathering.Seen.Count, gathering.MaxWeights);
            IBuffer vertices = gathering.Part.Vertices;
            MeshDraw draw = new(-1, Matrix4x4.Identity, Matrix4x4.Identity, gathering.Part, vertices, vertices, gathering.Material, gathering.Outline, gathering.Flags, gathering.Bounds, gathering.Seen.Count > 0)
            {
                Posed = true,
                SkinnedCopies = drawn,
            };
            context.Draws.Add(draw);
        }
    }

    public void Dispose()
    {
        foreach (IBuffer? buffer in _buffers)
        {
            buffer?.Dispose();
        }
    }

    // Gatherings of parts no longer drawn are let go, so a model unloaded is not held.
    private void ForgetUnused()
    {
        if (_gatherings.Count <= _order.Count * 2)
        {
            return;
        }

        _gatherings.Clear();
        foreach (Gathering gathering in _order)
        {
            Key key = new(gathering.Part, gathering.Material, gathering.Outline?.Color, gathering.Flags, gathering.MaxWeights);
            _gatherings.Add(key, gathering);
        }
    }

    private IBuffer Ensure(int slot, int size)
    {
        IBuffer? buffer = _buffers[slot];
        if (buffer is not null && buffer.Description.Size >= size)
        {
            return buffer;
        }

        buffer?.Dispose();
        long capacity = (long)BitOperations.RoundUpToPowerOf2((uint)Math.Max(size, CopySize));
        BufferDescription description = new(capacity, BufferUsage.ShaderRead, MemoryLocation.Upload) { Name = $"Skinned copies {slot}" };
        buffer = device.CreateBuffer(description);
        _buffers[slot] = buffer;
        return buffer;
    }

    private readonly record struct Key(GpuMeshPart Part, GpuMaterial Material, Vector3? Outline, MeshFlags Flags, int MaxWeights);

    /// <summary>
    /// The copies of one part in one material, outline, flags and most weights this frame: those seen, those not, and the box
    /// round all.
    /// </summary>
    private sealed class Gathering(GpuMeshPart part, GpuMaterial material, Outline? outline, MeshFlags flags, int maxWeights)
    {
        public int MaxWeights { get; } = maxWeights;

        public GpuMeshPart Part { get; } = part;

        public GpuMaterial Material { get; } = material;

        public Outline? Outline { get; } = outline;

        public MeshFlags Flags { get; } = flags;

        public List<GpuSkinnedCopy> Seen { get; } = [];

        public List<GpuSkinnedCopy> Unseen { get; } = [];

        public Bounds Bounds { get; private set; } = Bounds.Empty;

        public int First { get; set; }

        public bool IsEmpty => Seen.Count == 0 && Unseen.Count == 0;

        public void Add(in GpuSkinnedCopy copy, in Bounds bounds, bool inView)
        {
            if (inView)
            {
                Seen.Add(copy);
            }
            else
            {
                Unseen.Add(copy);
            }

            Bounds = Bounds.Include(bounds);
        }

        public void Clear()
        {
            Seen.Clear();
            Unseen.Clear();
            Bounds = Bounds.Empty;
        }
    }
}
