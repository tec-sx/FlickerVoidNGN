using System;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Foliage.Plants;

namespace Straylight.Extensions.Foliage.Painting;

/// <summary>
/// Paints the pictures plants are drawn with, as grey values a part's colour tints, so one picture serves every plant of a stroke: dark
/// strokes first, then the middle value, then the light ones toward the upper left. Two tiles by two; for leaves the lower two are a
/// value darker, for the inside of a crown.
/// </summary>
internal static class PlantPainter
{
    public const int AtlasSize = PaintedTile.Size * 2;
    public const int BarkSize = 256;
    private const float Cutoff = 0.5f;

    /// <summary>Bytes a square picture takes with all its smaller levels, four a texel.</summary>
    public static int CountBytes(int size)
    {
        int bytes = 0;
        for (int side = size; side > 0; side /= 2)
        {
            bytes += side * side * 4;
        }

        return bytes;
    }

    public static void PaintAtlas(StrokeType stroke, bool heads, int seed, Span<byte> texels)
    {
        PaintedTile tile = new PaintedTile();
        for (int i = 0; i < 4; i++)
        {
            int pair = i;
            float tone = 1;
            if (stroke < StrokeType.Blade && !heads)
            {
                pair = i & 1;
                if (i > 1)
                {
                    tone = 0.8f;
                }
            }

            SeededRandom random = new SeededRandom((ulong)(uint)seed * 0x9E3779B97F4A7C15 + (ulong)pair * 0xD1B54A32D192ED03 + (ulong)stroke);
            tile.Clear();
            if (heads && stroke == StrokeType.Reed)
            {
                PaintPlume(tile, ref random);
            }
            else if (heads)
            {
                PaintFlower(tile, ref random);
            }
            else
            {
                PaintTile(stroke, tile, ref random);
            }

            Copy(tile, i, tone, texels);
        }

        WriteLevels(texels, AtlasSize);
    }

    /// <summary>Upright streaks in three soft values, the same at both edges, so it repeats.</summary>
    public static void PaintBark(int seed, Span<byte> texels)
    {
        for (int y = 0; y < BarkSize; y++)
        {
            for (int x = 0; x < BarkSize; x++)
            {
                float u = (float)x / BarkSize;
                float v = (float)y / BarkSize;
                float wander = Noise(u * 4, v * 4, 4, 4, seed) - 0.5f;
                float ridge = Noise(u * 14 + wander * 1.6f, v * 3, 14, 3, seed + 1);
                float fine = Noise(u * 40, v * 6, 40, 6, seed + 2);
                float furrow = MathF.Abs(ridge * 2 - 1);
                float value = 0.5f + 0.42f * Smooth(furrow, 0.05f, 0.45f) + 0.16f * (fine - 0.5f);
                byte grey = (byte)Math.Clamp((int)(value * 255), 0, 255);
                int texel = (y * BarkSize + x) * 4;
                texels[texel] = grey;
                texels[texel + 1] = grey;
                texels[texel + 2] = grey;
                texels[texel + 3] = 255;
            }
        }

        WriteLevels(texels, BarkSize);
    }

    private static void PaintTile(StrokeType stroke, PaintedTile tile, ref SeededRandom random)
    {
        switch (stroke)
        {
            case StrokeType.Pointed:
                PaintClump(tile, 48, 0.17f, 0.24f, 0.22f, 0.8f, 0.31f, ref random);
                break;
            case StrokeType.Needle:
                PaintBough(tile, ref random);
                break;
            case StrokeType.Frond:
                PaintStrands(tile, ref random);
                break;
            case StrokeType.Petal:
                PaintClump(tile, 60, 0.1f, 0.15f, 0.42f, 0.5f, 0.34f, ref random);
                break;
            case StrokeType.Blade:
                PaintBlades(tile, 15, 0.022f, 0.3f, ref random);
                break;
            case StrokeType.Reed:
                PaintBlades(tile, 9, 0.02f, 0.16f, ref random);
                break;
            default:
                PaintClump(tile, 36, 0.21f, 0.3f, 0.29f, 0.6f, 0.29f, ref random);
                break;
        }
    }

