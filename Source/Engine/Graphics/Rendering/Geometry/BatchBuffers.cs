using System;
using System.Numerics;
using System.Runtime.InteropServices;

using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Rendering.Geometry;

/// <summary>
/// One batch's buffers on the GPU: its copies in an upload buffer for each frame in flight, rewritten whenever that frame's copy is
/// older than the batch's version, so a brush can rewrite a chunk every frame without touching frames the GPU still draws; the list
/// of copies the view's cull keeps; and each part's indirect arguments, made again when the mesh changes. Keeps the box round the
/// copies, worked out again when they change.
/// </summary>
internal sealed class BatchBuffers : IDisposable
{
    private const int CountSize = 4;
    private const int ArgumentsSize = 20;
    private const int ArgumentWords = 5;

    private readonly GraphicsDevice _device;
    private readonly GpuBuffer?[] _copies;
    private readonly uint[] _versions;
    private readonly bool[] _written;
    private uint _argumentsVersion;
    private uint _boundsVersion;
    private int _boundsCount = -1;
    private BoundingSphere _boundsSphere;
    private uint[] _words = Array.Empty<uint>();

    public BatchBuffers(GraphicsDevice device, int framesInFlight)
    {
        _device = device;
        _copies = new GpuBuffer?[framesInFlight];
        _versions = new uint[framesInFlight];
        _written = new bool[framesInFlight];
    }

    /// <summary>The frame the batch was last drawn in, so batches the scene dropped are let go.</summary>
    public int LastFrame;

    /// <summary>The level of detail the batch was last drawn at; -1 before the first.</summary>
    public int Level = -1;

    public GpuBuffer? Visible { get; private set; }

    public GpuBuffer? Arguments { get; private set; }

    public Bounds Box { get; private set; }

    /// <summary>Whether every copy's place and the batch's scales were finite when <see cref="Box"/> was last worked out.</summary>
    public bool IsWhole { get; private set; } = true;

    /// <summary>Where a part's five words of arguments start: after the cull's count, five words a part.</summary>
    public static long ArgumentsOffset(int part)
    {
        return CountSize + ((long)part * ArgumentsSize);
    }

    /// <summary>The box round every copy's sphere, for the mesh's sphere; worked out again when the copies or the sphere change.</summary>
    public Bounds FindBox(InstanceBatches batches, int row, in BoundingSphere sphere)
    {
        uint version = batches.Version[row];
        int count = batches.CopyCount[row];
        if (_boundsCount == count && _boundsVersion == version && _boundsSphere.Center == sphere.Center && _boundsSphere.Radius == sphere.Radius)
        {
            return Box;
        }

        float minScale = batches.MinScale[row];
        float maxScale = batches.MaxScale[row];
        ReadOnlySpan<Instance> copies = batches.GetCopies(row);
        Vector3 min = new Vector3(float.MaxValue);
        Vector3 max = new Vector3(float.MinValue);
        Vector3 odd = Vector3.Zero;
        for (int index = 0; index < copies.Length; index++)
        {
            Instance copy = copies[index];
            Matrix4x4 world = copy.ToMatrix(minScale, maxScale);
            Vector3 center = Vector3.Transform(sphere.Center, world);
            float size = float.Lerp(minScale, maxScale, copy.Scale);
            Vector3 reach = new Vector3(sphere.Radius * size);
            min = Vector3.Min(min, center - reach);
            max = Vector3.Max(max, center + reach);

            // A finite number less itself is 0 and any other is not a number, so the sum stays 0 only while every copy is whole.
            odd += (center - center) + (reach - reach);
        }

        Box = new Bounds(min, max);
        IsWhole = odd == Vector3.Zero;
        _boundsVersion = version;
        _boundsCount = count;
        _boundsSphere = sphere;
        return Box;
    }

