using System;
using System.Numerics;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Extensions.Foliage.Plants;

namespace Straylight.Extensions.Foliage.Growing;

/// <summary>
/// Writes a grown plant as meshes: itself in four levels of detail, each with less wood and fewer, larger clumps; the solids that throw
/// its shadow, which lie inside the drawn crown so its lit side stays lit; and the stump it leaves.
/// </summary>
internal static class PlantMesher
{
    public const int Levels = 4;

    /// <summary>How many meshes throw an individual's shadow through the year: with all its leaves, half of them, and none.</summary>
    public const int ShadowSteps = 3;

    /// <summary>A clump card's uv stands this far inside its tile, so neighbours never bleed in and its corner is told by its uv.</summary>
    private const float TileMargin = 0.01f;

    /// <summary>How near the middle of a branch its flat sides come, as a share of its radius; the wood of a shadow lies within.</summary>
    private const float FlatSides = 0.92f;
    private const float ShadowInset = 0.9f;

    public static void Build(PlantFile file, PlantSkeleton skeleton, in PlantLook look, PlantMesh mesh)
    {
        mesh.Clear();
        for (int level = 0; level < Levels; level++)
        {
            AddWood(file, skeleton, level, 1, mesh);
            mesh.EndPart(PlantMesh.Bark, file.BarkColor, look.Bark);
            int clumps = CountClumps(skeleton.ClumpCount, level);
            float growth = GetGrowth(level);
            int blossom = (int)((long)skeleton.BlossomCount * clumps / Math.Max(skeleton.ClumpCount, 1));
            AddClumps(skeleton, blossom, clumps, growth, mesh);
            mesh.EndPart(PlantMesh.Leaf, file.LeafColor, look.Leaf);
            AddClumps(skeleton, 0, blossom, growth, mesh);
            mesh.EndPart(PlantMesh.Blossom, file.BlossomColor, look.Blossom);
            mesh.EndLevel();
        }
    }

    /// <summary>What throws the shadow at a step: solids for the leaves still on, and finer wood once none hide it.</summary>
    public static void BuildShadow(PlantFile file, PlantSkeleton skeleton, int step, PlantMesh mesh)
    {
        mesh.Clear();
        int wood = 2;
        if (step == ShadowSteps - 1)
        {
            wood = 1;
        }

        AddWood(file, skeleton, wood, ShadowInset, mesh);
        mesh.EndPart(PlantMesh.Bark, file.BarkColor, default);
        float left = 1 - step / (ShadowSteps - 1f);
        int solids = (int)MathF.Ceiling(skeleton.ClumpCount * file.ShadowDensity * left);
        for (int i = 0; i < solids; i++)
        {
            Vector3 middle = skeleton.ClumpCenter[i] - skeleton.ClumpNormal[i] * (0.5f * skeleton.ClumpSide[i]);
            VertexSway sway = new VertexSway(skeleton.ClumpWeight[i], skeleton.ClumpPhase[i], 0, 1);
            AddSolid(middle, 0.55f * skeleton.ClumpSide[i], sway, mesh);
        }

        mesh.EndPart(PlantMesh.Leaf, file.LeafColor * 0.7f, default);
        mesh.EndLevel();
    }

    /// <summary>The trunk's foot up to the file's stump, with a flat cut on top.</summary>
    public static void BuildStump(PlantFile file, PlantSkeleton skeleton, in PlantLook look, PlantMesh mesh)
    {
        mesh.Clear();
        VertexSway still = new VertexSway(0, 0, 0, 1);
        int sides = file.Orders[0].Sides;
        float length = MathF.Max(skeleton.BranchLength[0], 0.01f);
        int before = -1;
        Vector3 top = Vector3.Zero;
        for (int row = 0; row <= 3; row++)
        {
            Vector3 position;
            Quaternion turn;
            float radius;
            float share = file.Stump * row / 3 / length;
            skeleton.Follow(0, share, out position, out turn, out radius);
            int ring = AddRing(position, turn, radius, sides, share * length, Turns(file.Orders[0].Radius), still, mesh);
            if (before >= 0)
            {
                Bridge(before, ring, sides, mesh);
            }

            before = ring;
            top = position;
        }

        int middle = mesh.AddVertex(top, Vector3.UnitY, new Vector2(0.5f, 0.5f), still);
        int first = mesh.VertexCount;
        for (int i = 0; i < sides; i++)
        {
            Vector3 corner = mesh.Positions[before + i];
            Vector2 uv = new Vector2(0.5f + 0.4f * MathF.Cos(MathF.Tau * i / sides), 0.5f + 0.4f * MathF.Sin(MathF.Tau * i / sides));
            mesh.AddVertex(corner, Vector3.UnitY, uv, still);
        }

        for (int i = 0; i < sides; i++)
        {
            mesh.AddTriangle(middle, first + i, first + (i + 1) % sides);
        }

        mesh.EndPart(PlantMesh.Bark, file.BarkColor * 1.3f, look.Bark);
        mesh.EndLevel();
    }

