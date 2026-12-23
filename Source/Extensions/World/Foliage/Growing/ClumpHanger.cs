using System;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Foliage.Plants;

namespace Straylight.Extensions.Foliage.Growing;

/// <summary>
/// Hangs the leaves on the grown wood the way a painter lays a crown in: the limbs' twigs tell where its few masses are and how large,
/// and the clumps stand on the masses' outsides, each lit by its place on them. A plant of no masses has one, round its trunk, in the
/// crown's outline; one that grows on a wall has its clumps along its twigs. Clumps come in an even sequence, so the first of them
/// are always an even share of the crown.
/// </summary>
internal static class ClumpHanger
{
    // Two steps that spread points evenly however many there are (the plastic number's, M. Roberts 2018).
    private const float FirstStep = 0.7548777f;
    private const float SecondStep = 0.5698403f;

    // How dark a card must be to take the painting's darker tiles.
    private const float DarkTile = 0.6f;

    public static void Hang(PlantFile file, ulong seed, PlantSkeleton skeleton)
    {
        int count = file.Leaves.Clumps;
        if (count == 0)
        {
            return;
        }

        skeleton.HoldClumps(count);
        SeededRandom random = new SeededRandom(seed);
        FindMasses(file, skeleton);
        if (file.OnWall)
        {
            HangOnWall(file, skeleton, ref random);
        }
        else if (file.Leaves.Masses == 0)
        {
            HangRoundTrunk(file, skeleton, ref random);
        }
        else
        {
            HangOnMasses(file, skeleton, ref random);
        }

        skeleton.ClumpCount = count;
        skeleton.BlossomCount = (int)MathF.Round(count * file.Leaves.Blossom);
    }

