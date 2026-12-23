using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Graphics.Meshes;

namespace Straylight.Framework.Graphics.Solids;

/// <summary>
/// Many solids as one mesh, a run of triangles a material: what a vehicle's part, a prop and its pieces are drawn with. Faces that
/// meet at a gentle angle are shaded as one round one. Kept and filled again, so only the largest mesh costs memory.
/// </summary>
public sealed class SolidMerge
{
    // Faces that turn less than this against each other, 40 degrees, are shaded as one round one.
    private const float RoundCosine = 0.766f;

    private readonly SolidTriangles _triangles = new SolidTriangles();
    private readonly List<MeshPart> _runs = new List<MeshPart>();
    private Vector3[] _positions = new Vector3[256];
    private VertexAttributes[] _attributes = new VertexAttributes[256];
    private uint[] _indices = new uint[512];
    private Vector3[] _flat = new Vector3[256];
    private int _vertexCount;
    private int _indexCount;
    private int _firstVertex;
    private int _firstIndex;

    public void Clear()
    {
        _runs.Clear();
        _vertexCount = 0;
        _indexCount = 0;
        _firstVertex = 0;
        _firstIndex = 0;
    }

    /// <summary>What was appended since the last run is drawn with one material.</summary>
    public void EndRun()
    {
        _runs.Add(new MeshPart(_firstIndex, _indexCount - _firstIndex, _firstVertex, _vertexCount - _firstVertex));
        _firstVertex = _vertexCount;
        _firstIndex = _indexCount;
    }

    public void Append(Solid solid)
    {
        _triangles.Write(solid);
        int count = _triangles.VertexCount;
        int first = _vertexCount;
        if (first + count > _positions.Length)
        {
            int size = Math.Max(first + count, _positions.Length * 2);
            Array.Resize(ref _positions, size);
            Array.Resize(ref _attributes, size);
        }

        if (_indexCount + _triangles.IndexCount > _indices.Length)
        {
            int size = Math.Max(_indexCount + _triangles.IndexCount, _indices.Length * 2);
            Array.Resize(ref _indices, size);
        }

        Array.Copy(_triangles.Positions, 0, _positions, first, count);
        Array.Copy(_triangles.Attributes, 0, _attributes, first, count);
        for (int i = 0; i < _triangles.IndexCount; i++)
        {
            _indices[_indexCount + i] = _triangles.Indices[i] + (uint)first;
        }

        Round(first, count);
        _vertexCount += count;
        _indexCount += _triangles.IndexCount;
    }

    /// <summary>The mesh of the runs ended, which holds until something is cleared or appended.</summary>
    public MeshData ToMeshData()
    {
        MeshData data = new MeshData();
        data.Positions = new ReadOnlySpan<Vector3>(_positions, 0, _vertexCount);
        data.Attributes = new ReadOnlySpan<VertexAttributes>(_attributes, 0, _vertexCount);
        data.Indices = new ReadOnlySpan<uint>(_indices, 0, _indexCount);
        data.Parts = _runs.ToArray();
        return data;
    }

    // A vertex takes the middle of the normals of the faces that meet at its place without an edge between them. A solid's faces
    // come out with vertices of their own, so each is one face's.
    private void Round(int first, int count)
    {
        if (_flat.Length < count)
        {
            _flat = new Vector3[count * 2];
        }

        for (int i = 0; i < count; i++)
        {
            _flat[i] = _attributes[first + i].Normal;
        }

        for (int i = 0; i < count; i++)
        {
            Vector3 position = _positions[first + i];
            Vector3 normal = _flat[i];
            Vector3 sum = Vector3.Zero;
            for (int other = 0; other < count; other++)
            {
                if (_positions[first + other] == position && Vector3.Dot(normal, _flat[other]) > RoundCosine)
                {
                    sum += _flat[other];
                }
            }

            _attributes[first + i].Normal = Vector3.Normalize(sum);
        }
    }
}