    // Leaves that point away from the middle, the later ones lighter and laid up and to the left, where the light comes from.
    private static void PaintClump(PaintedTile tile, int strokes, float shortest, float longest, float width, float roundness, float spread, ref SeededRandom random)
    {
        for (int i = 0; i < strokes; i++)
        {
            float layer = (float)i / strokes;
            float bearing = random.NextSingle() * MathF.Tau;
            float away = spread * MathF.Sqrt(random.NextSingle()) * (1.05f - 0.3f * layer);
            Vector2 middle = new Vector2(0.5f + away * MathF.Cos(bearing), 0.5f + away * MathF.Sin(bearing));
            float value = 0.5f + 0.06f * random.NextSingle();
            if (layer > 0.33f)
            {
                value = 0.7f + 0.08f * random.NextSingle();
            }

            if (layer > 0.68f)
            {
                value = 0.92f + 0.08f * random.NextSingle();
                middle += new Vector2(-0.05f, -0.07f);
            }

            float turn = bearing + (random.NextSingle() - 0.5f) * 1.3f;
            float length = float.Lerp(shortest, longest, random.NextSingle());
            Vector2 along = new Vector2(MathF.Cos(turn), MathF.Sin(turn)) * length / 2;
            Vector2 foot = Hold(middle - along);
            Vector2 tip = Hold(middle + along);
            tile.PaintLeaf(foot, tip, width, roundness, value, 0.03f);
        }
    }

    // A bough of needles seen from outside: fans that hang from its spine, the lower and later ones lighter at their tips.
    private static void PaintBough(PaintedTile tile, ref SeededRandom random)
    {
        const int Fans = 9;
        for (int i = 0; i < Fans; i++)
        {
            float layer = (float)i / (Fans - 1);
            float aside = (Fraction(i * 0.618034f) - 0.5f) * 0.62f;
            Vector2 root = new Vector2(0.5f + aside, 0.16f + 0.34f * layer - 0.35f * MathF.Abs(aside) * layer);
            for (int k = 0; k < 13; k++)
            {
                float turn = ((k + random.NextSingle()) / 13 - 0.5f) * 2.3f + aside * 1.1f;
                float length = 0.4f * (1 - 0.22f * MathF.Abs(turn)) * (0.8f + 0.3f * random.NextSingle());
                Vector2 tip = root + new Vector2(MathF.Sin(turn), MathF.Cos(turn) * 0.95f) * length;
                float value = 0.5f + 0.42f * layer + 0.1f * random.NextSingle();
                tile.PaintLeaf(root, Hold(tip), 0.055f, 0.55f, value, 0);
            }
        }
    }

    // Hanging strands, each a row of narrow leaves on both sides of its spine.
    private static void PaintStrands(PaintedTile tile, ref SeededRandom random)
    {
        const int Strands = 9;
        for (int i = 0; i < Strands; i++)
        {
            int place = i * 4 % Strands;
            float x = 0.14f + 0.72f * (place + 0.2f + 0.6f * random.NextSingle()) / Strands;
            float top = 0.05f + 0.14f * random.NextSingle();
            float bottom = 0.7f + 0.26f * random.NextSingle();
            float drift = (x - 0.5f) * 0.25f;
            float value = 0.55f + 0.42f * i / (Strands - 1);
            tile.PaintBlade(new Vector2(x, top), new Vector2(x + drift, (top + bottom) / 2), new Vector2(x + drift, bottom), 0.008f, value * 0.8f);
            int leaves = 11;
            for (int k = 0; k < leaves; k++)
            {
                float share = (k + 0.5f) / leaves;
                Vector2 foot = new Vector2(x + drift * MathF.Min(share * 1.5f, 1), float.Lerp(top, bottom, share));
                float side = 1;
                if ((k & 1) == 0)
                {
                    side = -1;
                }

                float length = 0.13f * (1.1f - 0.4f * share) * (0.85f + 0.3f * random.NextSingle());
                Vector2 tip = Hold(foot + new Vector2(side * 0.42f, 0.9f) * length);
                tile.PaintLeaf(foot, tip, 0.17f, 0.8f, value * (0.94f + 0.12f * random.NextSingle()), 0.02f);
            }
        }
    }

