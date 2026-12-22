using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;

using Microsoft.Extensions.Logging;

using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Resources;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Services.Common;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Memory;
using Straylight.Engine.Services.Resources;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Managers.Graphics.Meshes;

/// <summary>
/// The meshes on the GPU, once per device, each a row reached by a <see cref="MeshHandle"/>: its positions, the rest of its
/// vertices and its indices in three buffers, its parts as runs of the indices, its levels of detail, its skins and the ball and
/// box around it. The table is only pushed to: model files come in through the Resource Manager (<c>Resources.Load&lt;Mesh&gt;</c>),
/// which hands them to the table's loader, read the first time and again into the same row when the content build writes them
/// anew; a mesh somebody made is handed over whole and replaced whole. Each row's <see cref="Mesh"/> carries what the CPU needs.
/// The renderer reads the rows; loading happens on the main thread, as it uploads.
/// </summary>
public sealed class MeshTable : IDisposable
{
    /// <summary>The rows there are; row 0 is none.</summary>
    public const int Capacity = 16384;

    private readonly GraphicsDevice _device;
    private readonly ResourceManager _resources;
    private readonly MemoryManager _memory;
    private readonly TextureTable _textures;
    private readonly LogCategory _log;
    private readonly SlotAllocator _rows = new SlotAllocator(1, Capacity, Handle.ReuseAfter);
    private readonly byte[] _generation = new byte[Capacity];
    private readonly MeshBuffers[] _buffers = new MeshBuffers[Capacity];
    private readonly MeshPart[]?[] _parts = new MeshPart[]?[Capacity];
    private readonly PartSkin[]?[] _skins = new PartSkin[]?[Capacity];
    private readonly int[]?[] _levelParts = new int[]?[Capacity];
    private readonly int[]?[] _levelStarts = new int[]?[Capacity];
    private readonly string[]?[] _morphs = new string[]?[Capacity];
    private readonly Bounds[] _boxes = new Bounds[Capacity];
    private readonly Bounds[]?[] _partBoxes = new Bounds[]?[Capacity];
    private readonly BoundingSphere[] _spheres = new BoundingSphere[Capacity];
    private readonly string?[] _names = new string?[Capacity];
    private readonly bool[] _fromFile = new bool[Capacity];
    private readonly Mesh?[] _objects = new Mesh?[Capacity];
    private readonly Dictionary<string, int> _rowOfName = new Dictionary<string, int>(ResourcePath.Comparer);
    private readonly List<string> _readMorphs = new List<string>();
    private readonly List<ModelFilePart> _readParts = new List<ModelFilePart>();
    private readonly List<string[]> _readNodes = new List<string[]>();
    private readonly List<int> _planParts = new List<int>();
    private readonly List<int> _planStarts = new List<int>();
    private bool _disposed;

    public MeshTable(GraphicsDevice device, ResourceManager resources, MemoryManager memory, TextureTable textures, LogCategory log)
    {
        _device = device;
        _resources = resources;
        _memory = memory;
        _textures = textures;
        _log = log;
        _boxes[0] = Bounds.Empty;
        MeshLoader loader = new MeshLoader(this);
        string[] extensions = new string[] { ModelFile.Extension };
        ResourceType<Mesh> kind = ResourceType.Binary("Model", loader, extensions);
        resources.Register(kind);
        _resources.Changed += OnFileChanged;
    }

    /// <summary>Meshes in the table.</summary>
    public int Count
    {
        get
        {
            return _rows.Used;
        }
    }

    /// <summary>The file the content build bakes a model's source into: <c>Room.glb</c> is read from <c>Room.slmodel</c>.</summary>
    public static string GetBuiltPath(string path)
    {
        string normal = ResourcePath.Normalize(path);
        int dot = normal.LastIndexOf('.');
        int slash = normal.LastIndexOf('/');
        if (dot <= slash)
        {
            return string.Concat(normal, ModelFile.Extension);
        }

        ReadOnlySpan<char> stem = normal.AsSpan(0, dot);
        return string.Concat(stem, ModelFile.Extension);
    }

    /// <summary>A mesh somebody made, such as a greybox, a building or a plant; the table copies it to the GPU. Throws when the data doesn't hold together.</summary>
    public Mesh Add(string name, in MeshData data)
    {
        if (_rowOfName.ContainsKey(name))
        {
            throw new ArgumentException("A mesh named " + name + " is in the table already.", nameof(name));
        }

        string? problem = Check(data);
        if (problem != null)
        {
            throw new ArgumentException(name + ": " + problem, nameof(data));
        }

        int row = TakeRow();
        Store(row, data, ReadOnlySpan<float>.Empty, null, null, name);
        _names[row] = name;
        _fromFile[row] = false;
        _rowOfName.Add(name, row);
        MeshHandle handle = HandleOf(row);
        Mesh mesh = new Mesh(this, handle, name);
        _objects[row] = mesh;
        Describe(row);
        return mesh;
    }

