using System;
using System.Numerics;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Textures;

namespace Straylight.Extensions.Foliage.Growing;

/// <summary>A mesh while it is written: vertices, triangles, parts and which parts each level of detail draws. Used again for the next.</summary>
internal sealed class PlantMesh
{
    /// <summary>A part's place among a plant's materials, which every level repeats.</summary>
    public const int Bark = 0;
    public const int Leaf = 1;
    public const int Blossom = 2;

    private Vector3[] _positions = new Vector3[1024];
    private VertexAttributes[] _attributes = new VertexAttributes[1024];
    private VertexSway[] _sway = new VertexSway[1024];
    private uint[] _indices = new uint[4096];
    private readonly MeshPart[] _parts = new MeshPart[16];
    private readonly int[] _looks = new int[16];
    private readonly int[] _levelParts = new int[16];
    private readonly int[] _levelStarts = new int[9];
    private int _vertexCount;
    private int _indexCount;
    private int _partCount;
    private int _levelCount;

    public int VertexCount
    {
        get
        {
            return _vertexCount;
        }
    }

    public int PartCount
    {
        get
        {
            return _partCount;
        }
    }

    public int LevelCount
    {
        get
        {
            return _levelCount;
        }
    }

    public ReadOnlySpan<Vector3> Positions
    {
        get
        {
            return new ReadOnlySpan<Vector3>(_positions, 0, _vertexCount);
        }
    }

    public ReadOnlySpan<VertexAttributes> Attributes
    {
        get
        {
            return new ReadOnlySpan<VertexAttributes>(_attributes, 0, _vertexCount);
        }
    }

    public ReadOnlySpan<VertexSway> Sway
    {
        get
        {
            return new ReadOnlySpan<VertexSway>(_sway, 0, _vertexCount);
        }
    }

    public ReadOnlySpan<uint> Indices
    {
        get
        {
            return new ReadOnlySpan<uint>(_indices, 0, _indexCount);
        }
    }

    /// <summary>What each part is made of: bark, leaf or blossom.</summary>
    public ReadOnlySpan<int> Looks
    {
        get
        {
            return new ReadOnlySpan<int>(_looks, 0, _partCount);
        }
    }

    public void Clear()
    {
        _vertexCount = 0;
        _indexCount = 0;
        _partCount = 0;
        _levelCount = 0;
        _levelStarts[0] = 0;
    }

    /// <summary>Triangles of a level, whose parts are drawn while it is picked.</summary>
    public int CountTriangles(int level)
    {
        int indices = 0;
        for (int i = _levelStarts[level]; i < _levelStarts[level + 1]; i++)
        {
            indices += _parts[_levelParts[i]].IndexCount;
        }

        return indices / 3;
    }

    /// <summary>Ends the level begun: what follows is the next.</summary>
    public void EndLevel()
    {
        _levelCount++;
        _levelStarts[_levelCount] = _partCount;
    }

    /// <summary>Makes a part of the triangles added since the last; none when there are none.</summary>
    public void EndPart(int look, Vector3 color, TextureHandle texture)
    {
        int firstIndex = 0;
        int firstVertex = 0;
        if (_partCount > 0)
        {
            MeshPart last = _parts[_partCount - 1];
            firstIndex = last.FirstIndex + last.IndexCount;
            firstVertex = last.FirstVertex + last.VertexCount;
        }

        if (_indexCount == firstIndex)
        {
            return;
        }

        MeshPart part = new MeshPart(firstIndex, _indexCount - firstIndex, firstVertex, _vertexCount - firstVertex);
        part.BaseColor = new Vector4(color, 1);
        part.Texture = texture;
        _parts[_partCount] = part;
        _looks[_partCount] = look;
        _levelParts[_partCount] = _partCount;
        _partCount++;
    }

    public int AddVertex(Vector3 position, Vector3 normal, Vector2 uv, VertexSway sway)
    {
        if (_vertexCount == _positions.Length)
        {
            int capacity = _vertexCount * 2;
            Array.Resize(ref _positions, capacity);
            Array.Resize(ref _attributes, capacity);
            Array.Resize(ref _sway, capacity);
        }

        int vertex = _vertexCount;
        _positions[vertex] = position;
        _attributes[vertex] = new VertexAttributes(normal, uv);
        _sway[vertex] = sway;
        _vertexCount++;
        return vertex;
    }

    /// <summary>A triangle, its corners clockwise from the front.</summary>
    public void AddTriangle(int a, int b, int c)
    {
        if (_indexCount + 3 > _indices.Length)
        {
            Array.Resize(ref _indices, _indices.Length * 2);
        }

        _indices[_indexCount] = (uint)a;
        _indices[_indexCount + 1] = (uint)b;
        _indices[_indexCount + 2] = (uint)c;
        _indexCount += 3;
    }

    public Mesh Upload(MeshTable meshes, string name)
    {
        MeshData data = new MeshData();
        data.Positions = Positions;
        data.Attributes = Attributes;
        data.Sway = Sway;
        data.Indices = Indices;
        data.Parts = new ReadOnlySpan<MeshPart>(_parts, 0, _partCount);
        data.LevelParts = new ReadOnlySpan<int>(_levelParts, 0, _partCount);
        data.LevelStarts = new ReadOnlySpan<int>(_levelStarts, 0, _levelCount + 1);
        return meshes.Add(name, in data);
    }
}