    // Blades that fan out from the tile's foot, the far ones dark and the near ones light.
    private static void PaintBlades(PaintedTile tile, int blades, float half, float fan, ref SeededRandom random)
    {
        for (int i = 0; i < blades; i++)
        {
            int place = i * 7 % blades;
            float aside = ((place + random.NextSingle()) / blades - 0.5f) * 2;
            float height = (0.62f + 0.36f * random.NextSingle()) * (1 - 0.22f * aside * aside);
            Vector2 root = new Vector2(0.5f + aside * 0.24f, 1.02f);
            Vector2 tip = new Vector2(0.5f + aside * (0.24f + fan * (0.6f + 0.6f * random.NextSingle()) * 0.7f), 1 - height);
            Vector2 bend = new Vector2(float.Lerp(root.X, tip.X, 0.22f), 1 - height * 0.62f);
            float layer = (float)i / blades;
            float value = 0.62f + 0.36f * layer + 0.06f * (random.NextSingle() - 0.5f);
            tile.PaintBlade(root, bend, Hold(tip), half * (0.8f + 0.5f * random.NextSingle()), value);
        }
    }

    // A flower on its stalk, seen a little from above.
    private static void PaintFlower(PaintedTile tile, ref SeededRandom random)
    {
        int petals = 6 + random.Next(0, 3);
        Vector2 middle = new Vector2(0.5f, 0.3f);
        tile.PaintBlade(new Vector2(0.5f, 1), new Vector2(0.47f, 0.7f), middle, 0.012f, 0.3f);
        for (int i = 0; i < petals * 2; i++)
        {
            float bearing = MathF.Tau * (i + 0.5f * (i / petals)) / petals + 0.15f * random.NextSingle();
            Vector2 along = new Vector2(MathF.Cos(bearing), MathF.Sin(bearing) * 0.8f);
            float value = 0.72f;
            if (i >= petals)
            {
                value = 0.98f;
            }

            tile.PaintLeaf(middle + along * 0.03f, middle + along * (0.27f - 0.05f * (i / petals)), 0.24f, 0.45f, value, 0.04f);
        }

        tile.PaintLeaf(middle - new Vector2(0.055f, 0), middle + new Vector2(0.055f, 0), 0.45f, 0.4f, 0.4f, 0);
    }

    // A reed's plume: short strokes along an upright spine, thickest in the middle.
    private static void PaintPlume(PaintedTile tile, ref SeededRandom random)
    {
        const int Strokes = 90;
        tile.PaintBlade(new Vector2(0.5f, 1.02f), new Vector2(0.49f, 0.7f), new Vector2(0.5f, 0.16f), 0.035f, 0.5f);
        for (int i = 0; i < Strokes; i++)
        {
            float share = random.NextSingle();
            float body = 0.085f * MathF.Pow(MathF.Min(3 * share, 1.5f * (1 - share)), 0.7f) + 0.012f;
            float aside = random.NextSingle() * 2 - 1;
            Vector2 foot = new Vector2(0.5f + aside * body * 0.4f, 0.8f - 0.66f * share);
            Vector2 tip = foot + new Vector2(aside * body * 1.1f, -0.12f);
            tile.PaintLeaf(foot, Hold(tip), 0.15f, 0.7f, 0.55f + 0.45f * i / Strokes, 0.02f);
        }
    }

    private static Vector2 Hold(Vector2 point)
    {
        return Vector2.Clamp(point, new Vector2(0.035f), new Vector2(0.965f));
    }

    private static void Copy(PaintedTile tile, int place, float tone, Span<byte> texels)
    {
        int left = (place & 1) * PaintedTile.Size;
        int top = (place >> 1) * PaintedTile.Size;
        SpreadColour(tile);
        for (int y = 0; y < PaintedTile.Size; y++)
        {
            for (int x = 0; x < PaintedTile.Size; x++)
            {
                int from = y * PaintedTile.Size + x;
                int to = ((top + y) * AtlasSize + left + x) * 4;
                byte grey = (byte)Math.Clamp((int)(tile.Value[from] * tone * 255), 0, 255);
                texels[to] = grey;
                texels[to + 1] = grey;
                texels[to + 2] = grey;
                texels[to + 3] = (byte)(tile.Cover[from] * 255);
            }
        }
    }

