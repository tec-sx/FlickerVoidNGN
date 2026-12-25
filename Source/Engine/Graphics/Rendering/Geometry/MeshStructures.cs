using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Engine.Graphics.AccelerationStructures;
using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Services.Common;

namespace Straylight.Engine.Graphics.Rendering.Geometry;

/// <summary>
/// The bottom-level acceleration structures of the parts the frame traces: one for each part of each mesh, shared by every row and
/// batch drawing it and built once (again when the mesh's vertices are replaced), then copied into the memory it needs at least; and
/// one for each posed part of each posed row, refitted whenever its pose was skinned into other positions. A frame builds up to
/// <see cref="BuildLimit"/> triangles, what is over it waits for the frames to come. A structure no draw uses any more is kept, so a
/// mesh that comes back is traced without a build, until those kept so take more memory than <see cref="Budget"/>: then the longest
/// unused are released first. Those of a mesh that is gone, or has other contents, go at once, and so do those of a posed row, whose id
/// may never come back and whose pose is another when it does.
/// </summary>
internal sealed class MeshStructures : IDisposable
{
    /// <summary>The bytes of unused structures kept until a renderer says otherwise: 256 megabytes.</summary>
    public const long DefaultBudget = 256L << 20;

    /// <summary>The triangles a structure counts for at least, as every build has a cost of its own.</summary>
    public const int SmallestBuild = 1024;

    private const int DefaultBuildLimit = 1 << 19;

    private readonly GraphicsDevice _device;
    private readonly MeshTable _meshes;
    private readonly CompactedSizes[] _sizes;
    private readonly List<Asked>[] _asked;
    private readonly Dictionary<long, Entry> _posed = new Dictionary<long, Entry>();
    private readonly List<Entry> _held = new List<Entry>();
    private Entry?[]?[] _shared = new Entry?[64][];
    private BottomLevelBuild[] _builds = new BottomLevelBuild[16];
    private Entry[] _built = new Entry[16];
    private int _buildCount;
    private Entry[] _unused = new Entry[16];
    private int[] _unusedSince = new int[16];
    private int _triangles;
    private int _frame;
    private int _slot;

    /// <summary>The most bytes the structures no draw used this frame may take together.</summary>
    public long Budget = DefaultBudget;

    /// <summary>The most triangles a frame builds structures from; a structure of more is built alone.</summary>
    public int BuildLimit = DefaultBuildLimit;

    /// <summary>The structures built anew since <see cref="Begin"/>, refits not counted.</summary>
    public int Built;

    /// <summary>The structures asked for since <see cref="Begin"/> that wait for a later frame.</summary>
    public int Waiting;

    /// <summary>The structures no draw used this frame that are kept, and their bytes, as of <see cref="ReleaseUnused"/>.</summary>
    public int UnusedCount;
    public long UnusedBytes;

    public MeshStructures(GraphicsDevice device, MeshTable meshes, int framesInFlight)
    {
        _device = device;
        _meshes = meshes;
        _sizes = new CompactedSizes[framesInFlight];
        _asked = new List<Asked>[framesInFlight];
        for (int slot = 0; slot < framesInFlight; slot++)
        {
            _sizes[slot] = new CompactedSizes(device, DefaultBuildLimit / SmallestBuild);
            _asked[slot] = new List<Asked>();
        }
    }

    /// <summary>
    /// Starts the frame of that slot, whose list ran when the slot was last used: no structure is used yet and no build queued, and
    /// those built then are copied into the memory they need.
    /// </summary>
    public void Begin(CommandList commands, int slot)
    {
        _frame++;
        _slot = slot;
        _buildCount = 0;
        _triangles = 0;
        Built = 0;
        Waiting = 0;
        Compact(commands);
    }