    /// <summary>The frame's buffer of copies, holding the batch's latest, and room for the cull and the mesh's arguments.</summary>
    public GpuBuffer Update(InstanceBatches batches, int row, MeshTable meshes, MeshHandle mesh, int slot)
    {
        GpuBuffer copies = EnsureCopies(batches, row, slot);
        EnsureVisible(batches.CopyCount[row]);
        EnsureArguments(meshes, mesh);
        return copies;
    }

    public void Dispose()
    {
        for (int slot = 0; slot < _copies.Length; slot++)
        {
            GpuBuffer? copies = _copies[slot];
            if (copies != null)
            {
                copies.Dispose();
            }

            _copies[slot] = null;
        }

        if (Visible != null)
        {
            Visible.Dispose();
        }

        if (Arguments != null)
        {
            Arguments.Dispose();
        }
    }

    private GpuBuffer EnsureCopies(InstanceBatches batches, int row, int slot)
    {
        int count = batches.CopyCount[row];
        long size = Math.Max(count, 1) * (long)Instance.Size;
        GpuBuffer? copies = _copies[slot];
        if (copies == null || copies.Description.Size < size)
        {
            if (copies != null)
            {
                copies.Dispose();
            }

            long capacity = (long)BitOperations.RoundUpToPowerOf2((ulong)size);
            BufferDescription description = new BufferDescription(capacity, BufferUsage.ShaderRead, MemoryLocation.Upload);
            description.Name = "Instance batch copies";
            copies = _device.CreateBuffer(description);
            _copies[slot] = copies;
            _written[slot] = false;
        }

        uint version = batches.Version[row];
        if (!_written[slot] || _versions[slot] != version)
        {
            ReadOnlySpan<Instance> written = batches.GetCopies(row);
            ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(written);
            copies.Write(bytes);
            _versions[slot] = version;
            _written[slot] = true;
        }

        return copies;
    }

    private void EnsureVisible(int count)
    {
        long size = Math.Max(count, 1) * 4L;
        GpuBuffer? visible = Visible;
        if (visible != null && visible.Description.Size >= size)
        {
            return;
        }

        if (visible != null)
        {
            visible.Dispose();
        }

        long capacity = (long)BitOperations.RoundUpToPowerOf2((ulong)size);
        BufferUsage usage = BufferUsage.ShaderRead | BufferUsage.ShaderWrite;
        BufferDescription description = new BufferDescription(capacity, usage);
        description.Name = "Instance batch visible copies";
        Visible = _device.CreateBuffer(description);
    }

    /// <summary>
    /// Each part's arguments, drawing its run of the mesh's indices and no copies until the cull counts them; made again when the
    /// batch draws another mesh or its mesh has new contents.
    /// </summary>
    private void EnsureArguments(MeshTable meshes, MeshHandle mesh)
    {
        ref readonly MeshPlace place = ref meshes.GetPlace(mesh);
        if (Arguments != null && _argumentsVersion == place.Version)
        {
            return;
        }

        ReadOnlySpan<MeshPart> parts = meshes.GetParts(mesh);
        int wordCount = 1 + (parts.Length * ArgumentWords);
        if (_words.Length < wordCount)
        {
            _words = new uint[wordCount];
        }

        Array.Clear(_words, 0, wordCount);
        for (int part = 0; part < parts.Length; part++)
        {
            int at = 1 + (part * ArgumentWords);
            _words[at] = (uint)parts[part].IndexCount;
            _words[at + 2] = (uint)(place.FirstIndex + parts[part].FirstIndex);
        }

        if (Arguments != null)
        {
            Arguments.Dispose();
        }

        ReadOnlySpan<uint> words = new ReadOnlySpan<uint>(_words, 0, wordCount);
        ReadOnlySpan<byte> data = MemoryMarshal.AsBytes(words);
        BufferUsage usage = BufferUsage.ShaderWrite | BufferUsage.Indirect;
        BufferDescription description = new BufferDescription(data.Length, usage);
        description.Name = "Instance batch arguments";
        Arguments = _device.CreateBuffer(description, data);
        _argumentsVersion = place.Version;
    }
}
