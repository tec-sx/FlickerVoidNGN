using System;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Foliage.Plants;

namespace Straylight.Extensions.Foliage.Growing;

/// <summary>
/// Grows a plant's wood from its file and a seed: each branch wanders along its rings and sends out the next order about it. The growth
/// is ez-tree's (D. Greenheck, MIT), with the crown's outline and the trunk's flare from Weber and Penn (1995). A branch draws one
/// number for its own chance from its parent, so a change to the twigs never reshapes the trunk.
/// </summary>
internal static class PlantGrower
{
    private const float GoldenAngle = 2.39996f;

    /// <summary>Grows the plant as high as its file says: once to learn how high its numbers reach, and once more to that measure.</summary>
    public static void Grow(PlantFile file, int variant, PlantSkeleton skeleton)
    {
        ulong seed = (ulong)(uint)file.Seed * 0x9E3779B97F4A7C15 + (ulong)variant * 0xD1B54A32D192ED03;
        float wanted = file.Height;
        if (file.Leaves.Clumps > 0)
        {
            wanted = MathF.Max(file.Height - 0.4f * file.Leaves.Size, 0.5f * file.Height);
        }

        float stretch = 1;
        for (int pass = 0; pass < 3; pass++)
        {
            skeleton.Clear();
            GrowTrunk(file, seed, stretch, skeleton);
            float reached = 0.01f;
            for (int i = 0; i < skeleton.RingCount; i++)
            {
                reached = MathF.Max(reached, skeleton.RingPosition[i].Y);
            }

            stretch *= wanted / reached;
        }

        ClumpHanger.Hang(file, seed ^ 0xA5A5A5A5A5A5A5A5, skeleton);
    }

    /// <summary>The share of its full length a limb has, from 1 at the lowest to 0 at the top of the crown.</summary>
    public static float Envelope(CrownShapeType shape, float share)
    {
        switch (shape)
        {
            case CrownShapeType.Cone:
                return 0.2f + 0.8f * share;
            case CrownShapeType.Hemisphere:
                return 0.2f + 0.8f * MathF.Sin(MathF.PI * share / 2);
            case CrownShapeType.Cylinder:
                return 1;
            case CrownShapeType.Taper:
                return 0.5f + 0.5f * share;
            case CrownShapeType.Flame:
                if (share <= 0.7f)
                {
                    return MathF.Max(share / 0.7f, 0.15f);
                }

                return MathF.Max((1 - share) / 0.3f, 0.15f);
            case CrownShapeType.InverseCone:
                return 1 - 0.8f * share;
            default:
                return 0.2f + 0.8f * MathF.Sin(MathF.PI * share);
        }
    }

    private static void GrowTrunk(PlantFile file, ulong seed, float stretch, PlantSkeleton skeleton)
    {
        SeededRandom random = new SeededRandom(seed);
        float bearing = random.NextSingle() * MathF.Tau;
        Vector3 axis = new Vector3(MathF.Cos(bearing), 0, MathF.Sin(bearing));
        if (file.OnWall)
        {
            axis = Vector3.UnitZ;
        }

        Quaternion turn = Quaternion.CreateFromAxisAngle(axis, file.Lean);
        ulong own = random.NextUInt64();
        float length = file.Orders[0].Length * file.Height * stretch;
        GrowBranch(file, 0, -1, Vector3.Zero, turn, length, file.Orders[0].Radius, 0, 0, own, skeleton);
    }

