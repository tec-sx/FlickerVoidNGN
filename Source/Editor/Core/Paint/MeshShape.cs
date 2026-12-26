using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Editor.Core.Paint;

/// <summary>A mesh's own triangles in runs with a box round each, so that a ray or a brush finds those it meets without asking them all.</summary>
public sealed class MeshShape
{
    // Triangles that follow one another in a mesh lie near one another.
    private const int RunLength = 64;

    // Room for the last bits of what lies on a box's side.
    private const float Room = 1e-4f;

    public readonly MeshCopy Mesh;

    private readonly List<Run> _runs = new List<Run>();

    /// <summary>About how many bytes it takes.</summary>
    public long Size
    {
        get { return ((long)Mesh.Positions.Length * (12 + VertexAttributes.Size)) + ((long)Mesh.Indices.Length * sizeof(uint)); }
    }

    public MeshShape(MeshCopy mesh)
    {
        Mesh = mesh;
        for (int part = 0; part < mesh.Parts.Length; part++)
        {
            int end = mesh.Starts[part + 1];
            for (int first = mesh.Starts[part]; first < end; first += RunLength * 3)
            {
                Run run = new Run();
                run.Part = mesh.Parts[part];
                run.First = first;
                run.End = Math.Min(first + (RunLength * 3), end);
                run.Box = Enclose(first, run.End);
                _runs.Add(run);
            }
        }
    }

    /// <summary>
    /// The nearest triangle a ray meets before a distance, which becomes the triangle's; met from its front, or from either side in a
    /// part that is drawn on both. The triangle is told by its first index, -1 for none.
    /// </summary>
    public int FindHit(in SurfaceRay ray, ReadOnlySpan<bool> twoSided, ref float distance)
    {
        int nearest = -1;
        for (int index = 0; index < _runs.Count; index++)
        {
            Run run = _runs[index];
            float entered;
            if (!ray.Ray.IntersectBox(run.Box.Min, run.Box.Max, out entered) || entered >= distance)
            {
                continue;
            }

            bool isTwoSided = run.Part < twoSided.Length && twoSided[run.Part];
            for (int triangle = run.First; triangle < run.End; triangle += 3)
            {
                float met;
                if (Meets(in ray, triangle, isTwoSided, out met) && met < distance && !ray.Hides(met))
                {
                    distance = met;
                    nearest = triangle;
                }
            }
        }

        return nearest;
    }

    /// <summary>Adds the triangles that may touch a box, each by its first index.</summary>
    public void CollectNear(in Bounds box, List<int> triangles)
    {
        for (int index = 0; index < _runs.Count; index++)
        {
            Run run = _runs[index];
            if (!run.Box.Intersects(in box))
            {
                continue;
            }

            for (int triangle = run.First; triangle < run.End; triangle += 3)
            {
                Bounds own = Enclose(triangle, triangle + 3);
                if (own.Intersects(in box))
                {
                    triangles.Add(triangle);
                }
            }
        }
    }

    /// <summary>
    /// Whether a triangle shows its front to the eye, or is of a part that is drawn from both sides. The eye is a place of the mesh's own
    /// space or, with a w of 0, the way to it from everywhere.
    /// </summary>
    public bool IsSeen(int triangle, Vector4 eye, bool isMirrored, ReadOnlySpan<bool> twoSided)
    {
        int part = GetPart(triangle);
        if (part < twoSided.Length && twoSided[part])
        {
            return true;
        }

        Vector3 a = GetCorner(triangle);
        Vector3 front = Vector3.Cross(GetCorner(triangle + 2) - a, GetCorner(triangle + 1) - a);
        Vector3 toEye = new Vector3(eye.X, eye.Y, eye.Z) - (a * eye.W);
        float toward = Vector3.Dot(front, toEye);
        return toward != 0 && toward > 0 != isMirrored;
    }

    public Vector3 GetCorner(int index)
    {
        return Mesh.Positions[Mesh.Indices[index]];
    }

    /// <summary>The number of the part a triangle is of.</summary>
    public int GetPart(int triangle)
    {
        int part = 0;
        while (Mesh.Starts[part + 1] <= triangle)
        {
            part++;
        }

        return Mesh.Parts[part];
    }

    /// <summary>The way the mesh faces at a place of a triangle, between its corners' normals; not of length 1.</summary>
    public Vector3 GetNormal(int triangle, Vector3 place)
    {
        Vector3 a = GetCorner(triangle);
        Vector3 b = GetCorner(triangle + 1);
        Vector3 c = GetCorner(triangle + 2);
        Vector3 across = Vector3.Cross(b - a, c - a);
        float whole = across.LengthSquared();
        if (!(whole > 0))
        {
            return GetVertexNormal(triangle);
        }

        Vector3 shareOfB = Vector3.Cross(place - a, c - a);
        Vector3 shareOfC = Vector3.Cross(b - a, place - a);
        float weightB = Vector3.Dot(shareOfB, across) / whole;
        float weightC = Vector3.Dot(shareOfC, across) / whole;
        float weightA = 1 - weightB - weightC;
        Vector3 normal = (GetVertexNormal(triangle) * weightA) + (GetVertexNormal(triangle + 1) * weightB) + (GetVertexNormal(triangle + 2) * weightC);
        return normal.LengthSquared() > 0 ? normal : -across;
    }

    private Vector3 GetVertexNormal(int index)
    {
        return Mesh.Attributes[Mesh.Indices[index]].Normal;
    }

    private Bounds Enclose(int first, int end)
    {
        Bounds box = Bounds.Empty;
        for (int index = first; index < end; index++)
        {
            box = box.Include(GetCorner(index));
        }

        Vector3 room = new Vector3(Room) + (Vector3.Max(Vector3.Abs(box.Min), Vector3.Abs(box.Max)) * Room);
        return new Bounds(box.Min - room, box.Max + room);
    }

    // Möller and Trumbore's test, which tells the side it is met from by the determinant's sign: fronts are wound clockwise.
    private bool Meets(in SurfaceRay ray, int triangle, bool isTwoSided, out float distance)
    {
        distance = 0;
        Vector3 a = GetCorner(triangle);
        Vector3 toB = GetCorner(triangle + 1) - a;
        Vector3 toC = GetCorner(triangle + 2) - a;
        Vector3 across = Vector3.Cross(ray.Ray.Direction, toC);
        float determinant = Vector3.Dot(toB, across);
        bool isFront = determinant < 0 != ray.IsMirrored;
        if (determinant == 0 || (!isFront && !isTwoSided))
        {
            return false;
        }

        float share = 1 / determinant;
        Vector3 toOrigin = ray.Ray.Origin - a;
        float b = Vector3.Dot(toOrigin, across) * share;
        Vector3 along = Vector3.Cross(toOrigin, toB);
        float c = Vector3.Dot(ray.Ray.Direction, along) * share;
        distance = Vector3.Dot(toC, along) * share;
        return b >= 0 && c >= 0 && b + c <= 1 && distance >= 0;
    }

    /// <summary>Triangles of one part that follow one another, by the first index of the first and the one after the last's.</summary>
    private struct Run
    {
        public Bounds Box;
        public int Part;
        public int First;
        public int End;
    }
}
