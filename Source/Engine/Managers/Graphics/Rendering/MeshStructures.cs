using System;
using System.Collections.Generic;

using Straylight.Engine.Managers.Graphics.AccelerationStructures;
using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Meshes;

namespace Straylight.Engine.Managers.Graphics.Rendering;

/// <summary>
/// The bottom-level acceleration structures of the parts the frame traces: one for each part of each mesh, shared by every row and
/// batch drawing it and built once (again when the mesh's vertices are replaced), and one for each posed part of each posed row,
/// refitted whenever its pose was skinned into other positions. The structures no draw used in a frame are released.
/// </summary>
internal sealed class MeshStructures : IDisposable
{
    private const int PositionStride = 12;

    private readonly GraphicsDevice _device;
    private readonly Dictionary<long, Entry> _shared = new Dictionary<long, Entry>();
    private readonly Dictionary<long, Entry> _posed = new Dictionary<long, Entry>();
    private BottomLevelBuild[] _builds = new BottomLevelBuild[16];
    private int _buildCount;
    private long[] _gone = new long[16];
    private int _frame;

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
    }

    /// <summary>The structure the mesh's part is traced in, queuing its build the first time.</summary>
    public GpuAccelerationStructure GetShared(MeshHandle mesh, int partNumber, in MeshPart part, in MeshBuffers buffers)
    {
        long key = ((long)mesh.Value.Value << 32) | (uint)partNumber;
        return Get(_shared, key, part, buffers.Positions!, buffers, false);
    }

    /// <summary>The structure the posed row's part is traced in, queuing its build, or its refit when it was posed into other positions.</summary>
    public GpuAccelerationStructure GetPosed(int id, int partNumber, in MeshPart part, GpuBuffer positions, in MeshBuffers buffers)
    {
        long key = ((long)id << 32) | (uint)partNumber;
        return Get(_posed, key, part, positions, buffers, true);
    }

    /// <summary>Releases the structures no draw used since <see cref="Begin"/>; the device frees them once the GPU is done with them.</summary>
    public void ReleaseUnused()
    {
        ReleaseUnused(_shared);
        ReleaseUnused(_posed);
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

    private GpuAccelerationStructure Get(Dictionary<long, Entry> entries, long key, in MeshPart part, GpuBuffer positions, in MeshBuffers buffers, bool posed)
    {
        BottomLevelGeometry geometry = new BottomLevelGeometry(positions, buffers.VertexCount, PositionStride, buffers.Indices!, part.IndexCount);
        geometry.FirstIndex = part.FirstIndex;
        Entry? entry;
        bool known = entries.TryGetValue(key, out entry);
        bool fits = known && entry!.Structure.VertexCount == buffers.VertexCount && entry.Structure.IndexCount == part.IndexCount && ReferenceEquals(entry.Indices, buffers.Indices);
        if (fits && ReferenceEquals(entry!.Positions, positions))
        {
            entry.LastUsed = _frame;
            return entry.Structure;
        }

        if (fits && posed && entry!.LastUsed != _frame)
        {
            entry.Positions = positions;
            entry.LastUsed = _frame;
            Queue(entry.Structure, geometry, true);
            return entry.Structure;
        }

        if (known)
        {
            entry!.Structure.Dispose();
        }

        BottomLevelDescription description = new BottomLevelDescription(buffers.VertexCount, part.IndexCount, posed);
        description.Name = "Mesh part";
        Entry made = new Entry();
        made.Structure = _device.CreateBottomLevel(description);
        made.Positions = positions;
        made.Indices = buffers.Indices;
        made.LastUsed = _frame;
        entries[key] = made;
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

    private void ReleaseUnused(Dictionary<long, Entry> entries)
    {
        int gone = 0;
        foreach (KeyValuePair<long, Entry> entry in entries)
        {
            if (entry.Value.LastUsed == _frame)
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
            long key = _gone[index];
            entries[key].Structure.Dispose();
            entries.Remove(key);
        }
    }

    /// <summary>A part's structure, the positions and indices it was built from, and the frame that last used it.</summary>
    private sealed class Entry
    {
        public GpuAccelerationStructure Structure = null!;
        public GpuBuffer? Positions;
        public GpuBuffer? Indices;
        public int LastUsed;
    }
}
