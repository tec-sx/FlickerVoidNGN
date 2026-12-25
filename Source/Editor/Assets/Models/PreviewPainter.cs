using System;
using System.Numerics;

namespace Straylight.Editor.Assets.Models;

/// <summary>Paints lines and dots over a preview's Rgba8 pixels, blended by the colour's alpha, edges softened over a pixel.</summary>
public static class PreviewPainter
{
    /// <summary>A line <paramref name="width"/> pixels wide from one point to the other.</summary>
    public static void Line(byte[] pixels, int imageWidth, int imageHeight, Vector2 from, Vector2 to, float width, byte[] color)
    {
        float half = width / 2;
        int left = Math.Max(0, (int)MathF.Floor(MathF.Min(from.X, to.X) - half - 1));
        int right = Math.Min(imageWidth - 1, (int)MathF.Ceiling(MathF.Max(from.X, to.X) + half + 1));
        int top = Math.Max(0, (int)MathF.Floor(MathF.Min(from.Y, to.Y) - half - 1));
        int bottom = Math.Min(imageHeight - 1, (int)MathF.Ceiling(MathF.Max(from.Y, to.Y) + half + 1));
        Vector2 along = to - from;
        float lengthSquared = along.LengthSquared();
        for (int y = top; y <= bottom; y++)
        {
            for (int x = left; x <= right; x++)
            {
                Vector2 point = new Vector2(x + 0.5f, y + 0.5f);
                float share = 0;
                if (lengthSquared > 1e-6f)
                {
                    share = Math.Clamp(Vector2.Dot(point - from, along) / lengthSquared, 0, 1);
                }

                Vector2 nearest = from + (along * share);
                float distance = Vector2.Distance(point, nearest);
                float cover = Math.Clamp(half + 0.5f - distance, 0, 1);
                Blend(pixels, imageWidth, x, y, color, cover);
            }
        }
    }

    /// <summary>A filled dot of the radius, in pixels, about the point.</summary>
    public static void Dot(byte[] pixels, int imageWidth, int imageHeight, Vector2 at, float radius, byte[] color)
    {
        int left = Math.Max(0, (int)MathF.Floor(at.X - radius - 1));
        int right = Math.Min(imageWidth - 1, (int)MathF.Ceiling(at.X + radius + 1));
        int top = Math.Max(0, (int)MathF.Floor(at.Y - radius - 1));
        int bottom = Math.Min(imageHeight - 1, (int)MathF.Ceiling(at.Y + radius + 1));
        for (int y = top; y <= bottom; y++)
        {
            for (int x = left; x <= right; x++)
            {
                Vector2 point = new Vector2(x + 0.5f, y + 0.5f);
                float distance = Vector2.Distance(point, at);
                float cover = Math.Clamp(radius + 0.5f - distance, 0, 1);
                Blend(pixels, imageWidth, x, y, color, cover);
            }
        }
    }

    private static void Blend(byte[] pixels, int imageWidth, int x, int y, byte[] color, float cover)
    {
        float alpha = cover * color[3] / 255f;
        if (alpha <= 0)
        {
            return;
        }

        int at = ((y * imageWidth) + x) * 4;
        for (int channel = 0; channel < 3; channel++)
        {
            float under = pixels[at + channel];
            float mixed = under + ((color[channel] - under) * alpha);
            pixels[at + channel] = (byte)MathF.Round(mixed);
        }

        pixels[at + 3] = 255;
    }
}