    /// <summary>
    /// New contents behind the same handle, such as an edit; the old buffers are released once the GPU is done with them. A mesh read
    /// from a file changes only with its file.
    /// </summary>
    public void Update(Mesh mesh, in MeshData data)
    {
        int row = GetRow(mesh.Handle);
        if (_fromFile[row])
        {
            throw new ArgumentException(mesh.Name + " was read from a file and changes with it.", nameof(mesh));
        }

        string? problem = Check(data);
        if (problem != null)
        {
            throw new ArgumentException(_names[row] + ": " + problem, nameof(data));
        }

        Store(row, data, ReadOnlySpan<float>.Empty, null, null, _names[row]!);
        Describe(row);
    }

    internal bool TryFind(string name, out MeshHandle mesh)
    {
        int row;
        if (_rowOfName.TryGetValue(name, out row))
        {
            mesh = HandleOf(row);
            return true;
        }

        mesh = MeshHandle.None;
        return false;
    }

    /// <summary>
    /// The loader's work: a model file read into a new row, or again into its row when it changed, so every handle to it draws the
    /// new one (a broken file then keeps the last). Throws a <see cref="ResourceException"/> for a new file that can't be read.
    /// </summary>
    internal Mesh LoadFile(Stream file, string path)
    {
        _device.MainThread.Assert();
        if (_disposed)
        {
            throw new ResourceException(path, path + ": the graphics manager is gone.", null);
        }

        NativeBuffer<byte> bytes = _resources.ReadNative(file, path, MemoryTagType.Meshes);
        try
        {
            ReadOnlySpan<byte> read = bytes.AsSpan();
            string? problem;
            int row;
            if (_rowOfName.TryGetValue(path, out row))
            {
                Mesh? kept = _objects[row];
                if (!_fromFile[row] || kept == null)
                {
                    throw new ResourceException(path, path + ": a mesh made in code has that name already.", null);
                }

                bool changed;
                try
                {
                    changed = Read(row, path, read, out problem);
                }
                catch (ResourceException exception)
                {
                    changed = false;
                    problem = exception.Message;
                }
                catch (Exception exception) when (exception is not OutOfMemoryException)
                {
                    changed = false;
                    problem = path + ": " + exception.Message;
                }

                if (!changed)
                {
                    if (_log.IsOn(LogLevel.Warning))
                    {
                        _log.Write(LogLevel.Warning, problem! + " The mesh keeps its last contents.");
                    }

                    return kept;
                }

                Describe(row);
                return kept;
            }

            row = TakeRow();
            bool whole = false;
            try
            {
                whole = Read(row, path, read, out problem);
            }
            finally
            {
                if (!whole)
                {
                    _rows.Free(row);
                }
            }

            if (!whole)
            {
                throw new ResourceException(path, problem!, null);
            }

            _names[row] = path;
            _fromFile[row] = true;
            _rowOfName.Add(path, row);
            MeshHandle handle = HandleOf(row);
            Mesh mesh = new Mesh(this, handle, path);
            _objects[row] = mesh;
            Describe(row);
            return mesh;
        }
        finally
        {
            _memory.Free(ref bytes);
        }
    }

    /// <summary>Takes a disposed mesh out of the table and releases its buffers; its handle names nothing from now, and the Resource Manager forgets its file.</summary>
    internal void Release(Mesh mesh)
    {
        int row = mesh.Handle.Value.Index;
        if (_disposed || mesh.Handle.IsNone || _generation[row] != mesh.Handle.Value.Generation || _objects[row] != mesh)
        {
            return;
        }

        bool fromFile = _fromFile[row];
        ReleaseRow(row);
        if (fromFile)
        {
            _resources.Forget(mesh.Name, mesh);
        }
    }

    /// <summary>The ball around the mesh in its own space, grown by as far as its morphs can move it; none for none.</summary>
    internal BoundingSphere GetBounds(MeshHandle mesh)
    {
        int row = GetRowOrNone(mesh);
        return _spheres[row];
    }

    /// <summary>The box around the mesh in its own space, grown by as far as its morphs can move it; empty for none.</summary>
    internal Bounds GetBox(MeshHandle mesh)
    {
        int row = GetRowOrNone(mesh);
        return _boxes[row];
    }

    /// <summary>The mesh's buffers; empty ones for none or a released mesh.</summary>
    internal ref readonly MeshBuffers GetBuffers(MeshHandle mesh)
    {
        int row = GetRowOrNone(mesh);
        return ref _buffers[row];
    }

    /// <summary>The mesh's parts; none for none or a released mesh.</summary>
    internal ReadOnlySpan<MeshPart> GetParts(MeshHandle mesh)
    {
        int row = GetRowOrNone(mesh);
        return _parts[row];
    }

    /// <summary>The box around each part's vertices in the mesh's own space, by the part's number.</summary>
    internal ReadOnlySpan<Bounds> GetPartBoxes(MeshHandle mesh)
    {
        int row = GetRowOrNone(mesh);
        return _partBoxes[row];
    }

