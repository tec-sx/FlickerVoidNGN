using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using Straylight.Engine.Graphics.Meshes;

namespace Straylight.Framework.Graphics.Solids;

/// <summary>
/// A solid's faces as triangles, kept in arrays that grow and are written again for each solid: for drawing, every face with its
/// own corners (so its normal is flat) and texture coordinates in metres from its top left, wound clockwise seen from outside as the
/// Engine draws; for bodies, the solid's own points wound counter-clockwise from outside as physics takes them. A convex face is a
/// fan from its first corner; any other is cut into ears, so a face that bends inward still fills only itself.
/// </summary>
public sealed class SolidTriangles
{
    public Vector3[] Positions = new Vector3[64];
    public VertexAttributes[] Attributes = new VertexAttributes[64];
    public uint[] Indices = new uint[96];
    public int VertexCount;
    public int IndexCount;

    /// <summary>Three a triangle, numbers of the solid's points, counter-clockwise seen from outside.</summary>
    public int[] BodyIndices = new int[96];
    public int BodyIndexCount;

    private readonly MeshPart[] _part = new MeshPart[1];
    private Vector2[] _flat = new Vector2[16];
    private int[] _left = new int[16];

    /// <summary>The solid's triangles in place of what the arrays held, their texture measured from each face's top left.</summary>
    public void Write(Solid solid)
    {
        Write(solid, false, ReadOnlySpan<TextureBend>.Empty);
    }

    /// <summary>The same, the texture measured from the solid's origin when it is <paramref name="shared"/> with solids beside it, and along the round walls its faces belong to.</summary>
    public void Write(Solid solid, bool shared, ReadOnlySpan<TextureBend> bends)
    {
        VertexCount = 0;
        IndexCount = 0;
        BodyIndexCount = 0;
        int corners = solid.CornerCount;
        if (Positions.Length < corners)
        {
            GrowVertices(corners);
        }

        int triangles = 3 * (corners - 2 * solid.FaceCount);
        if (Indices.Length < triangles)
        {
            GrowIndices(triangles);
        }

        for (int face = 0; face < solid.FaceCount; face++)
        {
            WriteFace(solid, face, shared, bends);
        }
    }

    /// <summary>The triangles as one part for the Engine's mesh table; it reads these arrays, so it holds until the next write.</summary>
    public MeshData ToMeshData()
    {
        _part[0] = new MeshPart(0, IndexCount, 0, VertexCount);
        MeshData data = new MeshData();
        data.Positions = new ReadOnlySpan<Vector3>(Positions, 0, VertexCount);
        data.Attributes = new ReadOnlySpan<VertexAttributes>(Attributes, 0, VertexCount);
        data.Indices = new ReadOnlySpan<uint>(Indices, 0, IndexCount);
        data.Parts = _part;
        return data;
    }

    private void WriteFace(Solid solid, int face, bool shared, ReadOnlySpan<TextureBend> bends)
    {
        ReadOnlySpan<int> points = solid.GetFace(face);
        Vector3 normal = solid.GetNormal(face);
        Vector3 across = Vector3.Cross(Vector3.UnitY, normal);
        if (across.LengthSquared() < 1e-6f)
        {
            across = Vector3.UnitX;
        }

        across = Vector3.Normalize(across);
        Vector3 up = Vector3.Cross(normal, across);
        if (_flat.Length < points.Length)
        {
            GrowFace(points.Length);
        }

        float left = float.MaxValue;
        float top = float.MinValue;
        for (int i = 0; i < points.Length; i++)
        {
            Vector3 position = solid.GetPoint(points[i]);
            float x = Vector3.Dot(position, across);
            float y = Vector3.Dot(position, up);
            Vector2 flat = new Vector2(x, y);
            _flat[i] = flat;
            left = MathF.Min(left, flat.X);
            top = MathF.Max(top, flat.Y);
        }

        if (shared)
        {
            left = 0;
            top = 0;
        }

        int first = VertexCount;
        for (int i = 0; i < points.Length; i++)
        {
            Vector3 position = solid.GetPoint(points[i]);
            Vector2 flat = _flat[i];
            Vector2 uv = new Vector2(flat.X - left, top - flat.Y);
            Positions[first + i] = position;
            Attributes[first + i] = new VertexAttributes(normal, uv);
        }

        if (shared && bends.Length > 0)
        {
            Unroll(first, points.Length, normal, bends);
        }

        VertexCount += points.Length;
        if (IsConvex(points.Length))
        {
            for (int corner = 1; corner + 1 < points.Length; corner++)
            {
                AddTriangle(points, first, 0, corner, corner + 1);
            }

            return;
        }

        CutEars(points, first);
    }