    public static int CountClumps(int clumps, int level)
    {
        switch (level)
        {
            case 0:
                return clumps;
            case 1:
                return (clumps + 1) / 2;
            case 2:
                return (clumps + 3) / 4;
            default:
                return Math.Min(Math.Max(clumps / 10, 6), clumps);
        }
    }

    private static float GetGrowth(int level)
    {
        switch (level)
        {
            case 0:
                return 1;
            case 1:
                return 1.3f;
            case 2:
                return 1.7f;
            default:
                return 2.4f;
        }
    }

    private static void AddWood(PlantFile file, PlantSkeleton skeleton, int level, float inset, PlantMesh mesh)
    {
        for (int branch = 0; branch < skeleton.BranchCount; branch++)
        {
            int order = skeleton.BranchOrder[branch];
            int sides = file.Orders[order].Sides;
            int stride = 1;
            switch (level)
            {
                case 0:
                    break;
                case 1:
                    sides = Math.Max(sides * 3 / 4, 3);
                    stride = 2;
                    if (order == 3)
                    {
                        continue;
                    }

                    break;
                case 2:
                    sides = 4 - Math.Min(order, 1);
                    stride = 3;
                    if (order > 1)
                    {
                        continue;
                    }

                    break;
                default:
                    sides = 3;
                    stride = 100;
                    if (order > 0)
                    {
                        continue;
                    }

                    break;
            }

            AddBranch(skeleton, branch, sides, stride, inset, mesh);
        }
    }

    private static void AddBranch(PlantSkeleton skeleton, int branch, int sides, int stride, float inset, PlantMesh mesh)
    {
        int first = skeleton.BranchFirstRing[branch];
        int last = skeleton.BranchRings[branch] - 1;
        int turns = Turns(skeleton.RingRadius[first]);
        int before = -1;
        int ring = 0;
        while (true)
        {
            float share = (float)ring / last;
            float weight = float.Lerp(skeleton.BranchFootWeight[branch], skeleton.BranchTipWeight[branch], share);
            VertexSway sway = new VertexSway(weight, skeleton.BranchPhase[branch], 0, 1);
            int row = first + ring;
            float along = share * skeleton.BranchLength[branch];
            int added = AddRing(skeleton.RingPosition[row], skeleton.RingTurn[row], inset * skeleton.RingRadius[row], sides, along, turns, sway, mesh);
            if (before >= 0)
            {
                Bridge(before, added, sides, mesh);
            }

            if (ring == last)
            {
                return;
            }

            before = added;
            int next = Math.Min(ring + stride, last);
            while (inset < 1 && next > ring + 1 && LeavesTheWood(skeleton, row, first + next, inset))
            {
                next--;
            }

            ring = next;
        }
    }

    // Whether the straight piece between two rings comes out of the wood at a ring between them, as where a foot flares or a branch bends.
    private static bool LeavesTheWood(PlantSkeleton skeleton, int from, int to, float inset)
    {
        for (int ring = from + 1; ring < to; ring++)
        {
            float share = (float)(ring - from) / (to - from);
            Vector3 middle = Vector3.Lerp(skeleton.RingPosition[from], skeleton.RingPosition[to], share);
            float radius = inset * float.Lerp(skeleton.RingRadius[from], skeleton.RingRadius[to], share);
            if (Vector3.Distance(middle, skeleton.RingPosition[ring]) + radius > FlatSides * skeleton.RingRadius[ring])
            {
                return true;
            }
        }

        return false;
    }