    /// <summary>The joints and weights of each part, by the part's number; none for a mesh without skins.</summary>
    internal ReadOnlySpan<PartSkin> GetSkins(MeshHandle mesh)
    {
        int row = GetRowOrNone(mesh);
        return _skins[row];
    }

    /// <summary>The names of the model's morphs, which its skins' moves number and a pose weighs in the same order.</summary>
    internal ReadOnlySpan<string> GetMorphs(MeshHandle mesh)
    {
        int row = GetRowOrNone(mesh);
        return _morphs[row];
    }

    /// <summary>The mesh's levels of detail; 1 for a mesh without, 0 for none.</summary>
    internal int GetLevelCount(MeshHandle mesh)
    {
        int row = GetRowOrNone(mesh);
        int[]? starts = _levelStarts[row];
        if (starts == null)
        {
            return 0;
        }

        return starts.Length - 1;
    }

    /// <summary>The parts a level draws, by number.</summary>
    internal ReadOnlySpan<int> GetLevelParts(MeshHandle mesh, int level)
    {
        int row = GetRowOrNone(mesh);
        int[]? starts = _levelStarts[row];
        if (starts == null)
        {
            return ReadOnlySpan<int>.Empty;
        }

        int start = starts[level];
        int end = starts[level + 1];
        return new ReadOnlySpan<int>(_levelParts[row], start, end - start);
    }

    internal string? GetName(MeshHandle mesh)
    {
        int row = GetRowOrNone(mesh);
        return _names[row];
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _resources.Changed -= OnFileChanged;
        for (int row = 1; row < Capacity; row++)
        {
            ReleaseBuffers(row);
            Mesh? mesh = _objects[row];
            if (mesh != null)
            {
                mesh.MarkDisposed();
                _objects[row] = null;
            }
        }

        _rowOfName.Clear();
    }

    // Whether the streams, the parts and the levels hold together, so nothing a shader reads lies outside its buffer.
    private static string? Check(in MeshData data)
    {
        int vertexCount = data.Positions.Length;
        if (data.Attributes.Length != vertexCount)
        {
            return "it has " + vertexCount + " positions but " + data.Attributes.Length + " vertices' attributes.";
        }

        ReadOnlySpan<uint> indices = data.Indices;
        for (int index = 0; index < data.Parts.Length; index++)
        {
            MeshPart part = data.Parts[index];
            if (part.FirstIndex < 0 || part.IndexCount < 0 || part.IndexCount % 3 != 0 || part.FirstIndex > indices.Length - part.IndexCount)
            {
                return "part " + index + "'s indices are no whole triangles inside the mesh's.";
            }

            if (part.FirstVertex < 0 || part.VertexCount < 0 || part.FirstVertex > vertexCount - part.VertexCount)
            {
                return "part " + index + "'s vertices lie outside the mesh's.";
            }

            uint first = (uint)part.FirstVertex;
            uint end = (uint)(part.FirstVertex + part.VertexCount);
            ReadOnlySpan<uint> run = indices.Slice(part.FirstIndex, part.IndexCount);
            for (int corner = 0; corner < run.Length; corner++)
            {
                uint vertex = run[corner];
                if (vertex < first || vertex >= end)
                {
                    return "part " + index + " names vertex " + vertex + ", outside its own.";
                }
            }
        }

        if (data.LevelStarts.Length == 0)
        {
            if (data.LevelParts.Length != 0)
            {
                return "it names parts for levels of detail without saying where the levels start.";
            }

            return null;
        }

        if (data.LevelStarts.Length < 2 || data.LevelStarts[0] != 0 || data.LevelStarts[data.LevelStarts.Length - 1] != data.LevelParts.Length)
        {
            return "its levels of detail don't start at 0 and end with the parts they name.";
        }

        for (int level = 1; level < data.LevelStarts.Length; level++)
        {
            if (data.LevelStarts[level] < data.LevelStarts[level - 1])
            {
                return "its levels of detail start out of order.";
            }
        }

        for (int index = 0; index < data.LevelParts.Length; index++)
        {
            int part = data.LevelParts[index];
            if (part < 0 || part >= data.Parts.Length)
            {
                return "a level of detail names part " + part + ", which it doesn't have.";
            }
        }

        return null;
    }

    // Makes the new buffers first, then lets the old ones go, so a row is never without contents. Tools and tests may copy them back.
    private void Store(int row, in MeshData data, ReadOnlySpan<float> reach, PartSkin[]? skins, string[]? morphs, string name)
    {
        MeshBuffers buffers = MakeBuffers(data, name);
        MeshPart[] parts = data.Parts.ToArray();
        Keep(row, buffers, data, parts, reach, skins, morphs);
    }

