using System;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Foliage.Plants;

namespace Straylight.Extensions.Foliage.Growing;

/// <summary>
/// Hangs the leaves on the grown wood: painted clumps along the last order of branches, gathered into the few masses a painter would
/// lay the crown in, each clump turned and shaded as its place on its mass.
/// </summary>
internal static class ClumpHanger
{
    public static void Hang(PlantFile file, ulong seed, PlantSkeleton skeleton)
    {
        int count = file.Leaves.Clumps;
        if (count == 0)
        {
            return;
        }

        skeleton.HoldClumps(count);
        SeededRandom random = new SeededRandom(seed);
        int order = file.OrderCount - 1;
        float whole = 0;
        for (int i = 0; i < skeleton.BranchCount; i++)
        {
            if (skeleton.BranchOrder[i] == order)
            {
                whole += skeleton.BranchLength[i];
            }
        }

        // The clumps in the order of their rank take places along all the twigs by a stride that visits each once, evenly.
        int stride = FindStride(count);
        for (int rank = 0; rank < count; rank++)
        {
            int place = (int)((long)rank * stride % count);
            float along = (place + random.NextSingle()) / count * whole;
            int branch = 0;
            for (int i = 0; i < skeleton.BranchCount; i++)
            {
                if (skeleton.BranchOrder[i] != order)
                {
                    continue;
                }

                branch = i;
                if (along <= skeleton.BranchLength[i])
                {
                    break;
                }

                along -= skeleton.BranchLength[i];
            }

            float share = file.Leaves.Start + (1 - file.Leaves.Start) * Math.Clamp(along / skeleton.BranchLength[branch], 0, 1);
            HangOne(file, skeleton, rank, branch, share, ref random);
        }

        skeleton.ClumpCount = count;
        skeleton.BlossomCount = (int)MathF.Round(count * file.Leaves.Blossom);
        GatherMasses(file, skeleton);
        TurnAndShade(file, skeleton);
    }

    private static int FindStride(int count)
    {
        int stride = Math.Max((int)(count * 0.618034f), 1);
        while (GreatestDivisor(stride, count) != 1)
        {
            stride++;
        }

        return stride;
    }

    private static int GreatestDivisor(int a, int b)
    {
        while (b != 0)
        {
            int rest = a % b;
            a = b;
            b = rest;
        }

        return a;
    }

    private static void HangOne(PlantFile file, PlantSkeleton skeleton, int clump, int branch, float share, ref SeededRandom random)
    {
        Vector3 position;
        Quaternion turn;
        float radius;
        skeleton.Follow(branch, share, out position, out turn, out radius);
        float side = file.Leaves.Size * (1 + file.Leaves.SizeVary * (random.NextSingle() * 2 - 1));
        float up = random.NextSingle() * 2 - 1;
        float bearing = random.NextSingle() * MathF.Tau;
        float flat = MathF.Sqrt(1 - up * up);
        Vector3 away = new Vector3(flat * MathF.Cos(bearing), up, flat * MathF.Sin(bearing));
        Vector3 outward = new Vector3(position.X, 0, position.Z);
        if (outward.LengthSquared() > 1e-4f)
        {
            away = Vector3.Normalize(away + Vector3.Normalize(outward));
        }

        if (file.OnWall)
        {
            away = new Vector3(away.X, away.Y, 0);
            position.Z = 0.03f + 0.09f * random.NextSingle();
        }

        skeleton.ClumpCenter[clump] = position + away * (file.Leaves.Spread * side);
        skeleton.ClumpSide[clump] = side;
        skeleton.ClumpWeight[clump] = float.Lerp(skeleton.BranchFootWeight[branch], skeleton.BranchTipWeight[branch], share);
        skeleton.ClumpPhase[clump] = skeleton.BranchPhase[branch] + 0.05f * random.NextSingle();
        skeleton.ClumpTile[clump] = (byte)random.Next(0, 2);
        skeleton.ClumpMass[clump] = Math.Max(skeleton.BranchLimb[branch], 0);
    }