    private static int Turns(float radius)
    {
        return Math.Max((int)MathF.Round(2 * MathF.Tau * radius), 1);
    }

    private static int AddRing(Vector3 position, Quaternion turn, float radius, int sides, float along, int turns, VertexSway sway, PlantMesh mesh)
    {
        int first = mesh.VertexCount;
        for (int i = 0; i <= sides; i++)
        {
            float bearing = MathF.Tau * i / sides;
            Vector3 normal = Vector3.Transform(new Vector3(MathF.Cos(bearing), 0, MathF.Sin(bearing)), turn);
            mesh.AddVertex(position + normal * radius, normal, new Vector2((float)i / sides * turns, along), sway);
        }

        return first;
    }

    // The band of triangles between two rings, clockwise from outside.
    private static void Bridge(int lower, int upper, int sides, PlantMesh mesh)
    {
        for (int i = 0; i < sides; i++)
        {
            mesh.AddTriangle(lower + i, lower + i + 1, upper + i + 1);
            mesh.AddTriangle(lower + i, upper + i + 1, upper + i);
        }
    }

    private static void AddClumps(PlantSkeleton skeleton, int first, int end, float growth, PlantMesh mesh)
    {
        for (int i = first; i < end; i++)
        {
            Vector3 normal = skeleton.ClumpNormal[i];
            Vector3 side = Vector3.UnitX;
            if (MathF.Abs(normal.Y) <= 0.999f)
            {
                side = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, normal));
            }

            Vector3 up = Vector3.Cross(normal, side);
            float half = skeleton.ClumpSide[i] * growth / 2;
            int tile = skeleton.ClumpTile[i];
            VertexSway sway = new VertexSway(skeleton.ClumpWeight[i], skeleton.ClumpPhase[i], half, skeleton.ClumpShade[i]);

            // The shader takes the corners back to the middle by the half side as it was packed.
            half = sway.Half / 255f * VertexSway.MostHalf;
            AddCard(skeleton.ClumpCenter[i], side * half, up * half, normal, tile, sway, mesh);
        }
    }

    /// <summary>A card about its middle with a tile of the painted picture on it, two tiles by two.</summary>
    internal static void AddCard(Vector3 center, Vector3 side, Vector3 up, Vector3 normal, int tile, VertexSway sway, PlantMesh mesh)
    {
        float left = (tile & 1) * 0.5f + TileMargin;
        float right = left + 0.5f - 2 * TileMargin;
        float top = (tile >> 1) * 0.5f + TileMargin;
        float bottom = top + 0.5f - 2 * TileMargin;
        int first = mesh.AddVertex(center - side + up, normal, new Vector2(left, top), sway);
        mesh.AddVertex(center + side + up, normal, new Vector2(right, top), sway);
        mesh.AddVertex(center + side - up, normal, new Vector2(right, bottom), sway);
        mesh.AddVertex(center - side - up, normal, new Vector2(left, bottom), sway);
        mesh.AddTriangle(first, first + 1, first + 2);
        mesh.AddTriangle(first, first + 2, first + 3);
    }

    // Eight triangles about a point.
    private static void AddSolid(Vector3 center, float radius, VertexSway sway, PlantMesh mesh)
    {
        int top = mesh.AddVertex(center + new Vector3(0, radius, 0), Vector3.UnitY, Vector2.Zero, sway);
        int bottom = mesh.AddVertex(center - new Vector3(0, radius, 0), -Vector3.UnitY, Vector2.Zero, sway);
        int first = mesh.VertexCount;
        for (int i = 0; i < 4; i++)
        {
            float bearing = MathF.Tau * (i + sway.Phase / 64f) / 4;
            Vector3 outward = new Vector3(MathF.Cos(bearing), 0, MathF.Sin(bearing));
            mesh.AddVertex(center + outward * radius, outward, Vector2.Zero, sway);
        }

        for (int i = 0; i < 4; i++)
        {
            int next = first + (i + 1) % 4;
            mesh.AddTriangle(first + i, next, top);
            mesh.AddTriangle(next, first + i, bottom);
        }
    }
}