    // The mesh's three buffers; when one can't be made, those made before it are let go.
    private MeshBuffers MakeBuffers(in MeshData data, string name)
    {
        MeshBuffers buffers = new MeshBuffers();
        buffers.VertexCount = data.Positions.Length;
        buffers.IndexCount = data.Indices.Length;
        buffers.PositionsIndex = BindlessIndex.None;
        buffers.AttributesIndex = BindlessIndex.None;
        buffers.IndicesIndex = BindlessIndex.None;
        bool made = false;
        try
        {
            if (data.Positions.Length > 0)
            {
                ReadOnlySpan<byte> positions = MemoryMarshal.AsBytes(data.Positions);
                BufferDescription positionsDescription = new BufferDescription(positions.Length, BufferUsage.ShaderRead | BufferUsage.AccelerationStructureInput | BufferUsage.CopySource);
                positionsDescription.Name = name + " positions";
                buffers.Positions = _device.CreateBuffer(positionsDescription, positions);
                buffers.PositionsIndex = buffers.Positions.BindlessIndex;
                ReadOnlySpan<byte> attributes = MemoryMarshal.AsBytes(data.Attributes);
                BufferDescription attributesDescription = new BufferDescription(attributes.Length, BufferUsage.ShaderRead | BufferUsage.CopySource);
                attributesDescription.Name = name + " attributes";
                buffers.Attributes = _device.CreateBuffer(attributesDescription, attributes);
                buffers.AttributesIndex = buffers.Attributes.BindlessIndex;
            }

            if (data.Indices.Length > 0)
            {
                ReadOnlySpan<byte> indices = MemoryMarshal.AsBytes(data.Indices);
                BufferDescription indicesDescription = new BufferDescription(indices.Length, BufferUsage.Index | BufferUsage.ShaderRead | BufferUsage.AccelerationStructureInput | BufferUsage.CopySource);
                indicesDescription.Name = name + " indices";
                buffers.Indices = _device.CreateBuffer(indicesDescription, indices);
                buffers.IndicesIndex = buffers.Indices.BindlessIndex;
            }

            made = true;
        }
        finally
        {
            if (!made)
            {
                DisposeBuffers(buffers);
            }
        }

        return buffers;
    }

    // The row takes its new contents and lets the old buffers go; nothing here can fail.
    private void Keep(int row, in MeshBuffers buffers, in MeshData data, MeshPart[] parts, ReadOnlySpan<float> reach, PartSkin[]? skins, string[]? morphs)
    {
        ReleaseBuffers(row);
        _buffers[row] = buffers;
        _parts[row] = parts;
        _skins[row] = skins;
        _morphs[row] = morphs;
        if (data.LevelStarts.Length == 0)
        {
            int[] whole = new int[parts.Length];
            for (int part = 0; part < whole.Length; part++)
            {
                whole[part] = part;
            }

            _levelParts[row] = whole;
            _levelStarts[row] = new int[] { 0, whole.Length };
        }
        else
        {
            _levelParts[row] = data.LevelParts.ToArray();
            _levelStarts[row] = data.LevelStarts.ToArray();
        }

        Enclose(row, data.Positions, reach);
        EncloseParts(row, data.Positions, parts, reach);
    }

    private static void DisposeBuffers(in MeshBuffers buffers)
    {
        if (buffers.Positions != null)
        {
            buffers.Positions.Dispose();
        }

        if (buffers.Attributes != null)
        {
            buffers.Attributes.Dispose();
        }

        if (buffers.Indices != null)
        {
            buffers.Indices.Dispose();
        }
    }

    // Each part's box around its run of vertices, grown by their reach, for what tones or culls a part on its own.
    private void EncloseParts(int row, ReadOnlySpan<Vector3> positions, ReadOnlySpan<MeshPart> parts, ReadOnlySpan<float> reach)
    {
        Bounds[] boxes = new Bounds[parts.Length];
        bool reaches = reach.Length == positions.Length;
        for (int part = 0; part < parts.Length; part++)
        {
            Vector3 min = new Vector3(float.MaxValue);
            Vector3 max = new Vector3(float.MinValue);
            int first = Math.Max(parts[part].FirstVertex, 0);
            int end = Math.Min(first + parts[part].VertexCount, positions.Length);
            for (int vertex = first; vertex < end; vertex++)
            {
                Vector3 grown = Vector3.Zero;
                if (reaches)
                {
                    grown = new Vector3(reach[vertex]);
                }

                min = Vector3.Min(min, positions[vertex] - grown);
                max = Vector3.Max(max, positions[vertex] + grown);
            }

            boxes[part] = new Bounds(min, max);
        }

        _partBoxes[row] = boxes;
    }