    // Each limb's clumps are a mass; the two nearest become one until there are as few as the file asks for.
    private static void GatherMasses(PlantFile file, PlantSkeleton skeleton)
    {
        int limbs = file.Orders[1].Count + 1;
        Span<int> held = stackalloc int[limbs];
        Span<Vector3> sums = stackalloc Vector3[limbs];
        held.Clear();
        sums.Clear();
        int masses = 0;
        for (int i = 0; i < skeleton.ClumpCount; i++)
        {
            int mass = skeleton.ClumpMass[i];
            if (held[mass] == 0)
            {
                masses++;
            }

            held[mass]++;
            sums[mass] += skeleton.ClumpCenter[i];
        }

        int wanted = Math.Max(file.Leaves.Masses, 1);
        while (masses > wanted)
        {
            int first = -1;
            int second = -1;
            float nearest = float.MaxValue;
            for (int a = 0; a < limbs; a++)
            {
                for (int b = a + 1; b < limbs; b++)
                {
                    if (held[a] == 0 || held[b] == 0)
                    {
                        continue;
                    }

                    float apart = Vector3.DistanceSquared(sums[a] / held[a], sums[b] / held[b]) * (held[a] + held[b]);
                    if (apart < nearest)
                    {
                        nearest = apart;
                        first = a;
                        second = b;
                    }
                }
            }

            held[first] += held[second];
            sums[first] += sums[second];
            held[second] = 0;
            masses--;
            for (int i = 0; i < skeleton.ClumpCount; i++)
            {
                if (skeleton.ClumpMass[i] == second)
                {
                    skeleton.ClumpMass[i] = first;
                }
            }
        }

        if (skeleton.MassCenter.Length < limbs)
        {
            Array.Resize(ref skeleton.MassCenter, limbs);
            Array.Resize(ref skeleton.MassRadius, limbs);
        }

        for (int i = 0; i < limbs; i++)
        {
            skeleton.MassCenter[i] = sums[i] / Math.Max(held[i], 1);
            skeleton.MassRadius[i] = 0.01f;
        }

        for (int i = 0; i < skeleton.ClumpCount; i++)
        {
            int mass = skeleton.ClumpMass[i];
            float far = Vector3.Distance(skeleton.ClumpCenter[i], skeleton.MassCenter[mass]);
            skeleton.MassRadius[mass] = MathF.Max(skeleton.MassRadius[mass], far);
        }

        skeleton.MassCount = limbs;
    }

    // Dark inside and below, light outside and on top, as a painter lays a crown in.
    private static void TurnAndShade(PlantFile file, PlantSkeleton skeleton)
    {
        Vector3 least = new Vector3(float.MaxValue);
        Vector3 most = new Vector3(float.MinValue);
        for (int i = 0; i < skeleton.ClumpCount; i++)
        {
            least = Vector3.Min(least, skeleton.ClumpCenter[i]);
            most = Vector3.Max(most, skeleton.ClumpCenter[i]);
        }

        Vector3 middle = (least + most) / 2;
        Vector3 half = Vector3.Max((most - least) / 2, new Vector3(0.01f));
        for (int i = 0; i < skeleton.ClumpCount; i++)
        {
            Vector3 center = skeleton.ClumpCenter[i];
            float height = (center.Y - least.Y) / (2 * half.Y);
            Vector3 onCrown = (center - middle) / half;
            float outside;
            Vector3 normal;
            if (file.OnWall)
            {
                normal = new Vector3(onCrown.X * 0.4f, 0.4f, 1);
                outside = 0.5f + 0.5f * MathF.Abs(onCrown.X);
            }
            else if (file.Leaves.Masses == 0)
            {
                // A spire is lit round its axis, and its rim at each height is its outside.
                Vector3 away = new Vector3(center.X, 0, center.Z);
                float reach = MathF.Max(half.X, half.Z) * PlantGrower.Envelope(file.Crown, 1 - height);
                outside = Math.Clamp(away.Length() / MathF.Max(reach, 0.01f), 0, 1);
                normal = away / MathF.Max(away.Length(), 0.01f) + new Vector3(0, 0.5f, 0);
            }
            else
            {
                int mass = skeleton.ClumpMass[i];
                Vector3 onMass = (center - skeleton.MassCenter[mass]) / skeleton.MassRadius[mass];
                outside = Math.Clamp(MathF.Max(onMass.Length(), onCrown.Length()), 0, 1);
                normal = onMass + 0.7f * onCrown + new Vector3(0, 0.35f, 0);
            }

            skeleton.ClumpNormal[i] = Vector3.Normalize(normal + new Vector3(0, 1e-3f, 0));
            float shade = float.Lerp(1 - file.Leaves.Shade, 1, outside) * float.Lerp(0.75f, 1, Math.Clamp(height, 0, 1));
            skeleton.ClumpShade[i] = shade;
            if (shade < 0.62f)
            {
                skeleton.ClumpTile[i] += 2;
            }
        }
    }
}
