using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Framework.Presentation.Solids;

namespace Straylight.Editor.Core.Meshes;

/// <summary>
/// Welds points of a solid into one: the selected points closer than a distance to each other meet at their middle, and the new
/// points of a cut go onto the nearest old point within a distance. A face left with fewer than three corners goes, two faces left
/// on the same points the opposite ways go together, and a weld that would leave the solid open is refused.
/// </summary>
public static class MeshWeld
{
    /// <summary>
    /// The solid with the selected points welded in groups, each point joining the group of any selected point closer than the
    /// distance, each group at its middle; the welded points selected. Null when nothing is welded or the result is no closed solid.
    /// </summary>
    public static MeshResult? Points(SolidMesh solid, IReadOnlySet<int> points, float distance)
    {
        int count = solid.Points.Count;
        int[] target = new int[count];
        for (int point = 0; point < count; point++)
        {
            target[point] = point;
        }

        int[] selected = new int[points.Count];
        int at = 0;
        foreach (int point in points)
        {
            selected[at] = point;
            at++;
        }

        Array.Sort(selected);
        bool welded = false;
        Vector3[] placed = new Vector3[count];
        for (int point = 0; point < count; point++)
        {
            placed[point] = solid.Points[point];
        }

        bool[] grouped = new bool[count];
        List<int> group = new List<int>();
        for (int index = 0; index < selected.Length; index++)
        {
            int first = selected[index];
            if (grouped[first])
            {
                continue;
            }

            group.Clear();
            group.Add(first);
            grouped[first] = true;
            for (int member = 0; member < group.Count; member++)
            {
                Vector3 position = solid.Points[group[member]];
                for (int other = 0; other < selected.Length; other++)
                {
                    int candidate = selected[other];
                    if (grouped[candidate])
                    {
                        continue;
                    }

                    float apart = Vector3.Distance(position, solid.Points[candidate]);
                    if (apart <= distance)
                    {
                        grouped[candidate] = true;
                        group.Add(candidate);
                    }
                }
            }

            if (group.Count < 2)
            {
                continue;
            }

            welded = true;
            Vector3 middle = Vector3.Zero;
            for (int member = 0; member < group.Count; member++)
            {
                middle += solid.Points[group[member]];
            }

            middle /= group.Count;
            placed[first] = middle;
            for (int member = 0; member < group.Count; member++)
            {
                target[group[member]] = first;
            }
        }

        if (!welded)
        {
            return null;
        }

        return Merge(solid, target, placed, selected, true);
    }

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

        return Merge(solid, target, placed, Array.Empty<int>(), false);
    }

    // Each point goes to its target's place; faces lose repeated corners, faces of fewer than three corners go, and so do pairs of
    // faces on the same points the opposite ways round. The points no face names are dropped and the rest numbered again.
    private static MeshResult? Merge(SolidMesh solid, int[] target, Vector3[] placed, int[] selected, bool selectPoints)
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
                if (corners.Count == 0 || corners[corners.Count - 1] != point)
                {
                    corners.Add(point);
                }
            }

            while (corners.Count > 1 && corners[0] == corners[corners.Count - 1])
            {
                corners.RemoveAt(corners.Count - 1);
            }

            if (corners.Count >= 3)
            {
                faces.Add(corners.ToArray());
            }
        }

        RemoveOpposedPairs(faces);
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

        if (faces.Count < 4)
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
        if (!Solid.TryCreate(points, allCorners, sizes, out made, out problem) || made is null)
        {
            return null;
        }

        SolidMesh result = new SolidMesh(made);
        List<int> selectedFaces = new List<int>();
        if (!selectPoints)
        {
            return new MeshResult(result, selectedFaces);
        }

        HashSet<int> points0 = new HashSet<int>();
        for (int index = 0; index < selected.Length; index++)
        {
            int moved = number[target[selected[index]]];
            if (moved >= 0)
            {
                points0.Add(moved);
            }
        }

        return new MeshResult(result, selectedFaces) { Points = points0 };
    }

    private static void RemoveOpposedPairs(List<int[]> faces)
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
            }
        }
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