    // The box around the vertices, each grown by its reach, and the ball from the box's centre through the farthest of them.
    private void Enclose(int row, ReadOnlySpan<Vector3> positions, ReadOnlySpan<float> reach)
    {
        Vector3 min = new Vector3(float.MaxValue);
        Vector3 max = new Vector3(float.MinValue);
        bool reaches = reach.Length == positions.Length;
        for (int vertex = 0; vertex < positions.Length; vertex++)
        {
            Vector3 position = positions[vertex];
            Vector3 grown = Vector3.Zero;
            if (reaches)
            {
                grown = new Vector3(reach[vertex]);
            }

            min = Vector3.Min(min, position - grown);
            max = Vector3.Max(max, position + grown);
        }

        Bounds box = new Bounds(min, max);
        _boxes[row] = box;
        if (box.IsEmpty)
        {
            _spheres[row] = new BoundingSphere();
            return;
        }

        Vector3 center = box.Center;
        float farthest = 0;
        for (int vertex = 0; vertex < positions.Length; vertex++)
        {
            float distance = Vector3.DistanceSquared(positions[vertex], center);
            if (reaches)
            {
                float length = MathF.Sqrt(distance) + reach[vertex];
                distance = length * length;
            }

            farthest = MathF.Max(farthest, distance);
        }

        _spheres[row] = new BoundingSphere(center, MathF.Sqrt(farthest));
    }

    private bool Read(int row, string built, ReadOnlySpan<byte> bytes, out string? problem)
    {
        if (!ModelFile.TryRead(bytes, _readMorphs, _readParts, out problem))
        {
            problem = built + ": " + problem + ".";
            return false;
        }

        problem = CheckIndices(bytes);
        if (problem != null)
        {
            problem = built + ": " + problem;
            return false;
        }

        Unpack(row, built, bytes);
        return true;
    }

    // What the CPU keeps of the row on its mesh: the bounds, the counts and the morphs' names.
    private void Describe(int row)
    {
        Mesh mesh = _objects[row]!;
        int jointCount = 0;
        PartSkin[]? skins = _skins[row];
        if (skins != null)
        {
            for (int index = 0; index < skins.Length; index++)
            {
                jointCount = Math.Max(jointCount, skins[index].JointCount);
            }
        }

        string[]? morphs = _morphs[row];
        if (morphs == null)
        {
            morphs = Array.Empty<string>();
        }

        int[] starts = _levelStarts[row]!;
        int partCount = _parts[row]!.Length;
        mesh.Describe(_boxes[row], _spheres[row], partCount, starts.Length - 1, jointCount, morphs);
    }

    private string? CheckIndices(ReadOnlySpan<byte> file)
    {
        long vertexTotal = 0;
        long indexTotal = 0;
        for (int index = 0; index < _readParts.Count; index++)
        {
            ModelFilePart part = _readParts[index];
            ReadOnlySpan<byte> bytes = file.Slice(part.IndicesAt, part.IndexCount * sizeof(uint));
            ReadOnlySpan<uint> indices = MemoryMarshal.Cast<byte, uint>(bytes);
            uint count = (uint)part.VertexCount;
            for (int corner = 0; corner < indices.Length; corner++)
            {
                if (indices[corner] >= count)
                {
                    return "part " + index + " names vertex " + indices[corner] + " of its " + count + ".";
                }
            }

            vertexTotal += part.VertexCount;
            indexTotal += part.IndexCount;
        }

        if (vertexTotal > int.MaxValue / ModelFile.VertexSize || indexTotal > int.MaxValue / sizeof(uint))
        {
            return "it has more vertices than one mesh holds.";
        }

        return null;
    }

