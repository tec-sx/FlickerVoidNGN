using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Framework.Presentation.Solids;

namespace Straylight.Editor.Core.Meshes;

/// <summary>
/// Welds points of a solid onto others, as Blender's weld_verts: each point goes to its target, a face whose corners that are not
/// side by side meet is first split between them, an edge whose ends meet folds away, a face left with fewer than three corners goes,
/// two faces left on the same points the opposite ways go together (one the same way stays), and a weld that leaves no closed solid
/// is refused. The merge tools (<see cref="MeshMerge"/>) and a loop cut's welding of its new points onto old ones use it.
/// </summary>
public static class MeshWeld
{
    /// <summary>
    /// The solid with each point at or past <paramref name="firstNew"/> moved onto the nearest older point within the distance, the
    /// faces kept selected as <paramref name="faces"/> numbers them; the solid as it was, with those faces, when none is that near.
    /// Null when the welds would leave no closed solid.
    /// </summary>
    public static MeshResult? NewPointsToNearest(MeshResult cut, int firstNew, float distance)
    {
        SolidMesh solid = cut.Solid;
        int count = solid.Points.Count;
        int[] target = new int[count];
        Vector3[] placed = new Vector3[count];
        bool welded = false;
        for (int point = 0; point < count; point++)
        {
            target[point] = point;
            placed[point] = solid.Points[point];
        }

        for (int point = firstNew; point < count; point++)
        {
            int nearest = -1;
            float nearestDistance = distance;
            for (int old = 0; old < firstNew; old++)
            {
                float apart = Vector3.Distance(solid.Points[point], solid.Points[old]);
                if (apart <= nearestDistance)
                {
                    nearestDistance = apart;
                    nearest = old;
                }
            }

            if (nearest >= 0)
            {
                target[point] = nearest;
                welded = true;
            }
        }

        if (!welded)
        {
            return cut;
        }

        return Weld(solid, target, placed, Array.Empty<int>());
    }

    /// <summary>
    /// The solid with each point moved to its target's place (a point that is its own target stays, at its place in
    /// <paramref name="placed"/>); the targets of <paramref name="select"/> come selected. The points no face names are dropped and the
    /// rest numbered again. Null when the result is no closed solid.
    /// </summary>
    public static MeshResult? Weld(SolidMesh solid, int[] target, Vector3[] placed, IReadOnlyCollection<int> select)
    {
        List<int[]> faces = new List<int[]>();
        List<int> corners = new List<int>();
        for (int face = 0; face < solid.Faces.Count; face++)
        {
            IReadOnlyList<int> old = solid.Faces[face];
            corners.Clear();
            for (int corner = 0; corner < old.Count; corner++)
            {
                int point = target[old[corner]];
                corners.Add(point);
            }

            AddSplit(corners, faces);
        }

        RemoveDoubledFaces(faces);
        int[] number = new int[placed.Length];
        for (int point = 0; point < number.Length; point++)
        {
            number[point] = -1;
        }

        List<Vector3> kept = new List<Vector3>();
        for (int face = 0; face < faces.Count; face++)
        {
            int[] list = faces[face];
            for (int corner = 0; corner < list.Length; corner++)
            {
                int point = list[corner];
                if (number[point] < 0)
                {
                    number[point] = kept.Count;
                    kept.Add(placed[point]);
                }

                list[corner] = number[point];
            }
        }

        if (faces.Count < 4 && solid.IsClosed)
        {
            return null;
        }

        int cornerCount = 0;
        for (int face = 0; face < faces.Count; face++)
        {
            cornerCount += faces[face].Length;
        }

        Vector3[] points = kept.ToArray();
        int[] allCorners = new int[cornerCount];
        int[] sizes = new int[faces.Count];
        int at = 0;
        for (int face = 0; face < faces.Count; face++)
        {
            int[] list = faces[face];
            sizes[face] = list.Length;
            Array.Copy(list, 0, allCorners, at, list.Length);
            at += list.Length;
        }

        Solid? made;
        string problem;
        if (!Solid.TryCreateOpen(points, allCorners, sizes, out made, out problem) || made is null)
        {
            return null;
        }

        // Welding never opens a closed shape; one with holes stays open.
        if (solid.IsClosed && !made.IsClosed)
        {
            return null;
        }

        SolidMesh result = new SolidMesh(made);
        List<int> selectedFaces = new List<int>();
        HashSet<int> selectedPoints = new HashSet<int>();
        foreach (int point in select)
        {
            int moved = number[target[point]];
            if (moved >= 0)
            {
                selectedPoints.Add(moved);
            }
        }

        return new MeshResult(result, selectedFaces) { Points = selectedPoints };
    }

    /// <summary>
    /// Adds a face of welded corners: split first between any two corners that are not side by side and now meet, as Blender's
    /// remdoubles_splitface, then each half with its repeated neighbours folded away; one of fewer than three corners is left out.
    /// </summary>
    private static void AddSplit(List<int> corners, List<int[]> faces)
    {
        int count = corners.Count;
        for (int first = 0; first < count; first++)
        {
            for (int second = first + 2; second < count; second++)
            {
                if (first == 0 && second == count - 1)
                {
                    continue;
                }

                if (corners[first] != corners[second])
                {
                    continue;
                }

                List<int> one = corners.GetRange(first, second - first + 1);
                List<int> other = corners.GetRange(second, count - second);
                List<int> start = corners.GetRange(0, first + 1);
                other.AddRange(start);
                AddSplit(one, faces);
                AddSplit(other, faces);
                return;
            }
        }

        List<int> folded = new List<int>();
        for (int corner = 0; corner < count; corner++)
        {
            int point = corners[corner];
            if (folded.Count == 0 || folded[folded.Count - 1] != point)
            {
                folded.Add(point);
            }
        }

        while (folded.Count > 1 && folded[0] == folded[folded.Count - 1])
        {
            folded.RemoveAt(folded.Count - 1);
        }

        if (folded.Count >= 3)
        {
            faces.Add(folded.ToArray());
        }
    }

    // Two faces on the same points the opposite ways go together, so the solid stays closed; of two the same way one stays, as
    // Blender keeps a face that already exists.
    private static void RemoveDoubledFaces(List<int[]> faces)
    {
        for (int first = 0; first < faces.Count; first++)
        {
            for (int second = first + 1; second < faces.Count; second++)
            {
                if (IsOpposed(faces[first], faces[second]))
                {
                    faces.RemoveAt(second);
                    faces.RemoveAt(first);
                    first--;
                    break;
                }

                if (IsSame(faces[first], faces[second]))
                {
                    faces.RemoveAt(second);
                    second--;
                }
            }
        }
    }

    // The same points the same way round.
    private static bool IsSame(int[] first, int[] second)
    {
        if (first.Length != second.Length)
        {
            return false;
        }

        int start = Array.IndexOf(second, first[0]);
        if (start < 0)
        {
            return false;
        }

        int length = first.Length;
        for (int corner = 0; corner < length; corner++)
        {
            int along = (start + corner) % length;
            if (first[corner] != second[along])
            {
                return false;
            }
        }

        return true;
    }

    // The same points, one face the other read backwards.
    private static bool IsOpposed(int[] first, int[] second)
    {
        if (first.Length != second.Length)
        {
            return false;
        }

        int start = Array.IndexOf(second, first[0]);
        if (start < 0)
        {
            return false;
        }

        int length = first.Length;
        for (int corner = 0; corner < length; corner++)
        {
            int back = ((start - corner) % length + length) % length;
            if (first[corner] != second[back])
            {
                return false;
            }
        }

        return true;
    }
}
