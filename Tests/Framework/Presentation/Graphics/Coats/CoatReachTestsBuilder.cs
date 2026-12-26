using System.Numerics;
using Straylight.Framework.Graphics.Coats;

namespace Straylight.Framework.Graphics.Tests.Coats;

/// <summary>A brush, in cells, and what stands about it: at first one of 6 cells, which reaches 6 deep, held to what lies along z = 0.</summary>
internal sealed class CoatReachTestsBuilder
{
    public readonly CoatReach Reach = new CoatReach();
    public readonly List<Vector3> Corners = new List<Vector3>();
    public Vector3 Centre;
    public Vector3 Normal = Vector3.UnitZ;
    public float Radius = 6;

    public CoatReach Build()
    {
        Reach.Begin(Centre, Normal, Radius);
        for (int index = 0; index < Corners.Count; index += 3)
        {
            Reach.Add(Corners[index], Corners[index + 1], Corners[index + 2]);
        }

        Reach.Finish();
        return Reach;
    }

    public void AddFloor()
    {
        AddQuad(new Vector3(-20, -20, 0), new Vector3(40, 0, 0), new Vector3(0, 40, 0));
    }

    public void AddQuad(Vector3 corner, Vector3 across, Vector3 up)
    {
        AddTriangle(corner, corner + across, corner + across + up);
        AddTriangle(corner, corner + across + up, corner + up);
    }

    public void AddTriangle(Vector3 a, Vector3 b, Vector3 c)
    {
        Corners.Add(a);
        Corners.Add(b);
        Corners.Add(c);
    }

    /// <summary>Lays a ground of triangles so many cells wide all about the brush and holds the brush to its middle, the way it faces there.</summary>
    public void LayGround(Func<float, float, float> height, float across)
    {
        Centre.Z = height(Centre.X, Centre.Y);
        float alongX = height(Centre.X + 0.01f, Centre.Y) - Centre.Z;
        float alongY = height(Centre.X, Centre.Y + 0.01f) - Centre.Z;
        Normal = Vector3.Normalize(new Vector3(-alongX, -alongY, 0.01f));
        int half = (int)(CoatReach.GetRange(Radius) * 1.5f / across) + 1;
        for (int row = -half; row < half; row++)
        {
            for (int column = -half; column < half; column++)
            {
                Vector3 a = MakePlace(height, column * across, row * across);
                Vector3 b = MakePlace(height, (column + 1) * across, row * across);
                Vector3 c = MakePlace(height, (column + 1) * across, (row + 1) * across);
                Vector3 d = MakePlace(height, column * across, (row + 1) * across);
                AddTriangle(a, b, c);
                AddTriangle(a, c, d);
            }
        }
    }

    /// <summary>Some place on one of the triangles.</summary>
    public Vector3 PickPlace(Random random)
    {
        int first = random.Next(Corners.Count / 3) * 3;
        Vector3 between = Vector3.Lerp(Corners[first], Corners[first + 1], random.NextSingle());
        return Vector3.Lerp(between, Corners[first + 2], random.NextSingle());
    }

    /// <summary>Whether a brush changes a corner so far from its middle, with nothing in its way (CoatBrush's weight).</summary>
    public bool IsWorkedOn(Vector3 corner)
    {
        Vector3 away = corner - Centre;
        float deep = Vector3.Dot(away, Normal);
        float counted = MathF.Max(MathF.Abs(deep) - 1, 0) * Radius / MathF.Min(Radius, 5);
        return away.LengthSquared() - (deep * deep) + (counted * counted) < Radius * Radius;
    }

    /// <summary>
    /// The detours a plain search finds, a corner at a time and each step tried on every triangle, for a brush of at most 28 cells: with
    /// what passes so near a triangle's edge or a corner taken to meet it.
    /// </summary>
    public Dictionary<Vector3, float> Search(float gap)
    {
        Vector3 from = Centre + (Normal * 0.5f);
        Vector3 lowest = Floor(from);
        Vector3 start = Vector3.Zero;
        float highest = float.NegativeInfinity;
        for (int corner = 0; corner < 8; corner++)
        {
            Vector3 at = lowest + new Vector3(corner & 1, (corner >> 1) & 1, corner >> 2);
            float height = Vector3.Dot(at - from, Normal);
            if (height > highest && !IsStruck(from, at))
            {
                start = at;
                highest = height;
            }
        }

        // Steps back toward the start cost one, those away from it nothing.
        Dictionary<Vector3, int> backs = new Dictionary<Vector3, int>();
        LinkedList<Vector3> open = new LinkedList<Vector3>();
        backs[start] = 0;
        open.AddLast(start);
        while (open.First is not null)
        {
            Vector3 at = open.First.Value;
            open.RemoveFirst();
            for (int way = 0; way < 6; way++)
            {
                Vector3 step = Vector3.Zero;
                step[way >> 1] = (way & 1) == 0 ? 1 : -1;
                Vector3 next = at + step;
                int cost = MathF.Abs(next[way >> 1] - start[way >> 1]) < MathF.Abs(at[way >> 1] - start[way >> 1]) ? 1 : 0;
                int total = backs[at] + cost;
                if (!IsAbout(next) || (backs.TryGetValue(next, out int known) && known <= total) || IsShut(at, next, way >> 1, gap))
                {
                    continue;
                }

                backs[next] = total;
                if (cost == 0)
                {
                    open.AddFirst(next);
                }
                else
                {
                    open.AddLast(next);
                }
            }
        }

        Dictionary<Vector3, float> detours = new Dictionary<Vector3, float>();
        foreach ((Vector3 at, int back) in backs)
        {
            for (int beside = 0; beside < 27; beside++)
            {
                Vector3 corner = at + new Vector3((beside % 3) - 1, ((beside / 3) % 3) - 1, (beside / 9) - 1);
                float detour = back * 2 < Radius ? back * 2 : float.PositiveInfinity;
                detours[corner] = MathF.Min(detour, detours.GetValueOrDefault(corner, float.PositiveInfinity));
            }
        }

        return detours;
    }

