using System;
using System.Buffers;
using System.Numerics;
using Straylight.Extensions.Terrain.Ground;

namespace Straylight.Extensions.Terrain.Brushes;

/// <summary>
/// What a hand sculpts and paints the ground with, a stamp at a time: each writes the base of the loaded ground under the stamp and
/// tells the table where. What eases goes a share of the way for its seconds, so many short stamps come to what one long one does. The
/// main thread's; none allocates.
/// </summary>
public static class TerrainBrushes
{
    // What each does in a second at full strength in the brush's middle: metres, or how fast it eases to its end.
    private const float RaiseRate = 8;
    private const float NoiseRate = 4;
    private const float SmoothRate = 16;
    private const float LevelRate = 12;
    private const float TerraceRate = 8;
    private const float PaintRate = 10;
    private const float ToneRate = 8;
    private const float DampRate = 6;

    /// <summary>What a brush weighs so far from its middle: all within the hard part of its radius, then smoothly down to nothing at its end.</summary>
    public static float Weight(float distance, float radius, float falloff)
    {
        float inner = radius * (1 - falloff);
        if (distance <= inner)
        {
            return 1;
        }

        if (distance >= radius)
        {
            return 0;
        }

        float share = (distance - inner) / (radius - inner);
        return 1 - (share * share * (3 - (2 * share)));
    }

    /// <summary>Raises the ground; inverted, lowers it.</summary>
    public static void Raise(TerrainTable ground, in BrushStamp stamp)
    {
        float rise = RaiseRate * stamp.Strength * stamp.Seconds;
        if (stamp.IsInverted)
        {
            rise = -rise;
        }

        Span<float> heights = ground.BaseHeights;
        StampWalk samples = new StampWalk(ground.Grid, in stamp);
        while (samples.Next())
        {
            heights[samples.Sample] = Hold(heights[samples.Sample] + (rise * samples.Weight));
        }

        Tell(ground, in samples.Area, TerrainDataType.Heights);
    }

    /// <summary>Lays hills and dales on the ground, the widest so many metres across; the same seed gives the same ones wherever the brush goes.</summary>
    public static void Noise(TerrainTable ground, in BrushStamp stamp, float size, int seed)
    {
        TerrainGrid grid = ground.Grid;
        float rise = NoiseRate * stamp.Strength * stamp.Seconds;
        float scale = grid.Cell / size;
        Span<float> heights = ground.BaseHeights;
        StampWalk samples = new StampWalk(grid, in stamp);
        while (samples.Next())
        {
            float hills = GroundNoise.GetHills(samples.X * scale, samples.Z * scale, (uint)seed);
            heights[samples.Sample] = Hold(heights[samples.Sample] + (rise * samples.Weight * hills));
        }

        Tell(ground, in samples.Area, TerrainDataType.Heights);
    }

    /// <summary>Evens out what is rough: each sample goes to the mean of the nine about it as they were before the stamp.</summary>
    public static void Smooth(TerrainTable ground, in BrushStamp stamp)
    {
        TerrainGrid grid = ground.Grid;
        Span<float> heights = ground.BaseHeights;
        StampWalk samples = new StampWalk(grid, in stamp);
        SampleArea area = samples.Area;
        if (area.IsEmpty)
        {
            return;
        }

        SampleArea wide = new SampleArea(area.FirstX - 1, area.FirstZ - 1, area.LastX + 1, area.LastZ + 1);
        SampleArea copied = wide.Clip(grid.SamplesX, grid.SamplesZ);
        int width = copied.LastX - copied.FirstX + 1;
        float[] before = ArrayPool<float>.Shared.Rent(width * (copied.LastZ - copied.FirstZ + 1));
        for (int z = copied.FirstZ; z <= copied.LastZ; z++)
        {
            Span<float> row = heights.Slice((z * grid.SamplesX) + copied.FirstX, width);
            row.CopyTo(before.AsSpan((z - copied.FirstZ) * width));
        }

        while (samples.Next())
        {
            float mean = GetMean(before, width, in copied, samples.X, samples.Z);
            float share = GetShare(SmoothRate, in stamp, samples.Weight);
            float height = heights[samples.Sample];
            heights[samples.Sample] = height + ((mean - height) * share);
        }

        ArrayPool<float>.Shared.Return(before);
        Tell(ground, in area, TerrainDataType.Heights);
    }