    // Measures the face's texture along the round wall it belongs to, if any.
    private void Unroll(int first, int count, Vector3 normal, ReadOnlySpan<TextureBend> bends)
    {
        Vector3 low = Positions[first];
        Vector3 high = low;
        for (int i = 1; i < count; i++)
        {
            low = Vector3.Min(low, Positions[first + i]);
            high = Vector3.Max(high, Positions[first + i]);
        }

        Vector3 middle = (low + high) / 2;
        for (int b = 0; b < bends.Length; b++)
        {
            TextureBend bend = bends[b];
            float away;
            if (!bend.TryFind(normal, middle, out away))
            {
                continue;
            }

            for (int i = first; i < first + count; i++)
            {
                float along = bend.Measure(normal, away, Positions[i]);
                Attributes[i] = new VertexAttributes(normal, new Vector2(along, Attributes[i].Uv.Y));
            }

            return;
        }
    }

    // Seen from outside the corners turn left at every one, as the face's outline is counter-clockwise in its own plane.
    private bool IsConvex(int count)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 a = _flat[i];
            Vector2 b = _flat[(i + 1) % count];
            Vector2 c = _flat[(i + 2) % count];
            if (Turn(a, b, c) < 0)
            {
                return false;
            }
        }

        return true;
    }

    // Takes off, again and again, a corner that turns left with no other corner inside its triangle, until three are left.
    private void CutEars(ReadOnlySpan<int> points, int first)
    {
        int count = points.Length;
        for (int i = 0; i < count; i++)
        {
            _left[i] = i;
        }

        int tried = 0;
        int at = 0;
        while (count > 3 && tried < count)
        {
            tried++;
            int previous = _left[(at + count - 1) % count];
            int corner = _left[at % count];
            int next = _left[(at + 1) % count];
            if (IsEar(previous, corner, next, count))
            {
                AddTriangle(points, first, previous, corner, next);
                RemoveLeft(at % count, count);
                count--;
                tried = 0;
                continue;
            }

            at = (at + 1) % count;
        }

        if (count == 3)
        {
            AddTriangle(points, first, _left[0], _left[1], _left[2]);
            return;
        }

        // A face whose outline crosses itself has no ears left: what remains is filled as a fan, as before any cut.
        for (int i = 1; i + 1 < count; i++)
        {
            AddTriangle(points, first, _left[0], _left[i], _left[i + 1]);
        }
    }

    private bool IsEar(int previous, int corner, int next, int count)
    {
        Vector2 a = _flat[previous];
        Vector2 b = _flat[corner];
        Vector2 c = _flat[next];
        if (Turn(a, b, c) <= 0)
        {
            return false;
        }

        for (int i = 0; i < count; i++)
        {
            int other = _left[i];
            if (other == previous || other == corner || other == next)
            {
                continue;
            }

            Vector2 p = _flat[other];
            if (Turn(a, b, p) >= 0 && Turn(b, c, p) >= 0 && Turn(c, a, p) >= 0)
            {
                return false;
            }
        }

        return true;
    }

    private void RemoveLeft(int index, int count)
    {
        for (int i = index; i + 1 < count; i++)
        {
            _left[i] = _left[i + 1];
        }
    }

    // Corners a, b and c of the face, counter-clockwise from outside: drawn clockwise, kept as they are for the body.
    private void AddTriangle(ReadOnlySpan<int> points, int first, int a, int b, int c)
    {
        Indices[IndexCount] = (uint)(first + a);
        Indices[IndexCount + 1] = (uint)(first + c);
        Indices[IndexCount + 2] = (uint)(first + b);
        IndexCount += 3;
        if (BodyIndexCount + 3 > BodyIndices.Length)
        {
            GrowBody();
        }

        BodyIndices[BodyIndexCount] = points[a];
        BodyIndices[BodyIndexCount + 1] = points[b];
        BodyIndices[BodyIndexCount + 2] = points[c];
        BodyIndexCount += 3;
    }

    private static float Turn(Vector2 a, Vector2 b, Vector2 c)
    {
        Vector2 ab = b - a;
        Vector2 ac = c - a;
        return ab.X * ac.Y - ab.Y * ac.X;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void GrowVertices(int count)
    {
        int size = Math.Max(count, Positions.Length * 2);
        Array.Resize(ref Positions, size);
        Array.Resize(ref Attributes, size);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void GrowIndices(int count)
    {
        int size = Math.Max(count, Indices.Length * 2);
        Array.Resize(ref Indices, size);
        if (BodyIndices.Length < size)
        {
            Array.Resize(ref BodyIndices, size);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void GrowBody()
    {
        Array.Resize(ref BodyIndices, BodyIndices.Length * 2);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void GrowFace(int count)
    {
        int size = Math.Max(count, _flat.Length * 2);
        Array.Resize(ref _flat, size);
        Array.Resize(ref _left, size);
    }
}