    // Each limb's twigs are a mass; the two nearest become one until there are as few as the file asks for.
    private static void FindMasses(PlantFile file, PlantSkeleton skeleton)
    {
        int limbs = file.Orders[1].Count + 1;
        Span<int> held = stackalloc int[limbs];
        Span<Vector3> sums = stackalloc Vector3[limbs];
        Span<Vector3> squares = stackalloc Vector3[limbs];
        held.Clear();
        sums.Clear();
        squares.Clear();
        int order = file.OrderCount - 1;
        for (int i = 0; i < skeleton.BranchCount; i++)
        {
            if (skeleton.BranchOrder[i] != order)
            {
                continue;
            }

            int limb = Math.Max(skeleton.BranchLimb[i], 0);
            int first = skeleton.BranchFirstRing[i];
            for (int ring = first + 1; ring < first + skeleton.BranchRings[i]; ring++)
            {
                Vector3 position = skeleton.RingPosition[ring];
                held[limb]++;
                sums[limb] += position;
                squares[limb] += position * position;
            }
        }

        int masses = 0;
        for (int i = 0; i < limbs; i++)
        {
            if (held[i] > 0)
            {
                held[masses] = held[i];
                sums[masses] = sums[i];
                squares[masses] = squares[i];
                masses++;
            }
        }

        int wanted = Math.Max(file.Leaves.Masses, 1);
        while (masses > wanted)
        {
            int first = 0;
            int second = 1;
            float nearest = float.MaxValue;
            for (int a = 0; a < masses; a++)
            {
                for (int b = a + 1; b < masses; b++)
                {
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
            squares[first] += squares[second];
            masses--;
            held[second] = held[masses];
            sums[second] = sums[masses];
            squares[second] = squares[masses];
        }

        for (int i = 0; i < masses; i++)
        {
            Vector3 center = sums[i] / held[i];
            Vector3 spread = Vector3.SquareRoot(Vector3.Max(squares[i] / held[i] - center * center, Vector3.Zero));
            Vector3 half = 1.6f * spread + new Vector3(0.2f * file.Leaves.Size);
            float widest = MathF.Max(half.X, MathF.Max(half.Y, half.Z));
            skeleton.MassCenter[i] = center;
            skeleton.MassHalf[i] = Vector3.Max(half, new Vector3(widest * 0.72f));
        }

        skeleton.MassCount = masses;
        if (masses > 1)
        {
            DrawTogether(skeleton);
        }
    }

    // The masses stand a little nearer to each other than their limbs do, about one more in the middle, so they are one crown.
    private static void DrawTogether(PlantSkeleton skeleton)
    {
        int masses = skeleton.MassCount;
        Vector3 least = new Vector3(float.MaxValue);
        Vector3 most = new Vector3(float.MinValue);
        for (int i = 0; i < masses; i++)
        {
            least = Vector3.Min(least, skeleton.MassCenter[i] - skeleton.MassHalf[i]);
            most = Vector3.Max(most, skeleton.MassCenter[i] + skeleton.MassHalf[i]);
        }

        Vector3 middle = (least + most) / 2;
        for (int i = 0; i < masses; i++)
        {
            Vector3 together = Vector3.Lerp(skeleton.MassCenter[i], middle, 0.2f);
            skeleton.MassCenter[i] = together;
        }

        skeleton.MassCenter[masses] = middle + new Vector3(0, 0.06f * (most.Y - least.Y), 0);
        skeleton.MassHalf[masses] = (most - least) * new Vector3(0.31f, 0.36f, 0.31f);
        skeleton.MassCount = masses + 1;
    }

    private static void HangOnMasses(PlantFile file, PlantSkeleton skeleton, ref SeededRandom random)
    {
        int masses = skeleton.MassCount;
        Span<float> areas = stackalloc float[masses];
        Span<int> tried = stackalloc int[masses];
        Span<int> hung = stackalloc int[masses];
        tried.Clear();
        hung.Clear();
        float whole = 0;
        float least = float.MaxValue;
        float most = float.MinValue;
        for (int i = 0; i < masses; i++)
        {
            Vector3 half = skeleton.MassHalf[i];
            areas[i] = MathF.Pow(half.X * half.Y * half.Z, 2f / 3);
            whole += areas[i];
            least = MathF.Min(least, skeleton.MassCenter[i].Y - half.Y);
            most = MathF.Max(most, skeleton.MassCenter[i].Y + half.Y);
        }

        for (int clump = 0; clump < file.Leaves.Clumps; clump++)
        {
            // The mass that is furthest behind its share of the clumps so far.
            int mass = 0;
            float behind = float.MinValue;
            for (int i = 0; i < masses; i++)
            {
                float owed = areas[i] / whole * (clump + 1) - hung[i];
                if (owed > behind)
                {
                    behind = owed;
                    mass = i;
                }
            }

            hung[mass]++;
            Vector3 center = Vector3.Zero;
            Vector3 onMass = Vector3.UnitY;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                int step = tried[mass];
                tried[mass]++;
                float up = float.Lerp(-0.8f, 1, Fraction(step * FirstStep + 0.13f * mass));
                float bearing = MathF.Tau * Fraction(step * SecondStep + 0.37f * mass);
                float flat = MathF.Sqrt(1 - up * up);
                onMass = new Vector3(flat * MathF.Cos(bearing), up, flat * MathF.Sin(bearing));
                float depth = 1.08f - 0.3f * random.NextSingle();
                center = skeleton.MassCenter[mass] + onMass * skeleton.MassHalf[mass] * depth;
                if (!IsInsideAnother(skeleton, mass, center))
                {
                    break;
                }
            }

            // Its mass's own roundness with a little of the whole crown's, lit from above rather than below.
            Vector3 normal = Vector3.Normalize(onMass / skeleton.MassHalf[mass]) + new Vector3(0, 0.25f, 0);
            float low = Math.Clamp(0.5f + 0.5f * onMass.Y, 0, 1);
            float height = Math.Clamp((center.Y - least) / (most - least), 0, 1);
            float shade = float.Lerp(1 - file.Leaves.Shade, 1, MathF.Pow(low, 0.7f)) * float.Lerp(0.75f, 1, height);
            Hang(file, skeleton, clump, center, normal, shade, ref random);
        }
    }

    private static bool IsInsideAnother(PlantSkeleton skeleton, int mass, Vector3 point)
    {
        for (int i = 0; i < skeleton.MassCount; i++)
        {
            Vector3 within = (point - skeleton.MassCenter[i]) / skeleton.MassHalf[i];
            if (i != mass && within.LengthSquared() < 0.6f)
            {
                return true;
            }
        }

        return false;
    }

    // Round the trunk in the crown's outline, as many at each height as it is wide there; a cone's outline steps in and out in tiers.
    private static void HangRoundTrunk(PlantFile file, PlantSkeleton skeleton, ref SeededRandom random)
    {
        const int Slices = 32;
        Vector3 center = skeleton.MassCenter[0];
        float top = 0;
        float reach = 0;
        int samples = 0;
        float bottom = file.Orders[0].Length * file.Orders[1].Start * file.Height;
        for (int i = 0; i < skeleton.RingCount; i++)
        {
            top = MathF.Max(top, skeleton.RingPosition[i].Y);
        }

        for (int i = 0; i < skeleton.BranchCount; i++)
        {
            int last = skeleton.BranchFirstRing[i] + skeleton.BranchRings[i] - 1;
            Vector3 tip = skeleton.RingPosition[last];
            if (skeleton.BranchOrder[i] == 1)
            {
                float height = Math.Clamp((tip.Y - bottom) / (top - bottom), 0, 1);
                float away = new Vector2(tip.X, tip.Z).Length();
                reach += away / PlantGrower.Envelope(file.Crown, 1 - height);
                samples++;
                bottom = MathF.Min(bottom, MathF.Max(tip.Y, 0.05f * file.Height));
            }
        }

        reach = 1.05f * reach / Math.Max(samples, 1);
        Span<float> below = stackalloc float[Slices + 1];
        below[0] = 0;
        for (int i = 0; i < Slices; i++)
        {
            float height = (i + 0.5f) / Slices;
            below[i + 1] = below[i] + PlantGrower.Envelope(file.Crown, 1 - height) + 0.05f;
        }

        int trunkRings = skeleton.BranchRings[0];
        for (int clump = 0; clump < file.Leaves.Clumps; clump++)
        {
            float place = Fraction(clump * FirstStep) * below[Slices];
            int slice = 0;
            while (slice < Slices - 1 && below[slice + 1] < place)
            {
                slice++;
            }

            float height = (slice + (place - below[slice]) / (below[slice + 1] - below[slice])) / Slices;
            float wide = reach * PlantGrower.Envelope(file.Crown, 1 - height);
            float shade = 1;
            if (file.Crown == CrownShapeType.Cone)
            {
                float tier = Fraction(height * 8.5f);
                wide = reach * (1.04f - height) * (1.05f - 0.4f * tier);
                shade = 0.62f + 0.38f * (1 - tier);
            }

            float depth = 1 - 0.35f * random.NextSingle() * random.NextSingle();
            float bearing = MathF.Tau * Fraction(clump * SecondStep);
            Vector3 outward = new Vector3(MathF.Cos(bearing), 0, MathF.Sin(bearing));
            float y = float.Lerp(bottom, top, height);
            float along = Math.Clamp(y / top, 0, 1) * (trunkRings - 1);
            int ring = Math.Min((int)along, trunkRings - 2);
            Vector3 axis = Vector3.Lerp(skeleton.RingPosition[ring], skeleton.RingPosition[ring + 1], along - ring);
            axis = Vector3.Lerp(axis, center, 0.3f);
            axis.Y = y;
            Vector3 position = axis + outward * (wide * depth);
            float steep = 0.45f;
            if (file.Crown == CrownShapeType.Hemisphere)
            {
                steep = 0.2f + 1.4f * height;
            }

            shade *= float.Lerp(1 - file.Leaves.Shade * 0.7f, 1, height) * (1 - file.Leaves.Shade * 1.5f * (1 - depth));
            Vector3 normal = outward + new Vector3(0, steep, 0);
            Hang(file, skeleton, clump, position, normal, shade, ref random);
        }

    }

    private static void HangOnWall(PlantFile file, PlantSkeleton skeleton, ref SeededRandom random)
    {
        int order = file.OrderCount - 1;
        float reach = MathF.Max(skeleton.MassHalf[0].X, 0.01f);
        for (int clump = 0; clump < file.Leaves.Clumps; clump++)
        {
            int branch = (int)(Fraction(clump * FirstStep) * skeleton.BranchCount);
            while (skeleton.BranchOrder[branch] != order)
            {
                branch = (branch + 1) % skeleton.BranchCount;
            }

            float share = float.Lerp(file.Leaves.Start, 1, Fraction(clump * SecondStep));
            Vector3 position;
            Quaternion turn;
            float radius;
            skeleton.Follow(branch, share, out position, out turn, out radius);
            float side = (random.NextSingle() * 2 - 1) * file.Leaves.Spread * file.Leaves.Size;
            float up = (random.NextSingle() * 2 - 1) * file.Leaves.Spread * file.Leaves.Size;
            float away = random.NextSingle();
            position = new Vector3(position.X + side, position.Y + up, 0.03f + 0.09f * away);
            Vector3 normal = new Vector3(0.4f * (position.X - skeleton.MassCenter[0].X) / reach, 0.4f, 1);
            float shade = float.Lerp(1 - file.Leaves.Shade, 1, away);
            Hang(file, skeleton, clump, position, normal, shade, ref random);
        }
    }

    // A clump goes along with the twig nearest to it.
    private static void Hang(PlantFile file, PlantSkeleton skeleton, int clump, Vector3 center, Vector3 normal, float shade, ref SeededRandom random)
    {
        int nearest = 0;
        float least = float.MaxValue;
        for (int i = 0; i < skeleton.BranchCount; i++)
        {
            int last = skeleton.BranchFirstRing[i] + skeleton.BranchRings[i] - 1;
            float apart = Vector3.DistanceSquared(skeleton.RingPosition[last], center);
            if (apart < least)
            {
                least = apart;
                nearest = i;
            }
        }

        skeleton.ClumpCenter[clump] = center;
        skeleton.ClumpNormal[clump] = Vector3.Normalize(normal);
        skeleton.ClumpSide[clump] = file.Leaves.Size * (1 + file.Leaves.SizeVary * (random.NextSingle() * 2 - 1));
        skeleton.ClumpShade[clump] = shade;
        skeleton.ClumpWeight[clump] = skeleton.BranchTipWeight[nearest];
        skeleton.ClumpPhase[clump] = skeleton.BranchPhase[nearest] + 0.05f * random.NextSingle();
        skeleton.ClumpTile[clump] = (byte)random.Next(0, 2);
        if (shade < DarkTile)
        {
            skeleton.ClumpTile[clump] += 2;
        }
    }

    private static float Fraction(float value)
    {
        return value - MathF.Floor(value);
    }
}