    // Splits the file's 32-byte vertices into the two streams, makes each part's indices name the mesh's whole streams, and
    // makes the parts' paintings and skins. Everything new is made first; only then are the row's old paintings let go and the
    // new contents kept, so a read that fails half way lets go of what it made and leaves the row as it was.
    private void Unpack(int row, string built, ReadOnlySpan<byte> file)
    {
        int vertexCount = 0;
        int indexCount = 0;
        bool morphed = false;
        for (int index = 0; index < _readParts.Count; index++)
        {
            vertexCount += _readParts[index].VertexCount;
            indexCount += _readParts[index].IndexCount;
            morphed |= _readParts[index].Morphed;
        }

        NativeBuffer<Vector3> positions = _memory.AllocateUncleared<Vector3>(vertexCount, MemoryTagType.Meshes);
        NativeBuffer<VertexAttributes> attributes = _memory.AllocateUncleared<VertexAttributes>(vertexCount, MemoryTagType.Meshes);
        NativeBuffer<uint> indices = _memory.AllocateUncleared<uint>(indexCount, MemoryTagType.Meshes);
        NativeBuffer<float> reach = new NativeBuffer<float>();
        if (morphed)
        {
            reach = _memory.Allocate<float>(vertexCount, MemoryTagType.Meshes);
        }

        MeshPart[] parts = new MeshPart[_readParts.Count];
        GpuTexture?[] paintings = new GpuTexture?[_readParts.Count];
        PartSkin[]? skins = null;
        MeshBuffers buffers = new MeshBuffers();
        bool kept = false;
        try
        {
            int firstVertex = 0;
            int firstIndex = 0;
            Span<Vector3> positionSpan = positions.AsSpan();
            Span<VertexAttributes> attributeSpan = attributes.AsSpan();
            Span<uint> indexSpan = indices.AsSpan();
            Span<float> reachSpan = reach.AsSpan();
            _readNodes.Clear();
            for (int index = 0; index < _readParts.Count; index++)
            {
                ModelFilePart read = _readParts[index];
                Span<Vector3> partPositions = positionSpan.Slice(firstVertex, read.VertexCount);
                Span<VertexAttributes> partAttributes = attributeSpan.Slice(firstVertex, read.VertexCount);
                SplitVertices(file, read, partPositions, partAttributes);
                ReadOnlySpan<byte> indexBytes = file.Slice(read.IndicesAt, read.IndexCount * sizeof(uint));
                ReadOnlySpan<uint> partIndices = MemoryMarshal.Cast<byte, uint>(indexBytes);
                Span<uint> placed = indexSpan.Slice(firstIndex, read.IndexCount);
                for (int corner = 0; corner < partIndices.Length; corner++)
                {
                    placed[corner] = partIndices[corner] + (uint)firstVertex;
                }

                MeshPart part = new MeshPart(firstIndex, read.IndexCount, firstVertex, read.VertexCount);
                part.BaseColor = read.BaseColor;
                if (read.TextureLength > 0)
                {
                    CheckPaintingName(row, built, index);
                    paintings[index] = MakePainting(file, read, built, index);
                }

                if (read.Morphed)
                {
                    Span<float> partReach = reachSpan.Slice(firstVertex, read.VertexCount);
                    MeasureReach(file, read, partReach);
                }

                if (read.Skinned)
                {
                    if (skins == null)
                    {
                        skins = new PartSkin[_readParts.Count];
                    }

                    skins[index] = MakeSkin(file, read, built, index);
                }

                parts[index] = part;
                _readNodes.Add(read.Nodes);
                firstVertex += read.VertexCount;
                firstIndex += read.IndexCount;
            }

            MeshLevels.Plan(_readNodes, _planParts, _planStarts);
            int[] levelParts = _planParts.ToArray();
            int[] levelStarts = _planStarts.ToArray();
            string[] morphs = _readMorphs.ToArray();
            MeshData data = new MeshData();
            data.Positions = positionSpan;
            data.Attributes = attributeSpan;
            data.Indices = indexSpan;
            data.Parts = parts;
            data.LevelParts = levelParts;
            data.LevelStarts = levelStarts;
            buffers = MakeBuffers(data, built);
            if (_fromFile[row])
            {
                ReleaseTextures(row);
            }

            for (int index = 0; index < parts.Length; index++)
            {
                GpuTexture? made = paintings[index];
                if (made == null)
                {
                    continue;
                }

                string name = GetPaintingName(built, index);
                Texture painting = _textures.Add(name, made);
                paintings[index] = null;
                parts[index].Texture = painting.Handle;
            }

            Keep(row, buffers, data, parts, reachSpan, skins, morphs);
            kept = true;
        }
        finally
        {
            if (!kept)
            {
                Discard(paintings, skins, buffers);
            }

            _memory.Free(ref positions);
            _memory.Free(ref attributes);
            _memory.Free(ref indices);
            if (morphed)
            {
                _memory.Free(ref reach);
            }
        }
    }

    // What a read that failed had made on the GPU so far.
    private static void Discard(GpuTexture?[] paintings, PartSkin[]? skins, in MeshBuffers buffers)
    {
        for (int index = 0; index < paintings.Length; index++)
        {
            GpuTexture? painting = paintings[index];
            if (painting != null)
            {
                painting.Dispose();
            }
        }

        if (skins != null)
        {
            for (int index = 0; index < skins.Length; index++)
            {
                GpuBuffer? skin = skins[index].Buffer;
                if (skin != null)
                {
                    skin.Dispose();
                }
            }
        }

        DisposeBuffers(buffers);
    }

    private static string GetPaintingName(string built, int index)
    {
        string number = index.ToString(CultureInfo.InvariantCulture);
        return string.Concat(built, "#", number);
    }

    // A painting's name must be free, or be one this row's old paintings give back as the new ones take the row.
    private void CheckPaintingName(int row, string built, int index)
    {
        string name = GetPaintingName(built, index);
        TextureHandle taken;
        if (!_textures.TryFind(name, out taken))
        {
            return;
        }

        MeshPart[]? old = _parts[row];
        if (_fromFile[row] && old != null)
        {
            for (int part = 0; part < old.Length; part++)
            {
                if (old[part].Texture == taken)
                {
                    return;
                }
            }
        }

        throw new ResourceException(built, built + ": a texture named " + name + ", as its part's painting would be, is in the table already.", null);
    }