    /// <summary>Brings the ground to a height in the world, from above and below.</summary>
    public static void Level(TerrainTable ground, in BrushStamp stamp, float height)
    {
        float target = Hold(height - ground.Origin.Y);
        Span<float> heights = ground.BaseHeights;
        StampWalk samples = new StampWalk(ground.Grid, in stamp);
        while (samples.Next())
        {
            float share = GetShare(LevelRate, in stamp, samples.Weight);
            heights[samples.Sample] += (target - heights[samples.Sample]) * share;
        }

        Tell(ground, in samples.Area, TerrainDataType.Heights);
    }

    /// <summary>
    /// Cuts slopes into steps, the ground flat at every whole step of height. Sharpness goes from 0, a gentle wave from step to step, to
    /// 1, walls.
    /// </summary>
    public static void Terrace(TerrainTable ground, in BrushStamp stamp, float step, float sharpness)
    {
        float half = MathF.Max((1 - sharpness) / 2, 1e-4f);
        Span<float> heights = ground.BaseHeights;
        StampWalk samples = new StampWalk(ground.Grid, in stamp);
        while (samples.Next())
        {
            float height = heights[samples.Sample];
            float steps = height / step;
            float whole = MathF.Floor(steps);
            float across = Math.Clamp((steps - whole - 0.5f + half) / (2 * half), 0, 1);
            float target = (whole + (across * across * (3 - (2 * across)))) * step;
            float share = GetShare(TerraceRate, in stamp, samples.Weight);
            heights[samples.Sample] = Hold(height + ((target - height) * share));
        }

        Tell(ground, in samples.Area, TerrainDataType.Heights);
    }

    /// <summary>Lets rain wash the ground down its slopes: gullies where it runs together, soft fans where it comes to rest.</summary>
    public static void Erode(TerrainTable ground, in BrushStamp stamp)
    {
        TerrainGrid grid = ground.Grid;
        StampWalk samples = new StampWalk(grid, in stamp);
        if (samples.Area.IsEmpty)
        {
            return;
        }

        Erosion.Rain(grid, in stamp);
        Tell(ground, in samples.Area, TerrainDataType.Heights);
    }

    /// <summary>Cuts every cell whose middle is under the brush; inverted, mends them.</summary>
    public static void Hole(TerrainTable ground, in BrushStamp stamp)
    {
        TerrainGrid grid = ground.Grid;
        Vector2 middle = stamp.Centre - new Vector2(grid.Origin.X, grid.Origin.Z);
        Vector2 reach = new Vector2(stamp.Radius);
        SampleArea area = grid.FindSamples(stamp.Centre - reach, stamp.Centre + reach);
        area.FirstX = Math.Max(area.FirstX - 1, 0);
        area.FirstZ = Math.Max(area.FirstZ - 1, 0);
        area.LastX = Math.Min(area.LastX, grid.SamplesX - 2);
        area.LastZ = Math.Min(area.LastZ, grid.SamplesZ - 2);
        Span<byte> cells = ground.BaseCells;
        for (int z = area.FirstZ; z <= area.LastZ; z++)
        {
            for (int x = area.FirstX; x <= area.LastX; x++)
            {
                Vector2 away = (new Vector2(x + 0.5f, z + 0.5f) * grid.Cell) - middle;
                if (away.LengthSquared() > stamp.Radius * stamp.Radius)
                {
                    continue;
                }

                ref byte cell = ref cells[(z * (grid.SamplesX - 1)) + x];
                cell |= TerrainGrid.Hole;
                if (stamp.IsInverted)
                {
                    cell &= 0xFF ^ TerrainGrid.Hole;
                }
            }
        }

        Tell(ground, in area, TerrainDataType.Cells);
    }

