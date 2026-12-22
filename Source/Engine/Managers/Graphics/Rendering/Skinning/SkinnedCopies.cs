using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Engine.Managers.Graphics.Rendering.Frame;
using Straylight.Engine.Managers.Graphics.Rendering.Geometry;

using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Materials;
using Straylight.Engine.Managers.Graphics.Meshes;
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
    private MeshHandle[] _mesh = new MeshHandle[16];
    private int[] _part = new int[16];
    private MaterialHandle[] _material = new MaterialHandle[16];
    private Vector4[] _outline = new Vector4[16];
    private MeshFlags[] _flags = new MeshFlags[16];
    private int[] _maxWeights = new int[16];
    private int[] _seen = new int[16];
    private int[] _count = new int[16];
    private int[] _nextSeen = new int[16];
    private int[] _nextUnseen = new int[16];
    private Bounds[] _box = new Bounds[16];
    private int _gatheringCount;
    private GpuSkinnedCopy[] _staged = new GpuSkinnedCopy[64];
    private int[] _stagedGathering = new int[64];
    private bool[] _stagedSeen = new bool[64];
    private int _stagedCount;
    private GpuSkinnedCopy[] _laidOut = new GpuSkinnedCopy[64];

    public SkinnedCopies(GraphicsDevice device, int framesInFlight)
    {
        _buffers = new FrameBufferRing(device, framesInFlight, "Skinned copies");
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
        _stagedCount = 0;
    }

    /// <summary>Adds a copy of the mesh's part whose skin stays in the box, in the world, seen by the camera or not.</summary>
    public void Add(MeshHandle mesh, int part, MaterialHandle material, Vector4 outline, MeshFlags flags, int maxWeights, in GpuSkinnedCopy copy, in Bounds box, bool inView)
    {
        GatheringKey key = new GatheringKey(mesh, part, material, outline, flags, maxWeights);
        int gathering;
        if (!_gatherings.TryGetValue(key, out gathering))
        {
            gathering = AddGathering(mesh, part, material, outline, flags, maxWeights);
            _gatherings.Add(key, gathering);
        }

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
            MeshHandle mesh = _mesh[gathering];
            int partNumber = _part[gathering];
            MaterialHandle material = _material[gathering];
            ReadOnlySpan<MeshPart> parts = meshes.GetParts(mesh);
            ref readonly MeshBuffers buffers = ref meshes.GetBuffers(mesh);
            MeshPart part = parts[partNumber];
            MaterialFlags materialFlags = materials.GetFlags(material);
            MeshFlags flags = _flags[gathering];
            int draw = draws.Add(-1, partNumber, mesh, material);
            draws.Master[draw] = materials.GetMaster(material);
            draws.MaterialFlags[draw] = materialFlags;
            draws.Indices[draw] = buffers.Indices;
            draws.FirstIndex[draw] = part.FirstIndex;
            draws.IndexCount[draw] = part.IndexCount;
            draws.InView[draw] = _seen[gathering] > 0;
            draws.Posed[draw] = true;
            draws.Positions[draw] = buffers.PositionsIndex;
            draws.PreviousPositions[draw] = buffers.PositionsIndex;
            draws.Attributes[draw] = buffers.AttributesIndex;
            draws.Casts[draw] = (materialFlags & MaterialFlags.Transparent) == 0 && (flags & MeshFlags.OutlineOnly) == 0;
            draws.Box[draw] = _box[gathering];
            SkinnedCopyDraw drawn = new SkinnedCopyDraw();
            drawn.Copies = buffer;
            drawn.First = first;
            drawn.Count = _count[gathering];
            drawn.InView = _seen[gathering];
            drawn.MaxWeights = _maxWeights[gathering];
            drawn.Outline = _outline[gathering];
            drawn.Flags = flags;
            context.AddSkinnedCopies(drawn);
            first += _count[gathering];
        }
    }

    public void Dispose()
    {
        _buffers.Dispose();
    }

    private int AddGathering(MeshHandle mesh, int part, MaterialHandle material, Vector4 outline, MeshFlags flags, int maxWeights)
    {
        int gathering = _gatheringCount;
        if (gathering == _mesh.Length)
        {
            int capacity = gathering * 2;
            Array.Resize(ref _mesh, capacity);
            Array.Resize(ref _part, capacity);
            Array.Resize(ref _material, capacity);
            Array.Resize(ref _outline, capacity);
            Array.Resize(ref _flags, capacity);
            Array.Resize(ref _maxWeights, capacity);
            Array.Resize(ref _seen, capacity);
            Array.Resize(ref _count, capacity);
            Array.Resize(ref _nextSeen, capacity);
            Array.Resize(ref _nextUnseen, capacity);
            Array.Resize(ref _box, capacity);
        }

        _mesh[gathering] = mesh;
        _part[gathering] = part;
        _material[gathering] = material;
        _outline[gathering] = outline;
        _flags[gathering] = flags;
        _maxWeights[gathering] = maxWeights;
        _seen[gathering] = 0;
        _count[gathering] = 0;
        _box[gathering] = Bounds.Empty;
        _gatheringCount = gathering + 1;
        return gathering;
    }

    /// <summary>What copies must share to be drawn together.</summary>
    private readonly struct GatheringKey : IEquatable<GatheringKey>
    {
        private readonly MeshHandle _mesh;
        private readonly int _part;
        private readonly MaterialHandle _material;
        private readonly Vector4 _outline;
        private readonly MeshFlags _flags;
        private readonly int _maxWeights;

        public GatheringKey(MeshHandle mesh, int part, MaterialHandle material, Vector4 outline, MeshFlags flags, int maxWeights)
        {
            _mesh = mesh;
            _part = part;
            _material = material;
            _outline = outline;
            _flags = flags;
            _maxWeights = maxWeights;
        }

        public bool Equals(GatheringKey other)
        {
            bool same = _mesh == other._mesh && _part == other._part && _material == other._material;
            return same && _outline == other._outline && _flags == other._flags && _maxWeights == other._maxWeights;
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
            hash.Add(_mesh.Value.Value);
            hash.Add(_part);
            hash.Add(_material.Value.Value);
            hash.Add(_outline);
            hash.Add(_flags);
            hash.Add(_maxWeights);
            return hash.ToHashCode();
        }
    }
}