    private static void SplitVertices(ReadOnlySpan<byte> file, ModelFilePart part, Span<Vector3> positions, Span<VertexAttributes> attributes)
    {
        ReadOnlySpan<byte> bytes = file.Slice(part.VerticesAt, part.VertexCount * ModelFile.VertexSize);
        ReadOnlySpan<float> numbers = MemoryMarshal.Cast<byte, float>(bytes);
        for (int vertex = 0; vertex < positions.Length; vertex++)
        {
            int at = vertex * 8;
            positions[vertex] = new Vector3(numbers[at], numbers[at + 1], numbers[at + 2]);
            Vector3 normal = new Vector3(numbers[at + 3], numbers[at + 4], numbers[at + 5]);
            Vector2 uv = new Vector2(numbers[at + 6], numbers[at + 7]);
            attributes[vertex] = new VertexAttributes(normal, uv);
        }
    }

    // How far a vertex's morphs together can move it: the lengths of its moves, added up.
    private static void MeasureReach(ReadOnlySpan<byte> file, ModelFilePart part, Span<float> reach)
    {
        ReadOnlySpan<byte> startBytes = file.Slice(part.MorphStartsAt, part.MorphStartCount * sizeof(int));
        ReadOnlySpan<int> starts = MemoryMarshal.Cast<byte, int>(startBytes);
        ReadOnlySpan<byte> deltas = file.Slice(part.DeltasAt, part.DeltaCount * ModelFile.DeltaSize);
        for (int vertex = 0; vertex < reach.Length; vertex++)
        {
            int start = Math.Clamp(starts[vertex], 0, part.DeltaCount);
            int end = Math.Clamp(starts[vertex + 1], start, part.DeltaCount);
            float total = 0;
            for (int delta = start; delta < end; delta++)
            {
                ReadOnlySpan<byte> move = deltas.Slice(delta * ModelFile.DeltaSize + 4, 12);
                ReadOnlySpan<float> numbers = MemoryMarshal.Cast<byte, float>(move);
                Vector3 position = new Vector3(numbers[0], numbers[1], numbers[2]);
                total += position.Length();
            }

            reach[vertex] = total;
        }
    }

    private GpuTexture MakePainting(ReadOnlySpan<byte> file, ModelFilePart part, string built, int index)
    {
        ReadOnlySpan<byte> image = file.Slice(part.TextureAt, part.TextureLength);
        TextureDescription description;
        string? problem;
        DdsFile.TryRead(image, out description, out problem);
        description.Name = GetPaintingName(built, index);
        ReadOnlySpan<byte> data = image.Slice(DdsFile.HeaderSize);
        return _device.CreateTexture(description, data);
    }

    // The skin's bytes, a mixed part's blend bytes from the next 4-byte boundary, then the morphs' moves from the next: where the
    // moves start, then the starts, then the moves.
    private PartSkin MakeSkin(ReadOnlySpan<byte> file, ModelFilePart part, string built, int index)
    {
        int blendsOffset = (part.SkinLength + 3) / 4 * 4;
        int blendsLength = (part.BlendsLength + 3) / 4 * 4;
        int morphsOffset = blendsOffset + blendsLength;
        int startsBytes = 0;
        int morphsLength = 0;
        if (part.Morphed)
        {
            startsBytes = part.MorphStartCount * sizeof(int);
            morphsLength = sizeof(uint) + startsBytes + (part.DeltaCount * ModelFile.DeltaSize);
        }

        int size = Math.Max(morphsOffset + morphsLength, 4);
        NativeBuffer<byte> data = _memory.Allocate<byte>(size, MemoryTagType.Meshes);
        try
        {
            Span<byte> bytes = data.AsSpan();
            ReadOnlySpan<byte> skin = file.Slice(part.SkinAt, part.SkinLength);
            skin.CopyTo(bytes);
            if (part.BlendsLength > 0)
            {
                ReadOnlySpan<byte> blends = file.Slice(part.BlendsAt, part.BlendsLength);
                Span<byte> blendsAt = bytes.Slice(blendsOffset);
                blends.CopyTo(blendsAt);
            }

            PartSkin made = new PartSkin();
            made.Influences = part.Influences;
            made.Method = part.Method;
            made.BlendsOffset = (uint)blendsOffset;
            made.MorphsOffset = PartSkin.NoMorphs;
            made.JointCount = CountJoints(skin, part.Influences);
            if (part.Morphed)
            {
                int deltasOffset = morphsOffset + sizeof(uint) + startsBytes;
                made.MorphsOffset = (uint)morphsOffset;
                Span<byte> header = bytes.Slice(morphsOffset);
                BitConverter.TryWriteBytes(header, (uint)deltasOffset);
                ReadOnlySpan<byte> starts = file.Slice(part.MorphStartsAt, startsBytes);
                Span<byte> startsAt = bytes.Slice(morphsOffset + sizeof(uint));
                starts.CopyTo(startsAt);
                ReadOnlySpan<byte> deltas = file.Slice(part.DeltasAt, part.DeltaCount * ModelFile.DeltaSize);
                Span<byte> deltasAt = bytes.Slice(deltasOffset);
                deltas.CopyTo(deltasAt);
                made.MorphCount = CountMorphs(deltas);
            }

            BufferDescription description = new BufferDescription(size, BufferUsage.ShaderRead | BufferUsage.CopySource);
            string number = index.ToString(CultureInfo.InvariantCulture);
            description.Name = string.Concat(built, " skin ", number);
            made.Buffer = _device.CreateBuffer(description, bytes);
            return made;
        }
        finally
        {
            _memory.Free(ref data);
        }
    }

