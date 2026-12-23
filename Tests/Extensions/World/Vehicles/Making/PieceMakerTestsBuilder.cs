using System.Numerics;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Extensions.Vehicles.Making;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Extensions.Vehicles.Tests.Making;

/// <summary>Makes solids from pieces and measures them.</summary>
public static class PieceMakerTestsBuilder
{
    public static VehiclePiece Piece(VehiclePieceType type)
    {
        VehiclePiece piece = new VehiclePiece();
        piece.Type = type;
        piece.Outline = Array.Empty<Vector2>();
        piece.Rotation = Quaternion.Identity;
        piece.Material = string.Empty;
        return piece;
    }

    public static Solid Make(VehiclePiece piece)
    {
        return PieceMaker.Make(in piece);
    }

    /// <summary>Less than 0 for a solid turned inside out.</summary>
    public static float VolumeOf(Solid solid)
    {
        SolidTriangles triangles = new SolidTriangles();
        triangles.Write(solid);
        float volume = 0;
        for (int i = 0; i < triangles.BodyIndexCount; i += 3)
        {
            Vector3 a = solid.GetPoint(triangles.BodyIndices[i]);
            Vector3 b = solid.GetPoint(triangles.BodyIndices[i + 1]);
            Vector3 c = solid.GetPoint(triangles.BodyIndices[i + 2]);
            volume += Vector3.Dot(a, Vector3.Cross(b, c)) / 6;
        }

        return volume;
    }

    /// <summary>How far the points of a face lie from one plane, at most over all faces.</summary>
    public static float FlatnessOf(Solid solid)
    {
        float worst = 0;
        for (int face = 0; face < solid.FaceCount; face++)
        {
            ReadOnlySpan<int> corners = solid.GetFace(face);
            Vector3 normal = solid.GetNormal(face);
            float at = Vector3.Dot(normal, solid.GetPoint(corners[0]));
            for (int i = 1; i < corners.Length; i++)
            {
                worst = MathF.Max(worst, MathF.Abs(Vector3.Dot(normal, solid.GetPoint(corners[i])) - at));
            }
        }

        return worst;
    }
}