    public static Vector3 Floor(Vector3 place)
    {
        return new Vector3(MathF.Floor(place.X), MathF.Floor(place.Y), MathF.Floor(place.Z));
    }

    private Vector3 MakePlace(Func<float, float, float> height, float x, float y)
    {
        return new Vector3(Centre.X + x, Centre.Y + y, height(Centre.X + x, Centre.Y + y));
    }

    private bool IsAbout(Vector3 corner)
    {
        Vector3 away = corner - Centre;
        float deep = Vector3.Dot(away, Normal);
        float tall = CoatBrush.GetDepth(Radius) + 2;
        float wide = Radius + 2;
        return ((away.LengthSquared() - (deep * deep)) / (wide * wide)) + (deep * deep / (tall * tall)) <= 1;
    }

    private bool IsStruck(Vector3 from, Vector3 to)
    {
        for (int index = 0; index < Corners.Count; index += 3)
        {
            Vector3 a = Corners[index];
            Vector3 b = Corners[index + 1];
            Vector3 c = Corners[index + 2];
            Vector3 normal = Vector3.Cross(b - a, c - a);
            float before = Vector3.Dot(from - a, normal);
            float after = Vector3.Dot(to - a, normal);
            if (before * after > 0 || before == after)
            {
                continue;
            }

            Vector3 met = Vector3.Lerp(from, to, before / (before - after));
            bool isInside = Vector3.Dot(Vector3.Cross(b - a, met - a), normal) >= 0
                && Vector3.Dot(Vector3.Cross(c - b, met - b), normal) >= 0
                && Vector3.Dot(Vector3.Cross(a - c, met - c), normal) >= 0;
            if (isInside)
            {
                return true;
            }
        }

        return false;
    }

    private bool IsShut(Vector3 from, Vector3 to, int axis, float gap)
    {
        float least = MathF.Min(from[axis], to[axis]) - gap;
        float most = least + 1 + (gap * 2);
        int next = (axis + 1) % 3;
        int other = (axis + 2) % 3;
        for (int index = 0; index < Corners.Count; index += 3)
        {
            Vector3 a = Corners[index];
            Vector3 b = Corners[index + 1];
            Vector3 c = Corners[index + 2];
            if (MathF.Max(MathF.Max(a[axis], b[axis]), c[axis]) < least || MathF.Min(MathF.Min(a[axis], b[axis]), c[axis]) > most)
            {
                continue;
            }

            Vector2 flatA = new Vector2(a[next] - from[next], a[other] - from[other]);
            Vector2 flatB = new Vector2(b[next] - from[next], b[other] - from[other]);
            Vector2 flatC = new Vector2(c[next] - from[next], c[other] - from[other]);
            double ofC = Cross(flatA, flatB);
            double ofA = Cross(flatB, flatC);
            double ofB = Cross(flatC, flatA);
            double area = ofA + ofB + ofC;
            double sign = Math.Sign(area);
            bool isInside = Math.Abs(area) > 1e-7
                && ofC * sign >= -gap * Vector2.Distance(flatA, flatB)
                && ofA * sign >= -gap * Vector2.Distance(flatB, flatC)
                && ofB * sign >= -gap * Vector2.Distance(flatC, flatA)
                && Vector2.Max(Vector2.Max(flatA, flatB), flatC) is var top && top.X >= -gap && top.Y >= -gap
                && Vector2.Min(Vector2.Min(flatA, flatB), flatC) is var bottom && bottom.X <= gap && bottom.Y <= gap;
            if (!isInside)
            {
                continue;
            }

            double met = ((ofA * a[axis]) + (ofB * b[axis]) + (ofC * c[axis])) / area;
            if (met >= least && met <= most)
            {
                return true;
            }
        }

        return false;
    }

    private static double Cross(Vector2 first, Vector2 second)
    {
        return ((double)first.X * second.Y) - ((double)first.Y * second.X);
    }
}
