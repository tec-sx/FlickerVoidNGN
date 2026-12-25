using System;
using System.Numerics;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Extensions.Vehicles.Making;

/// <summary>
/// Makes a piece's solid: its outline as rings across the vehicle, the outer two drawn in where its edges are cut, joined by flat
/// faces and closed at both sides.
/// </summary>
internal static class PieceMaker
{
    public static Solid Make(in VehiclePiece piece)
    {
        Solid solid;
        if (piece.Type == VehiclePieceType.Cylinder && piece.Hole > 0)
        {
            solid = MakeRing(in piece);
        }
        else
        {
            solid = MakeProfile(in piece);
        }

        Matrix4x4 place = Matrix4x4.CreateFromQuaternion(piece.Rotation);
        place.Translation = piece.Position;
        return solid.Transform(in place);
    }

    /// <summary>The same on the other side of the vehicle.</summary>
    public static Solid MakeTwin(Solid solid)
    {
        Matrix4x4 across = Matrix4x4.CreateScale(-1, 1, 1);
        return solid.Transform(in across);
    }

    // What a cut through one side of the ring shows, across the axle and out from it, goes round the axle.
    private static Solid MakeRing(in VehiclePiece piece)
    {
        float radius = piece.Size.X;
        float half = piece.Size.Y / 2;
        float bevel = MathF.Min(piece.Bevel, 0.9f * MathF.Min(half, radius - piece.Hole));
        Span<Vector2> cut = stackalloc Vector2[6];
        cut[0] = new Vector2(-half, piece.Hole);
        cut[1] = new Vector2(-half, radius - bevel);
        cut[2] = new Vector2(half, radius - bevel);
        cut[3] = new Vector2(half, piece.Hole);
        if (bevel > 0)
        {
            cut[5] = cut[3];
            cut[4] = cut[2];
            cut[2] = new Vector2(bevel - half, radius);
            cut[3] = new Vector2(half - bevel, radius);
        }
        else
        {
            cut = cut.Slice(0, 4);
        }

        int sides = (int)piece.Size.Z;
        Vector3[] points = new Vector3[cut.Length * sides];
        int[] corners = new int[points.Length * 4];
        int[] sizes = new int[points.Length];
        Array.Fill(sizes, 4);
        for (int side = 0; side < sides; side++)
        {
            float angle = MathF.Tau * (side + 0.5f) / sides;
            float up = MathF.Cos(angle);
            float forward = MathF.Sin(angle);
            int next = (side + 1) % sides;
            for (int i = 0; i < cut.Length; i++)
            {
                int point = (side * cut.Length) + i;
                int after = (i + 1) % cut.Length;
                points[point] = new Vector3(cut[i].X, cut[i].Y * up, cut[i].Y * forward);
                corners[point * 4] = point;
                corners[(point * 4) + 1] = (next * cut.Length) + i;
                corners[(point * 4) + 2] = (next * cut.Length) + after;
                corners[(point * 4) + 3] = (side * cut.Length) + after;
            }
        }

        return Solid.Create(points, corners, sizes);
    }