    /// <summary>The structure the mesh's part is traced in, queuing its build the first time; null while it waits for one.</summary>
    public GpuAccelerationStructure? GetShared(MeshHandle mesh, int partNumber, in MeshPart part, in MeshPlace place)
    {
        int row = mesh.Value.Index;
        if (row >= _shared.Length)
        {
            int length = (int)BitOperations.RoundUpToPowerOf2((uint)row + 1);
            Array.Resize(ref _shared, length);
        }

        Entry?[]? parts = _shared[row];
        if (parts == null || partNumber >= parts.Length)
        {
            Array.Resize(ref parts, partNumber + 1);
            _shared[row] = parts;
        }

        Entry? entry = parts[partNumber];
        if (entry == null)
        {
            entry = new Entry();
            parts[partNumber] = entry;
        }

        entry.Mesh = mesh;

        if (entry.Structure == null || entry.Version != place.Version)
        {
            return Build(entry, part, place.Vertices, place);
        }

        entry.LastUsed = _frame;
        return entry.Structure;
    }

    /// <summary>
    /// The structure the posed row's part is traced in, queuing its build, or its refit when it was posed into other positions; null
    /// while it waits for its build.
    /// </summary>
    public GpuAccelerationStructure? GetPosed(int id, MeshHandle mesh, int partNumber, in MeshPart part, in VertexPlace vertices, in MeshPlace place)
    {
        long key = PairKey.Of(id, partNumber);
        Entry? entry;
        if (!_posed.TryGetValue(key, out entry))
        {
            entry = new Entry();
            entry.Posed = true;
            entry.Key = key;
        }

        entry.Mesh = mesh;

        if (entry.Structure == null || entry.Version != place.Version)
        {
            return Build(entry, part, vertices, place);
        }

        if (entry.Positions != vertices.Positions || !ReferenceEquals(entry.Vertices, vertices.Buffer))
        {
            Queue(entry, part, vertices, place, true);
        }

        entry.LastUsed = _frame;
        return entry.Structure;
    }

    /// <summary>
    /// Releases the structures no draw can use again, counts those no draw used since <see cref="Begin"/> and, while they take more
    /// than <see cref="Budget"/>, releases the longest unused first; the device frees them once the GPU is done with them.
    /// </summary>
    public void ReleaseUnused()
    {
        int count = 0;
        long bytes = 0;
        for (int index = _held.Count - 1; index >= 0; index--)
        {
            Entry held = _held[index];
            if (held.LastUsed == _frame)
            {
                continue;
            }

            ref readonly MeshPlace place = ref _meshes.GetPlace(held.Mesh);
            if (held.Posed || place.Version != held.Version)
            {
                Release(held);
                continue;
            }

            if (count == _unused.Length)
            {
                Array.Resize(ref _unused, count * 2);
                Array.Resize(ref _unusedSince, count * 2);
            }

            _unused[count] = held;
            _unusedSince[count] = held.LastUsed;
            bytes += held.Structure!.Size;
            count++;
        }

        if (bytes > Budget)
        {
            Array.Sort(_unusedSince, _unused, 0, count);
        }

        int released = 0;
        while (bytes > Budget && released < count)
        {
            Entry entry = _unused[released];
            bytes -= entry.Structure!.Size;
            Release(entry);
            released++;
        }

        Array.Clear(_unused, 0, count);
        UnusedCount = count - released;
        UnusedBytes = bytes;
    }

    /// <summary>Records the builds and refits queued since <see cref="Begin"/> and asks how small the still meshes' structures can be.</summary>
    public void Record(CommandList commands)
    {
        ReadOnlySpan<BottomLevelBuild> builds = new ReadOnlySpan<BottomLevelBuild>(_builds, 0, _buildCount);
        commands.BuildBottomLevels(builds);
        CompactedSizes sizes = _sizes[_slot];
        List<Asked> asked = _asked[_slot];
        for (int index = 0; index < _buildCount; index++)
        {
            Asked ask = new Asked();
            ask.Entry = _built[index];
            ask.Structure = _builds[index].Structure;
            if (!ask.Entry.Posed && sizes.Ask(commands, ask.Structure))
            {
                asked.Add(ask);
            }
        }
    }

    /// <summary>Releases every structure; the next frame builds what it traces again.</summary>
    public void Clear()
    {
        for (int index = 0; index < _held.Count; index++)
        {
            _held[index].Structure!.Dispose();
            _held[index].Structure = null;
        }

        _held.Clear();
        _posed.Clear();
        Array.Clear(_shared);
    }

