using System;
using System.Numerics;

namespace Straylight.Extensions.Foliage.Painting;

/// <summary>
/// One square tile while it is painted: a grey value and a cover a texel. A stroke lies over those before it and leaves a thin shadow
/// round itself, so leaves of one value are still told apart.
/// </summary>
internal sealed class PaintedTile
{
    public const int Size = 256;
    private const float EdgeShadow = 5;

    public readonly float[] Value = new float[Size * Size];
    public readonly float[] Cover = new float[Size * Size];

    public void Clear()
    {
        Array.Clear(Value);
        Array.Clear(Cover);
    }

    /// <summary>
    /// A leaf from its foot to its tip, in shares of the tile: half its width a share of its length, widest a little below the middle, a
    /// lighter side and a darker one along its rib.
    /// </summary>
    public void PaintLeaf(Vector2 foot, Vector2 tip, float widthShare, float roundness, float value, float streak)
    {
        Vector2 from = foot * Size;
        Vector2 along = tip * Size - from;
        float length = MathF.Max(along.Length(), 1);
        along /= length;
        Vector2 across = new Vector2(-along.Y, along.X);
        float half = widthShare * length;
        Vector2 least = Vector2.Min(from, tip * Size) - new Vector2(half + EdgeShadow + 1);
        Vector2 most = Vector2.Max(from, tip * Size) + new Vector2(half + EdgeShadow + 1);
        for (int y = Math.Max((int)least.Y, 0); y <= Math.Min((int)most.Y, Size - 1); y++)
        {
            for (int x = Math.Max((int)least.X, 0); x <= Math.Min((int)most.X, Size - 1); x++)
            {
                Vector2 gap = new Vector2(x + 0.5f, y + 0.5f) - from;
                float u = Vector2.Dot(gap, along) / length;
                float v = Vector2.Dot(gap, across);
                float held = Math.Clamp(u, 0, 1);
                float outline = half * MathF.Pow(MathF.Max(4 * held * (1 - held), 0), roundness) * (1.2f - 0.4f * held);
                float beyond = MathF.Max(-u, u - 1) * length;
                float distance = MathF.Max(MathF.Abs(v) - outline, beyond);
                float light = value * (0.88f + 0.2f * held);
                light *= 1 + 0.05f * MathF.Sign(-v * across.Y - v * across.X * 0.6f);
                light *= 1 + streak * MathF.Sin(v * 1.1f + u * 5);
                Blend(y * Size + x, distance, light);
            }
        }
    }

    /// <summary>A blade that bends from its root to its tip, thinning out: points from 0 to 1 of the tile, y down.</summary>
    public void PaintBlade(Vector2 root, Vector2 bend, Vector2 tip, float rootHalf, float value)
    {
        const int Steps = 24;
        Span<Vector2> points = stackalloc Vector2[Steps + 1];
        Vector2 least = new Vector2(float.MaxValue);
        Vector2 most = new Vector2(float.MinValue);
        for (int i = 0; i <= Steps; i++)
        {
            float t = (float)i / Steps;
            points[i] = ((1 - t) * (1 - t) * root + 2 * t * (1 - t) * bend + t * t * tip) * Size;
            least = Vector2.Min(least, points[i]);
            most = Vector2.Max(most, points[i]);
        }

        float half = rootHalf * Size;
        least -= new Vector2(half + EdgeShadow + 1);
        most += new Vector2(half + EdgeShadow + 1);
        for (int y = Math.Max((int)least.Y, 0); y <= Math.Min((int)most.Y, Size - 1); y++)
        {
            for (int x = Math.Max((int)least.X, 0); x <= Math.Min((int)most.X, Size - 1); x++)
            {
                Vector2 point = new Vector2(x + 0.5f, y + 0.5f);
                float nearest = float.MaxValue;
                float share = 0;
                float side = 0;
                for (int i = 0; i < Steps; i++)
                {
                    Vector2 step = points[i + 1] - points[i];
                    Vector2 gap = point - points[i];
                    float t = Math.Clamp(Vector2.Dot(gap, step) / step.LengthSquared(), 0, 1);
                    float along = (i + t) / Steps;
                    float distance = Vector2.Distance(gap, step * t) - half * (1 - along * along);
                    if (distance < nearest)
                    {
                        nearest = distance;
                        share = along;
                        side = step.X * gap.Y - step.Y * gap.X;
                    }
                }

                float light = value * (0.72f + 0.36f * share) * (1 - 0.05f * MathF.Sign(side));
                Blend(y * Size + x, nearest, light);
            }
        }
    }

    private void Blend(int texel, float distance, float light)
    {
        float cover = Math.Clamp(0.5f - distance / 1.5f, 0, 1);
        float shadow = 0.8f + 0.2f * Math.Clamp(distance / EdgeShadow, 0, 1);
        Value[texel] = float.Lerp(Value[texel] * shadow, light, cover);
        Cover[texel] = MathF.Max(Cover[texel], cover);
    }
}
