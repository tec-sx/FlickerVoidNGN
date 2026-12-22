using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Materials;
using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Rendering.Frame;
using Straylight.Engine.Managers.Graphics.Rendering.Geometry;
using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Managers.Graphics.Rendering.Skinning;

/// <summary>
/// The frame's instanced skins: every skinned part drawn that way, gathered by mesh, part, material, outline, flags and the most
/// joints its vertices blend. Each gathering is one draw, whose copies lie together in one buffer for the frame, those the camera
/// sees first, so the view draws only them and shadows draw them all. Copies are staged as they come, then laid out gathering by
/// gathering with one counting pass.
/// </summary>
internal sealed class SkinnedCopies : IDisposable
{
    private readonly FrameBufferRing _buffers;
    private readonly Dictionary<GatheringKey, int> _gatherings = new Dictionary<GatheringKey, int>();
    private GatheringKey[] _keys = new GatheringKey[16];

    // The gathering that the copy after one of each joined the last time, where the next is looked for first, as the parts of a
    // crowd's walkers follow each other in the same order.
    private int[] _after = new int[16];
    private int[] _seen = new int[16];
    private int[] _count = new int[16];
    private int[] _nextSeen = new int[16];
    private int[] _nextUnseen = new int[16];
    private Bounds[] _box = new Bounds[16];
    private int _gatheringCount;
    private int _last;
    private GpuSkinnedCopy[] _staged = new GpuSkinnedCopy[64];
    private int[] _stagedGathering = new int[64];
    private bool[] _stagedSeen = new bool[64];
    private int _stagedCount;
    private GpuSkinnedCopy[] _laidOut = new GpuSkinnedCopy[64];

    public SkinnedCopies(GraphicsDevice device, int framesInFlight)
    {
        _buffers = new FrameBufferRing(device, framesInFlight, BufferUsage.ShaderRead, "Skinned copies");
    }

    /// <summary>The frame's copies as they were laid out, which each draw names by its first and its count.</summary>
    public ReadOnlySpan<GpuSkinnedCopy> LaidOut
    {
        get { return new ReadOnlySpan<GpuSkinnedCopy>(_laidOut, 0, _stagedCount); }
    }

    /// <summary>Starts a frame with no copies, in the next buffer of the ring.</summary>
    public void Begin()
    {
        _buffers.Advance();
        _gatherings.Clear();
        _gatheringCount = 0;
        _last = 0;
        _stagedCount = 0;
    }

    /// <summary>Adds a copy of the mesh's part whose skin stays in the box, in the world, seen by the camera or not.</summary>
    public void Add(MeshHandle mesh, int part, MaterialHandle material, Vector4 outline, MeshFlags flags, int maxWeights, in GpuSkinnedCopy copy, in Bounds box, bool inView)
    {
        GatheringKey key = new GatheringKey(mesh, part, material, outline, flags, maxWeights);
        int gathering = _after[_last];
        if (gathering >= _gatheringCount || !_keys[gathering].Equals(key))
        {
            if (!_gatherings.TryGetValue(key, out gathering))
            {
                gathering = AddGathering(key);
                _gatherings.Add(key, gathering);
            }

            _after[_last] = gathering;
        }

        _last = gathering;

        if (inView)
        {
            _seen[gathering]++;
        }

        _count[gathering]++;
        _box[gathering] = _box[gathering].Include(box);
        if (_stagedCount == _staged.Length)
        {
            int capacity = _staged.Length * 2;
            Array.Resize(ref _staged, capacity);
            Array.Resize(ref _stagedGathering, capacity);
            Array.Resize(ref _stagedSeen, capacity);
        }

        _staged[_stagedCount] = copy;
        _stagedGathering[_stagedCount] = gathering;
        _stagedSeen[_stagedCount] = inView;
        _stagedCount++;
    }

