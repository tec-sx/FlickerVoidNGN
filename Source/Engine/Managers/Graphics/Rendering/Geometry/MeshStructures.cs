using System;
using System.Collections.Generic;

using Straylight.Engine.Managers.Graphics.AccelerationStructures;
using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Meshes;

namespace Straylight.Engine.Managers.Graphics.Rendering.Geometry;

/// <summary>
/// The bottom-level acceleration structures of the parts the frame traces: one for each part of each mesh, shared by every row and
/// batch drawing it and built once (again when the mesh's vertices are replaced), and one for each posed part of each posed row,
/// refitted whenever its pose was skinned into other positions. A structure no draw uses any more is kept, so a mesh that comes
/// back is traced without a build, until those kept so take more memory than <see cref="Budget"/>: then the longest unused are
/// released first.
/// </summary>
internal sealed class MeshStructures : IDisposable
{
    /// <summary>The bytes of unused structures kept until a renderer says otherwise: 256 megabytes.</summary>
    public const long DefaultBudget = 256L << 20;

    private readonly GraphicsDevice _device;
    private readonly Dictionary<long, Entry> _shared = new Dictionary<long, Entry>();
    private readonly Dictionary<long, Entry> _posed = new Dictionary<long, Entry>();
    private BottomLevelBuild[] _builds = new BottomLevelBuild[16];
    private int _buildCount;
    private Entry[] _unused = new Entry[16];
    private int[] _unusedSince = new int[16];
    private int _frame;

    /// <summary>The most bytes the structures no draw used this frame may take together.</summary>
    public long Budget = DefaultBudget;

    /// <summary>The structures built anew since <see cref="Begin"/>, refits not counted.</summary>
    public int Built;

    /// <summary>The structures no draw used this frame that are kept, and their bytes, as of <see cref="ReleaseUnused"/>.</summary>
    public int UnusedCount;
    public long UnusedBytes;

    public MeshStructures(GraphicsDevice device)
    {
        _device = device;
    }

    /// <summary>The builds and refits queued since <see cref="Begin"/>.</summary>
    public ReadOnlySpan<BottomLevelBuild> Builds
    {
        get { return new ReadOnlySpan<BottomLevelBuild>(_builds, 0, _buildCount); }
    }

    /// <summary>Starts a frame: no structure is used yet and no build queued.</summary>
    public void Begin()
    {
        _frame++;
        _buildCount = 0;
        Built = 0;
    }

    /// <summary>The structure the mesh's part is traced in, queuing its build the first time.</summary>
    public GpuAccelerationStructure GetShared(MeshHandle mesh, int partNumber, in MeshPart part, in MeshPlace place)
    {
        long key = ((long)mesh.Value.Value << 32) | (uint)partNumber;
        return Get(_shared, key, part, place.Vertices, place, false);
    }

    /// <summary>The structure the posed row's part is traced in, queuing its build, or its refit when it was posed into other positions.</summary>
    public GpuAccelerationStructure GetPosed(int id, int partNumber, in MeshPart part, in VertexPlace vertices, in MeshPlace place)
    {
        long key = ((long)id << 32) | (uint)partNumber;
        return Get(_posed, key, part, vertices, place, true);
    }

    /// <summary>
    /// Counts the structures no draw used since <see cref="Begin"/> and, while they take more than <see cref="Budget"/>, releases the
    /// longest unused first; the device frees them once the GPU is done with them.
    /// </summary>
    public void ReleaseUnused()
    {
        int count = 0;
        long bytes = 0;
        count = GatherUnused(_shared, count, ref bytes);
        count = GatherUnused(_posed, count, ref bytes);
        if (bytes > Budget)
        {
            Array.Sort(_unusedSince, _unused, 0, count);
        }

        int released = 0;
        while (bytes > Budget && released < count)
        {
            Entry entry = _unused[released];
            entry.Owner.Remove(entry.Key);
            entry.Structure.Dispose();
            bytes -= entry.Structure.Size;
            released++;
        }

        Array.Clear(_unused, 0, count);
        UnusedCount = count - released;
        UnusedBytes = bytes;
    }

    public void Dispose()
    {
        foreach (KeyValuePair<long, Entry> entry in _shared)
        {
            entry.Value.Structure.Dispose();
        }

        foreach (KeyValuePair<long, Entry> entry in _posed)
        {
            entry.Value.Structure.Dispose();
        }

        _shared.Clear();
        _posed.Clear();
    }

    private GpuAccelerationStructure Get(Dictionary<long, Entry> entries, long key, in MeshPart part, in VertexPlace vertices, in MeshPlace place, bool posed)
    {
        BottomLevelGeometry geometry = new BottomLevelGeometry(vertices.Buffer!, place.VertexCount, MeshTable.PositionSize, place.Buffer!, part.IndexCount);
        geometry.FirstVertexByte = vertices.Positions;
        geometry.FirstIndex = place.FirstIndex + part.FirstIndex;
        Entry? entry;
        bool known = entries.TryGetValue(key, out entry);
        bool fits = known && entry!.Version == place.Version;
        if (fits && entry!.Positions == vertices.Positions && ReferenceEquals(entry.Vertices, vertices.Buffer))
        {
            entry.LastUsed = _frame;
            return entry.Structure;
        }

        if (fits && posed && entry!.LastUsed != _frame)
        {
            entry.Vertices = vertices.Buffer;
            entry.Positions = vertices.Positions;
            entry.LastUsed = _frame;
            Queue(entry.Structure, geometry, true);
            return entry.Structure;
        }

        if (known)
        {
            entry!.Structure.Dispose();
        }

        BottomLevelDescription description = new BottomLevelDescription(place.VertexCount, part.IndexCount, posed);
        description.Name = "Mesh part";
        Entry made = new Entry();
        made.Owner = entries;
        made.Key = key;
        made.Structure = _device.CreateBottomLevel(description);
        made.Version = place.Version;
        made.Vertices = vertices.Buffer;
        made.Positions = vertices.Positions;
        made.LastUsed = _frame;
        entries[key] = made;
        Built++;
        Queue(made.Structure, geometry, false);
        return made.Structure;
    }

    private void Queue(GpuAccelerationStructure structure, in BottomLevelGeometry geometry, bool refit)
    {
        if (_buildCount == _builds.Length)
        {
            Array.Resize(ref _builds, _buildCount * 2);
        }

        _builds[_buildCount] = new BottomLevelBuild(structure, geometry, refit);
        _buildCount++;
    }

    /// <summary>Lists the entries no draw used this frame after those already listed, adding their bytes; gives how many are listed.</summary>
    private int GatherUnused(Dictionary<long, Entry> entries, int count, ref long bytes)
    {
        foreach (KeyValuePair<long, Entry> entry in entries)
        {
            Entry held = entry.Value;
            if (held.LastUsed == _frame)
            {
                continue;
            }

            if (count == _unused.Length)
            {
                Array.Resize(ref _unused, count * 2);
                Array.Resize(ref _unusedSince, count * 2);
            }

            _unused[count] = held;
            _unusedSince[count] = held.LastUsed;
            bytes += held.Structure.Size;
            count++;
        }

        return count;
    }

    /// <summary>A part's structure, where it is kept, the mesh's contents and the positions it was built from, and the frame that last used it.</summary>
    private sealed class Entry
    {
        public Dictionary<long, Entry> Owner = null!;
        public long Key;
        public GpuAccelerationStructure Structure = null!;
        public uint Version;
        public GpuBuffer? Vertices;
        public uint Positions;
        public int LastUsed;
    }
}