    /// <summary>
    /// Paints a layer, by its number, over what is there; inverted, takes it away. A sample holds two layers, so where there are two
    /// others already the weaker gives way first.
    /// </summary>
    public static void Paint(TerrainTable ground, in BrushStamp stamp, int layer)
    {
        Span<uint> control = ground.BaseControl;
        StampWalk samples = new StampWalk(ground.Grid, in stamp);
        while (samples.Next())
        {
            float share = GetShare(PaintRate, in stamp, samples.Weight);
            float chance = GroundNoise.GetShare(samples.X, samples.Z, stamp.Number);
            uint before = control[samples.Sample];
            if (stamp.IsInverted)
            {
                control[samples.Sample] = SampleLayers.Erase(before, layer, share, chance);
            }
            else
            {
                control[samples.Sample] = SampleLayers.Paint(before, layer, share, chance);
            }
        }

        Tell(ground, in samples.Area, TerrainDataType.Control);
    }

    /// <summary>Tints the paint: the colour multiplies it, linear, 1 changing nothing and 2 at the most; inverted, takes the tint away.</summary>
    public static void Tone(TerrainTable ground, in BrushStamp stamp, Vector3 color)
    {
        Vector3 target = Vector3.Clamp(color * 128, Vector3.Zero, new Vector3(255));
        if (stamp.IsInverted)
        {
            target = new Vector3(128);
        }

        Span<uint> tones = ground.Tone;
        StampWalk samples = new StampWalk(ground.Grid, in stamp);
        while (samples.Next())
        {
            float share = GetShare(ToneRate, in stamp, samples.Weight);
            float chance = GroundNoise.GetShare(samples.X, samples.Z, stamp.Number);
            uint before = tones[samples.Sample];
            uint red = SampleLayers.Ease(before & 255, target.X, share, chance);
            uint green = SampleLayers.Ease((before >> 8) & 255, target.Y, share, chance);
            uint blue = SampleLayers.Ease((before >> 16) & 255, target.Z, share, chance);
            tones[samples.Sample] = red | (green << 8) | (blue << 16) | (before & 0xFF000000);
        }

        Tell(ground, in samples.Area, TerrainDataType.Tone);
    }

    /// <summary>Makes the ground damp, darker and smoother; inverted, dries it.</summary>
    public static void Damp(TerrainTable ground, in BrushStamp stamp)
    {
        float target = 255;
        if (stamp.IsInverted)
        {
            target = 0;
        }

        Span<uint> tones = ground.Tone;
        StampWalk samples = new StampWalk(ground.Grid, in stamp);
        while (samples.Next())
        {
            float share = GetShare(DampRate, in stamp, samples.Weight);
            float chance = GroundNoise.GetShare(samples.X, samples.Z, stamp.Number);
            uint before = tones[samples.Sample];
            uint damp = SampleLayers.Ease(before >> 24, target, share, chance);
            tones[samples.Sample] = (before & 0x00FFFFFF) | (damp << 24);
        }

        Tell(ground, in samples.Area, TerrainDataType.Tone);
    }

    /// <summary>
    /// Makes the ground go evenly from one place in the world to another, so wide to either side of the line between them and fading out
    /// over its falloff's share of that.
    /// </summary>
    public static void Ramp(TerrainTable ground, Vector3 from, Vector3 to, float halfWidth, float falloff)
    {
        TerrainGrid grid = ground.Grid;
        Vector2 start = new Vector2(from.X, from.Z);
        Vector2 end = new Vector2(to.X, to.Z);
        Vector2 reach = new Vector2(halfWidth);
        Vector2 least = Vector2.Min(start, end) - reach;
        Vector2 most = Vector2.Max(start, end) + reach;
        SampleArea area = grid.FindSamples(least, most);
        Vector2 origin = new Vector2(grid.Origin.X, grid.Origin.Z);
        Vector2 way = end - start;
        float squared = MathF.Max(way.LengthSquared(), 1e-6f);
        Span<float> heights = ground.BaseHeights;
        for (int z = area.FirstZ; z <= area.LastZ; z++)
        {
            for (int x = area.FirstX; x <= area.LastX; x++)
            {
                Vector2 off = origin + (new Vector2(x, z) * grid.Cell) - start;
                float along = Math.Clamp(Vector2.Dot(off, way) / squared, 0, 1);
                Vector2 away = off - (way * along);
                float distance = away.Length();
                float weight = Weight(distance, halfWidth, falloff);
                float target = Hold(from.Y + ((to.Y - from.Y) * along) - grid.Origin.Y);
                ref float height = ref heights[(z * grid.SamplesX) + x];
                height += (target - height) * weight;
            }
        }

        Tell(ground, in area, TerrainDataType.Heights);
    }