    /// <summary>Lays the frame's copies out, uploads them and adds a draw for each gathering, after the rows' draws.</summary>
    public void AddDraws(RenderContext context)
    {
        if (_stagedCount == 0)
        {
            return;
        }

        int running = 0;
        for (int gathering = 0; gathering < _gatheringCount; gathering++)
        {
            _nextSeen[gathering] = running;
            _nextUnseen[gathering] = running + _seen[gathering];
            running += _count[gathering];
        }

        if (_laidOut.Length < _stagedCount)
        {
            _laidOut = new GpuSkinnedCopy[_staged.Length];
        }

        for (int index = 0; index < _stagedCount; index++)
        {
            int gathering = _stagedGathering[index];
            int at;
            if (_stagedSeen[index])
            {
                at = _nextSeen[gathering];
                _nextSeen[gathering] = at + 1;
            }
            else
            {
                at = _nextUnseen[gathering];
                _nextUnseen[gathering] = at + 1;
            }

            _laidOut[at] = _staged[index];
        }

        ReadOnlySpan<GpuSkinnedCopy> copies = new ReadOnlySpan<GpuSkinnedCopy>(_laidOut, 0, _stagedCount);
        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(copies);
        GpuBuffer buffer = _buffers.Get(bytes.Length);
        buffer.Write(bytes);
        MeshTable meshes = context.Meshes;
        MaterialTable materials = context.Materials;
        DrawList draws = context.Draws;
        int first = 0;
        for (int gathering = 0; gathering < _gatheringCount; gathering++)
        {
            ref readonly GatheringKey key = ref _keys[gathering];
            MeshHandle mesh = key.Mesh;
            int partNumber = key.Part;
            MaterialHandle material = key.Material;
            ReadOnlySpan<MeshPart> parts = meshes.GetParts(mesh);
            ref readonly MeshPlace place = ref meshes.GetPlace(mesh);
            MeshPart part = parts[partNumber];
            MaterialFlags materialFlags = materials.GetFlags(material);
            MeshFlags flags = key.Flags;
            int draw = draws.Add(-1, partNumber, mesh, material);
            draws.Master[draw] = materials.GetMaster(material);
            draws.MaterialFlags[draw] = materialFlags;
            draws.Place(draw, place, part);
            draws.InView[draw] = _seen[gathering] > 0;
            draws.Posed[draw] = true;
            draws.Casts[draw] = (materialFlags & MaterialFlags.Transparent) == 0 && (flags & MeshFlags.OutlineOnly) == 0;
            draws.Box[draw] = _box[gathering];
            SkinnedCopyDraw drawn = new SkinnedCopyDraw();
            drawn.Copies = buffer;
            drawn.First = first;
            drawn.Count = _count[gathering];
            drawn.InView = _seen[gathering];
            drawn.MaxWeights = key.MaxWeights;
            drawn.Outline = key.Outline;
            drawn.Flags = flags;
            context.AddSkinnedCopies(drawn);
            first += _count[gathering];
        }
    }

    public void Dispose()
    {
        _buffers.Dispose();
    }

    private int AddGathering(in GatheringKey key)
    {
        int gathering = _gatheringCount;
        if (gathering == _keys.Length)
        {
            int capacity = gathering * 2;
            Array.Resize(ref _keys, capacity);
            Array.Resize(ref _after, capacity);
            Array.Resize(ref _seen, capacity);
            Array.Resize(ref _count, capacity);
            Array.Resize(ref _nextSeen, capacity);
            Array.Resize(ref _nextUnseen, capacity);
            Array.Resize(ref _box, capacity);
        }

        _keys[gathering] = key;
        _after[gathering] = 0;
        _seen[gathering] = 0;
        _count[gathering] = 0;
        _box[gathering] = Bounds.Empty;
        _gatheringCount = gathering + 1;
        return gathering;
    }

    /// <summary>What copies must share to be drawn together.</summary>
    private readonly struct GatheringKey : IEquatable<GatheringKey>
    {
        public readonly MeshHandle Mesh;
        public readonly int Part;
        public readonly MaterialHandle Material;
        public readonly Vector4 Outline;
        public readonly MeshFlags Flags;
        public readonly int MaxWeights;

        public GatheringKey(MeshHandle mesh, int part, MaterialHandle material, Vector4 outline, MeshFlags flags, int maxWeights)
        {
            Mesh = mesh;
            Part = part;
            Material = material;
            Outline = outline;
            Flags = flags;
            MaxWeights = maxWeights;
        }

        public bool Equals(GatheringKey other)
        {
            bool same = Mesh == other.Mesh && Part == other.Part && Material == other.Material;
            return same && Outline == other.Outline && Flags == other.Flags && MaxWeights == other.MaxWeights;
        }

        public override bool Equals(object? obj)
        {
            if (obj is GatheringKey)
            {
                GatheringKey other = (GatheringKey)obj;
                return Equals(other);
            }

            return false;
        }

        public override int GetHashCode()
        {
            HashCode hash = new HashCode();
            hash.Add(Mesh.Value.Value);
            hash.Add(Part);
            hash.Add(Material.Value.Value);
            hash.Add(Outline);
            hash.Add(Flags);
            hash.Add(MaxWeights);
            return hash.ToHashCode();
        }
    }
}