    // The highest joint a vertex names, plus one: per vertex the joints as 16-bit numbers, then their weights.
    private static int CountJoints(ReadOnlySpan<byte> skin, int influences)
    {
        int stride = influences * 3;
        int count = 0;
        for (int vertex = 0; vertex + stride <= skin.Length; vertex += stride)
        {
            for (int slot = 0; slot < influences; slot++)
            {
                int joint = skin[vertex + (slot * 2)] | (skin[vertex + (slot * 2) + 1] << 8);
                count = Math.Max(count, joint + 1);
            }
        }

        return count;
    }

    private static int CountMorphs(ReadOnlySpan<byte> deltas)
    {
        int count = 0;
        for (int at = 0; at + ModelFile.DeltaSize <= deltas.Length; at += ModelFile.DeltaSize)
        {
            ReadOnlySpan<byte> number = deltas.Slice(at, 4);
            int morph = BitConverter.ToInt32(number);
            count = Math.Max(count, morph + 1);
        }

        return count;
    }

    private void ReleaseRow(int row)
    {
        string? name = _names[row];
        if (name != null)
        {
            _rowOfName.Remove(name);
        }

        if (_fromFile[row])
        {
            ReleaseTextures(row);
        }

        ReleaseBuffers(row);
        _buffers[row] = new MeshBuffers();
        _parts[row] = null;
        _partBoxes[row] = null;
        _skins[row] = null;
        _levelParts[row] = null;
        _levelStarts[row] = null;
        _morphs[row] = null;
        _boxes[row] = Bounds.Empty;
        _spheres[row] = new BoundingSphere();
        _names[row] = null;
        _fromFile[row] = false;
        _objects[row] = null;
        byte generation = _generation[row];
        generation++;
        if (generation == 0)
        {
            generation = 1;
        }

        _generation[row] = generation;
        _rows.Free(row);
    }

    private void ReleaseTextures(int row)
    {
        MeshPart[]? parts = _parts[row];
        if (parts == null)
        {
            return;
        }

        for (int index = 0; index < parts.Length; index++)
        {
            TextureHandle texture = parts[index].Texture;
            if (!texture.IsNone && _textures.Get(texture) != null)
            {
                _textures.Release(texture);
            }

            parts[index].Texture = TextureHandle.None;
        }
    }

    private void ReleaseBuffers(int row)
    {
        MeshBuffers buffers = _buffers[row];
        if (buffers.Positions != null)
        {
            buffers.Positions.Dispose();
        }

        if (buffers.Attributes != null)
        {
            buffers.Attributes.Dispose();
        }

        if (buffers.Indices != null)
        {
            buffers.Indices.Dispose();
        }

        _buffers[row] = new MeshBuffers();
        PartSkin[]? skins = _skins[row];
        if (skins == null)
        {
            return;
        }

        for (int index = 0; index < skins.Length; index++)
        {
            GpuBuffer? buffer = skins[index].Buffer;
            if (buffer != null)
            {
                buffer.Dispose();
            }
        }

        _skins[row] = null;
    }

    private int TakeRow()
    {
        int row = _rows.Allocate();
        if (_generation[row] == 0)
        {
            _generation[row] = 1;
        }

        return row;
    }

    private MeshHandle HandleOf(int row)
    {
        Handle handle = new Handle(row, _generation[row]);
        return new MeshHandle(handle);
    }

    private int GetRow(MeshHandle mesh)
    {
        int row = mesh.Value.Index;
        if (mesh.IsNone || _generation[row] != mesh.Value.Generation || _parts[row] == null)
        {
            throw new ArgumentException("The handle names no mesh in the table.", nameof(mesh));
        }

        return row;
    }

    // Row 0 is never given out, so it reads as an empty mesh.
    private int GetRowOrNone(MeshHandle mesh)
    {
        int row = mesh.Value.Index;
        if (mesh.IsNone || _generation[row] != mesh.Value.Generation || _parts[row] == null)
        {
            return 0;
        }

        return row;
    }

    // A model the content build wrote anew is read again into its row through the Resource Manager, which keeps the same mesh for
    // it; a broken one keeps the last (the loader tells of it).
    private void OnFileChanged(string path)
    {
        int row;
        if (!_rowOfName.TryGetValue(path, out row) || !_fromFile[row])
        {
            return;
        }

        Mesh? mesh;
        string? problem;
        if (!_resources.TryLoad<Mesh>(path, out mesh, out problem) && _log.IsOn(LogLevel.Warning))
        {
            _log.Write(LogLevel.Warning, problem! + " The mesh keeps its last contents.");
        }
    }
}