    /// <summary>
    /// Lays a square picture of heights (0 to 1, so many a side, row by row from its north-west corner) on the ground, its black at the
    /// centre's height in the world and its white so many metres above, or below for <see cref="TerrainModifierModeType.Lower"/>. It is
    /// so many metres a side and turned about its centre, from east to south, in radians.
    /// </summary>
    public static void Stamp(TerrainTable ground, ReadOnlySpan<float> picture, int side, Vector3 centre, float size, float turn, float height, TerrainModifierModeType mode)
    {
        TerrainGrid grid = ground.Grid;
        Vector2 middle = new Vector2(centre.X, centre.Z);
        Vector2 reach = new Vector2(size * 0.7072f);
        SampleArea area = grid.FindSamples(middle - reach, middle + reach);
        Vector2 origin = new Vector2(grid.Origin.X, grid.Origin.Z);
        Matrix3x2 back = Matrix3x2.CreateRotation(-turn);
        float rise = height;
        if (mode == TerrainModifierModeType.Lower)
        {
            rise = -height;
        }

        Span<float> heights = ground.BaseHeights;
        for (int z = area.FirstZ; z <= area.LastZ; z++)
        {
            for (int x = area.FirstX; x <= area.LastX; x++)
            {
                Vector2 off = origin + (new Vector2(x, z) * grid.Cell) - middle;
                Vector2 place = (Vector2.Transform(off, back) / size) + new Vector2(0.5f);
                if (place.X < 0 || place.X > 1 || place.Y < 0 || place.Y > 1)
                {
                    continue;
                }

                float grey = Read(picture, side, place * (side - 1));
                float wanted = Hold(centre.Y - grid.Origin.Y + (rise * grey));
                ref float sample = ref heights[(z * grid.SamplesX) + x];
                if (mode == TerrainModifierModeType.Lower)
                {
                    wanted = MathF.Min(sample, wanted);
                }
                else if (mode == TerrainModifierModeType.Raise)
                {
                    wanted = MathF.Max(sample, wanted);
                }

                sample = wanted;
            }
        }

        Tell(ground, in area, TerrainDataType.Heights);
    }

    // How much of the way to its end a sample goes in the stamp's seconds; what two stamps leave of the way is what one twice as long does.
    private static float GetShare(float rate, in BrushStamp stamp, float weight)
    {
        return 1 - MathF.Exp(-rate * stamp.Strength * weight * stamp.Seconds);
    }

    private static float Hold(float height)
    {
        return Math.Clamp(height, TerrainGrid.LowestHeight, TerrainGrid.HighestHeight);
    }

    private static void Tell(TerrainTable ground, in SampleArea area, TerrainDataType data)
    {
        if (!area.IsEmpty)
        {
            ground.MarkChanged(area.FirstX, area.FirstZ, area.LastX, area.LastZ, data);
        }
    }

    // The mean of a sample and those about it, of a copy of an area of samples; at the ground's rim of as many as there are.
    private static float GetMean(ReadOnlySpan<float> heights, int width, in SampleArea copied, int x, int z)
    {
        int west = Math.Max(x - 1, copied.FirstX) - copied.FirstX;
        int east = Math.Min(x + 1, copied.LastX) - copied.FirstX;
        int north = Math.Max(z - 1, copied.FirstZ) - copied.FirstZ;
        int south = Math.Min(z + 1, copied.LastZ) - copied.FirstZ;
        float sum = 0;
        for (int row = north; row <= south; row++)
        {
            for (int column = west; column <= east; column++)
            {
                sum += heights[(row * width) + column];
            }
        }

        return sum / ((south - north + 1) * (east - west + 1));
    }

    // A picture's grey between its texels.
    private static float Read(ReadOnlySpan<float> picture, int side, Vector2 place)
    {
        int west = Math.Min((int)place.X, side - 2);
        int north = Math.Min((int)place.Y, side - 2);
        float shareX = place.X - west;
        float shareZ = place.Y - north;
        int first = (north * side) + west;
        float near = picture[first] + ((picture[first + 1] - picture[first]) * shareX);
        float far = picture[first + side] + ((picture[first + side + 1] - picture[first + side]) * shareX);
        return near + ((far - near) * shareZ);
    }
}