    private static void GrowBranch(PlantFile file, int order, int limb, Vector3 position, Quaternion turn, float length, float radius, float weight, float phase, ulong seed, PlantSkeleton skeleton)
    {
        SeededRandom random = new SeededRandom(seed);
        ref BranchLevel own = ref file.Orders[order];
        float tipWeight = weight;
        if (order > 0)
        {
            tipWeight = weight + (1 - weight) * 0.6f;
        }

        if (file.OnWall)
        {
            turn = Flatten(turn);
        }

        int branch = skeleton.AddBranch(order, limb, length, weight, tipWeight, phase);
        float trunkRadius = file.Orders[0].Radius;
        for (int i = 0; i <= own.Sections; i++)
        {
            float share = (float)i / own.Sections;
            float thick = MathF.Max(radius * (1 - own.Taper * share), 0.002f);
            float flared = thick;
            if (order == 0)
            {
                flared *= 1 + file.Flare * (MathF.Pow(100, MathF.Max(0, 1 - 8 * share)) - 1) / 100;
            }

            skeleton.AddRing(branch, position, turn, flared);
            Vector3 along = Vector3.Transform(Vector3.UnitY, turn);
            position += along * (length / own.Sections);
            turn = Wander(file, turn, own.Gnarl * Math.Clamp(1 / MathF.Sqrt(thick / trunkRadius), 1, 3), thick, order, ref random);
        }

        if (order + 1 >= file.OrderCount)
        {
            return;
        }

        ref BranchLevel next = ref file.Orders[order + 1];
        float turned = random.NextSingle() * MathF.Tau;
        for (int k = 0; k < next.Count; k++)
        {
            float at = next.Start + (1 - next.Start) * (k + random.NextSingle()) / next.Count;
            float bearing = turned + k * GoldenAngle + (random.NextSingle() - 0.5f) * 0.7f;
            float tilt = float.DegreesToRadians(next.Angle) * (1 + (random.NextSingle() - 0.5f) * 0.3f);
            ulong childSeed = random.NextUInt64();
            Vector3 foot;
            Quaternion parent;
            float thick;
            skeleton.Follow(branch, at, out foot, out parent, out thick);
            Quaternion child = parent * Quaternion.CreateFromAxisAngle(Vector3.UnitY, bearing) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, tilt);
            float childLength = next.Length * length * (1 - 0.6f * at);
            int childLimb = limb;
            float childPhase = phase + 0.13f * random.NextSingle();
            if (order == 0)
            {
                float height = (at - next.Start) / (1 - next.Start);
                childLength = next.Length * length * Envelope(file.Crown, 1 - height);
                childLimb = k;
                childPhase = random.NextSingle();
            }

            float childRadius = MathF.Min(next.Radius, 0.95f) * thick;
            float childWeight = float.Lerp(weight, tipWeight, at);
            GrowBranch(file, order + 1, childLimb, foot, child, childLength, childRadius, childWeight, childPhase, childSeed, skeleton);
        }

        if (file.Tips)
        {
            ulong tipSeed = random.NextUInt64();
            float tipPhase = phase + 0.13f * random.NextSingle();
            int tipLimb = limb;
            if (order == 0)
            {
                tipLimb = next.Count;
            }

            int end = skeleton.BranchFirstRing[branch] + own.Sections;
            GrowBranch(file, order + 1, tipLimb, skeleton.RingPosition[end], skeleton.RingTurn[end], next.Length * length * 0.6f, skeleton.RingRadius[end], tipWeight, tipPhase, tipSeed, skeleton);
        }
    }

    private static Quaternion Wander(PlantFile file, Quaternion turn, float wander, float thick, int order, ref SeededRandom random)
    {
        float pitch = (random.NextSingle() * 2 - 1) * wander;
        float roll = (random.NextSingle() * 2 - 1) * wander;
        Quaternion wandered = turn * Quaternion.CreateFromAxisAngle(Vector3.UnitX, pitch) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, roll);
        Vector3 along = Vector3.Transform(Vector3.UnitY, wandered);
        if (order > 0 && file.Pull != 0)
        {
            Vector3 toward = new Vector3(0, MathF.Sign(file.Pull), 0);
            float bent = MathF.Min(MathF.Abs(file.Pull) * 0.2f * MathF.Sqrt(file.Orders[0].Radius / thick), 0.35f);
            float apart = MathF.Acos(Math.Clamp(Vector3.Dot(along, toward), -1, 1));
            Vector3 axis = Vector3.Cross(along, toward);
            if (axis.LengthSquared() > 1e-6f)
            {
                axis = Vector3.Normalize(axis);
                wandered = Quaternion.CreateFromAxisAngle(axis, MathF.Min(bent, apart)) * wandered;
            }
        }

        if (file.OnWall)
        {
            wandered = Flatten(wandered);
        }

        return Quaternion.Normalize(wandered);
    }

    // The same way within the wall's plane.
    private static Quaternion Flatten(Quaternion turn)
    {
        Vector3 along = Vector3.Transform(Vector3.UnitY, turn);
        return Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.Atan2(-along.X, along.Y));
    }
}