    public void Dispose()
    {
        Clear();
        for (int slot = 0; slot < _sizes.Length; slot++)
        {
            _sizes[slot].Dispose();
        }
    }

    /// <summary>Copies the structures built in the slot's last frame into the memory they need.</summary>
    private void Compact(CommandList commands)
    {
        CompactedSizes sizes = _sizes[_slot];
        List<Asked> asked = _asked[_slot];
        bool copied = false;
        for (int number = 0; number < asked.Count; number++)
        {
            Entry entry = asked[number].Entry;
            GpuAccelerationStructure whole = asked[number].Structure;
            if (!ReferenceEquals(entry.Structure, whole))
            {
                // It was released, or built again, since.
                continue;
            }

            long size = sizes.Read(number);
            if (size == 0)
            {
                continue;
            }

            GpuAccelerationStructure compact = _device.CreateCompacted(whole, size);
            commands.CopyCompacted(whole, compact);
            entry.Structure = compact;
            whole.Dispose();
            copied = true;
        }

        if (copied)
        {
            commands.FinishCopies();
        }

        asked.Clear();
        sizes.Clear();
    }

    /// <summary>Queues the build of a new structure for the part, unless the frame builds enough already.</summary>
    private GpuAccelerationStructure? Build(Entry entry, in MeshPart part, in VertexPlace vertices, in MeshPlace place)
    {
        int triangles = Math.Max(part.IndexCount / 3, SmallestBuild);
        if (_triangles > 0 && _triangles + triangles > BuildLimit)
        {
            Waiting++;
            return null;
        }

        _triangles += triangles;
        BottomLevelDescription description = new BottomLevelDescription(place.VertexCount, part.IndexCount, entry.Posed);
        description.Name = "Mesh part";
        GpuAccelerationStructure made = _device.CreateBottomLevel(description);
        if (entry.Structure == null)
        {
            entry.HeldAt = _held.Count;
            _held.Add(entry);
            if (entry.Posed)
            {
                _posed.Add(entry.Key, entry);
            }
        }
        else
        {
            entry.Structure.Dispose();
        }

        entry.Structure = made;
        entry.Version = place.Version;
        entry.LastUsed = _frame;
        Built++;
        Queue(entry, part, vertices, place, false);
        return made;
    }

    private void Queue(Entry entry, in MeshPart part, in VertexPlace vertices, in MeshPlace place, bool refit)
    {
        if (_buildCount == _builds.Length)
        {
            Array.Resize(ref _builds, _buildCount * 2);
            Array.Resize(ref _built, _buildCount * 2);
        }

        BottomLevelGeometry geometry = new BottomLevelGeometry(vertices.Buffer!, place.VertexCount, MeshTable.PositionSize, place.Buffer!, part.IndexCount);
        geometry.FirstVertexByte = vertices.Positions;
        geometry.FirstIndex = place.FirstIndex + part.FirstIndex;
        entry.Vertices = vertices.Buffer;
        entry.Positions = vertices.Positions;
        _builds[_buildCount] = new BottomLevelBuild(entry.Structure!, geometry, refit);
        _built[_buildCount] = entry;
        _buildCount++;
    }

    private void Release(Entry entry)
    {
        entry.Structure!.Dispose();
        entry.Structure = null;
        int last = _held.Count - 1;
        Entry moved = _held[last];
        _held[entry.HeldAt] = moved;
        moved.HeldAt = entry.HeldAt;
        _held.RemoveAt(last);
        if (entry.Posed)
        {
            _posed.Remove(entry.Key);
        }
    }

    /// <summary>A part's structure, null when it was released, the mesh's contents and the positions it was built from, and the frame that last used it.</summary>
    private sealed class Entry
    {
        public GpuAccelerationStructure? Structure;
        public MeshHandle Mesh;
        public bool Posed;
        public long Key;
        public int HeldAt;
        public uint Version;
        public GpuBuffer? Vertices;
        public uint Positions;
        public int LastUsed;
    }

    /// <summary>A structure as it was built, whose least size the GPU is asked for.</summary>
    private struct Asked
    {
        public Entry Entry;
        public GpuAccelerationStructure Structure;
    }
}