    // Fills the bare texels with the strokes' own mean about them, so a smaller level has no dark rim.
    private static void SpreadColour(PaintedTile tile)
    {
        const int Block = 16;
        const int Across = PaintedTile.Size / Block;
        Span<float> sums = stackalloc float[Across * Across];
        Span<float> weights = stackalloc float[Across * Across];
        sums.Clear();
        weights.Clear();
        float sum = 0;
        float weight = 1e-4f;
        for (int i = 0; i < tile.Value.Length; i++)
        {
            int block = i / PaintedTile.Size / Block * Across + i % PaintedTile.Size / Block;
            sums[block] += tile.Value[i] * tile.Cover[i];
            weights[block] += tile.Cover[i];
            sum += tile.Value[i] * tile.Cover[i];
            weight += tile.Cover[i];
        }

        float mean = sum / weight;
        for (int i = 0; i < tile.Value.Length; i++)
        {
            int block = i / PaintedTile.Size / Block * Across + i % PaintedTile.Size / Block;
            float about = mean;
            if (weights[block] > 1)
            {
                about = sums[block] / weights[block];
            }

            tile.Value[i] = float.Lerp(about, tile.Value[i], Math.Clamp(tile.Cover[i] * 4, 0, 1));
        }
    }

    // Each level is the mean of four texels of the one above; its cover is then raised until as much of it passes the cutoff as at the top,
    // so leaves far away do not thin out.
    private static void WriteLevels(Span<byte> texels, int size)
    {
        float wanted = CountPassing(texels.Slice(0, size * size * 4), 1);
        int from = 0;
        int side = size;
        while (side > 1)
        {
            int to = from + side * side * 4;
            int half = side / 2;
            for (int y = 0; y < half; y++)
            {
                for (int x = 0; x < half; x++)
                {
                    for (int channel = 0; channel < 4; channel++)
                    {
                        int a = from + ((2 * y * side) + 2 * x) * 4 + channel;
                        int b = a + side * 4;
                        int sum = texels[a] + texels[a + 4] + texels[b] + texels[b + 4];
                        texels[to + (y * half + x) * 4 + channel] = (byte)((sum + 2) / 4);
                    }
                }
            }

            Span<byte> level = texels.Slice(to, half * half * 4);
            KeepCover(level, wanted);
            from = to;
            side = half;
        }
    }

    private static void KeepCover(Span<byte> level, float wanted)
    {
        float least = 0.25f;
        float most = 4;
        for (int i = 0; i < 10; i++)
        {
            float middle = (least + most) / 2;
            float passing = CountPassing(level, middle);
            if (passing < wanted)
            {
                least = middle;
            }
            else
            {
                most = middle;
            }
        }

        // The level itself is only the source of the next through its colour; a raised cover stays inside a byte.
        for (int i = 3; i < level.Length; i += 4)
        {
            level[i] = (byte)Math.Min((int)(level[i] * most), 255);
        }
    }

    private static float CountPassing(ReadOnlySpan<byte> level, float scale)
    {
        int passing = 0;
        for (int i = 3; i < level.Length; i += 4)
        {
            if (level[i] * scale >= Cutoff * 255)
            {
                passing++;
            }
        }

        return passing * 4f / level.Length;
    }

    private static float Fraction(float value)
    {
        return value - MathF.Floor(value);
    }

    private static float Smooth(float value, float least, float most)
    {
        float share = Math.Clamp((value - least) / (most - least), 0, 1);
        return share * share * (3 - 2 * share);
    }

    // Value noise that repeats after so many cells each way.
    private static float Noise(float x, float y, int across, int down, int seed)
    {
        int left = (int)MathF.Floor(x);
        int top = (int)MathF.Floor(y);
        float u = x - left;
        float v = y - top;
        u = u * u * (3 - 2 * u);
        v = v * v * (3 - 2 * v);
        float upper = float.Lerp(Corner(left, top, across, down, seed), Corner(left + 1, top, across, down, seed), u);
        float lower = float.Lerp(Corner(left, top + 1, across, down, seed), Corner(left + 1, top + 1, across, down, seed), u);
        return float.Lerp(upper, lower, v);
    }

    private static float Corner(int x, int y, int across, int down, int seed)
    {
        int column = ((x % across) + across) % across;
        int row = ((y % down) + down) % down;
        SeededRandom random = new SeededRandom((ulong)(uint)(column + row * 4096) * 0x94D049BB133111EB + (ulong)(uint)seed);
        return random.NextSingle();
    }
}