    private static Solid MakeProfile(in VehiclePiece piece)
    {
        Span<Vector2> outline = stackalloc Vector2[VehiclePiece.MostPoints];
        Vector2 width;
        int count = WriteOutline(in piece, outline, out width);
        outline = outline.Slice(0, count);
        if (GetArea(outline) < 0)
        {
            outline.Reverse();
        }

        Vector2 lowest = outline[0];
        Vector2 highest = outline[0];
        for (int i = 1; i < count; i++)
        {
            lowest = Vector2.Min(lowest, outline[i]);
            highest = Vector2.Max(highest, outline[i]);
        }

        Section section = new Section();
        section.Bottom = lowest.Y;
        section.Height = highest.Y - lowest.Y;
        section.Width = width;
        section.Lean = piece.Lean;
        float bevel = MathF.Min(piece.Bevel, 0.45f * MathF.Min(width.X, width.Y));
        int rings = 2;
        if (bevel > 0)
        {
            rings = 4;
        }

        Vector3[] points = new Vector3[rings * count];
        for (int i = 0; i < count; i++)
        {
            Vector2 at = outline[i];
            Vector2 inner = at;
            if (bevel > 0)
            {
                Vector2 before = outline[(i + count - 1) % count];
                Vector2 after = outline[(i + 1) % count];
                inner = DrawIn(before, at, after, bevel);
                points[count + i] = section.Place(at, -1, bevel);
                points[(2 * count) + i] = section.Place(at, 1, bevel);
            }

            points[i] = section.Place(inner, -1, 0);
            points[((rings - 1) * count) + i] = section.Place(inner, 1, 0);
        }

        int[] corners = new int[(rings - 1) * count * 4 + (count * 2)];
        int[] sizes = new int[((rings - 1) * count) + 2];
        int corner = 0;
        int face = 0;
        for (int ring = 0; ring + 1 < rings; ring++)
        {
            int near = ring * count;
            int far = near + count;
            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                corners[corner] = near + i;
                corners[corner + 1] = far + i;
                corners[corner + 2] = far + next;
                corners[corner + 3] = near + next;
                corner += 4;
                sizes[face] = 4;
                face++;
            }
        }

        int last = (rings - 1) * count;
        for (int i = 0; i < count; i++)
        {
            corners[corner + i] = i;
            corners[corner + count + i] = last + count - 1 - i;
        }

        sizes[face] = count;
        sizes[face + 1] = count;
        return Solid.Create(points, corners, sizes);
    }

    private static int WriteOutline(in VehiclePiece piece, Span<Vector2> outline, out Vector2 width)
    {
        if (piece.Type == VehiclePieceType.Box)
        {
            width = new Vector2(piece.Size.X, piece.Size.X);
            float half = piece.Size.Z / 2;
            outline[0] = new Vector2(-half, 0);
            outline[1] = new Vector2(half, 0);
            outline[2] = new Vector2(half, piece.Size.Y);
            outline[3] = new Vector2(-half, piece.Size.Y);
            return 4;
        }

        if (piece.Type == VehiclePieceType.Cylinder)
        {
            width = new Vector2(piece.Size.Y, piece.Size.Y);
            int sides = (int)piece.Size.Z;
            for (int i = 0; i < sides; i++)
            {
                float angle = MathF.Tau * (i + 0.5f) / sides;
                outline[i] = piece.Size.X * new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            }

            return sides;
        }

        width = piece.Width;
        piece.Outline.CopyTo(outline);
        return piece.Outline.Length;
    }

    // The corner moved in by the same way from both its edges.
    private static Vector2 DrawIn(Vector2 before, Vector2 at, Vector2 after, float by)
    {
        Vector2 one = Inward(before, at);
        Vector2 other = Inward(at, after);
        float share = MathF.Max(1 + Vector2.Dot(one, other), 0.3f);
        return at + ((one + other) * (by / share));
    }

    private static Vector2 Inward(Vector2 from, Vector2 to)
    {
        Vector2 along = to - from;
        float length = along.Length();
        if (length < 1e-6f)
        {
            return Vector2.Zero;
        }

        return new Vector2(-along.Y, along.X) / length;
    }

    internal static float GetArea(ReadOnlySpan<Vector2> outline)
    {
        float area = 0;
        for (int i = 0; i < outline.Length; i++)
        {
            Vector2 point = outline[i];
            Vector2 next = outline[(i + 1) % outline.Length];
            area += (point.X * next.Y) - (next.X * point.Y);
        }

        return area;
    }

    /// <summary>How wide the piece is and where its middle is at each height.</summary>
    private struct Section
    {
        public float Bottom;
        public float Height;
        public Vector2 Width;
        public float Lean;

        public readonly Vector3 Place(Vector2 point, float side, float inside)
        {
            float share = (point.Y - Bottom) / Height;
            float half = (Width.X + ((Width.Y - Width.X) * share)) / 2;
            float x = (Lean * share) + (side * (half - inside));
            return new Vector3(x, point.Y, point.X);
        }
    }
}
