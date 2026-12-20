using System.Collections.Generic;
using System.Numerics;

using Straylight.Editor.Core.Meshes;

namespace Straylight.Editor.Core.Tests.Meshes;

/// <summary>Finds the faces of a solid the selection tests hide and edit, by where they are rather than by number.</summary>
internal static class MeshSelectionTestsBuilder
{
    /// <summary>The faces with the point as a corner.</summary>
    public static List<int> GetFacesOf(SolidMesh solid, int point)
    {
        List<int> faces = new List<int>();
        for (int face = 0; face < solid.Faces.Count; face++)
        {
            IReadOnlyList<int> corners = solid.Faces[face];
            for (int corner = 0; corner < corners.Count; corner++)
            {
                if (corners[corner] == point)
                {
                    faces.Add(face);
                    break;
                }
            }
        }

        return faces;
    }

    /// <summary>The face whose middle is farthest from the given face's middle: the opposite side of a box.</summary>
    public static int GetFarFace(SolidMesh solid, int face)
    {
        Vector3 from = GetMiddle(solid, face);
        int far = face;
        float farthest = 0;
        for (int other = 0; other < solid.Faces.Count; other++)
        {
            Vector3 middle = GetMiddle(solid, other);
            float distance = Vector3.Distance(from, middle);
            if (distance > farthest)
            {
                farthest = distance;
                far = other;
            }
        }

        return far;
    }

    public static Vector3 GetMiddle(SolidMesh solid, int face)
    {
        IReadOnlyList<int> corners = solid.Faces[face];
        Vector3 middle = Vector3.Zero;
        for (int corner = 0; corner < corners.Count; corner++)
        {
            middle += solid.Points[corners[corner]];
        }

        return middle / corners.Count;
    }
}
