using System;
using System.Numerics;

using Straylight.Engine.Graphics.Scene;
using Straylight.Extensions.Water.Looks;

namespace Straylight.Editor.Core.Water;

/// <summary>
/// Paints a small picture of a look: a sandy shore seen from above that runs from dry at one corner to deep at the other, the water over
/// it by the renderer's own numbers for what it takes of the light and gives of its own, its waves, highlights and foam.
/// </summary>
public static class WaterLookPainter
{
    private const float Metres = 15;
    private const float DeepestBed = 4.5f;
    private const int Waves = 6;

    private static readonly Vector3 _sand = new Vector3(0.36f, 0.27f, 0.16f);
    private static readonly Vector3 _sun = new Vector3(2.6f, 2.35f, 1.95f);
    private static readonly Vector3 _sky = new Vector3(0.45f, 0.62f, 0.85f);

    /// <summary>Fills the pixels, red first, a row after another.</summary>
    public static void Paint(WaterLook look, Span<byte> pixels, int width, int height)
    {
        Vector3 toEye = Vector3.Normalize(new Vector3(0, 0.62f, 0.78f));
        Vector3 toSun = Vector3.Normalize(new Vector3(-0.5f, 0.72f, -0.48f));
        Vector3 half = Vector3.Normalize(toEye + toSun);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                Vector2 place = new Vector2((float)x / width, (float)y / width) * Metres;
                float across = ((float)x / width) + ((float)y / height * 0.55f);
                float shore = across - 0.24f + (0.035f * MathF.Sin(place.Y * 1.1f)) + (0.02f * MathF.Sin((place.Y * 2.7f) + 1));
                Vector3 color = PaintAt(look, place, shore, toEye, toSun, half);
                int at = ((y * width) + x) * 4;
                pixels[at] = ToByte(color.X);
                pixels[at + 1] = ToByte(color.Y);
                pixels[at + 2] = ToByte(color.Z);
                pixels[at + 3] = 255;
            }
        }
    }

    private static Vector3 PaintAt(WaterLook look, Vector2 place, float shore, Vector3 toEye, Vector3 toSun, Vector3 half)
    {
        WaterLookValues values = look.Values;
        float grain = Noise(place * 5) - 0.5f;
        Vector3 light = (_sun * toSun.Y) + (_sky * 0.6f);
        Vector3 bed = _sand * (1 + (grain * 0.22f)) * 0.42f;
        if (shore <= 0)
        {
            float wet = Math.Clamp(1 + (shore * 9), 0, 1);
            return bed * light * (1 - (0.45f * wet));
        }

        float depth = shore * shore * DeepestBed * 1.6f;
        float crest;
        Vector2 tilt = FindTilt(look, place, depth, out crest);
        Vector3 normal = Vector3.Normalize(new Vector3(-tilt.X, 1, -tilt.Y));
        float path = depth * 1.9f;
        float net = MathF.Pow(1 - MathF.Abs(Noise((place * 1.7f) + (tilt * 3)) - 0.5f) * 2, 6);
        float caustics = values.Caustics * net * MathF.Max(1 - (depth / values.CausticDepth), 0) * 0.8f;
        Vector3 kept = Exp(-(values.Absorption + new Vector3(values.Murk)) * path);
        Vector3 through = bed * light * (1 + caustics) * kept;
        float hidden = 1 - MathF.Exp(-(values.Murk + 0.12f) * path);
        Vector3 color = through + (values.Scatter * light * hidden * (1 + (values.Peak * MathF.Max(crest, 0) * 0.6f)));
        float facing = MathF.Max(Vector3.Dot(normal, toEye), 0.05f);
        float mirror = (0.03f + (0.97f * MathF.Pow(1 - facing, 5))) * values.Reflection;
        color = Vector3.Lerp(color, _sky, Math.Clamp(mirror, 0, 1));
        float sharp = MathF.Pow(2, 1 + (values.Gloss * 7));
        float shine = MathF.Pow(MathF.Max(Vector3.Dot(normal, half), 0), sharp) * values.Gloss * 0.9f;
        color += _sun * shine * values.Reflection;
        float foam = MathF.Max(values.FoamShore * 1.4f - depth, 0) / MathF.Max(values.FoamShore * 1.4f, 0.01f);
        foam = MathF.Max(foam, (values.FoamCrest * (crest - 0.62f)) * 1.8f);
        float lace = Noise(place * 3.1f) * 0.6f + (Noise(place * 7.3f) * 0.4f);
        float shown = Math.Clamp((foam + lace - 0.85f) * 5, 0, 1);
        return Vector3.Lerp(color, values.FoamColor * light * 0.42f, shown);
    }

    // The slope of its waves at a place and how near it is to a crest, from -1 to 1.
    private static Vector2 FindTilt(WaterLook look, Vector2 place, float depth, out float crest)
    {
        float length = Math.Clamp(look.Wavelength, 1.2f, 9);
        float high = look.Height / MathF.Max(look.Wavelength, 1.2f) * length;
        float damp = Math.Clamp(depth / MathF.Max(look.Values.DampDepth * 0.4f, 0.05f), 0, 1);
        float steep = Math.Clamp(high * 2.4f / length, 0.004f, 0.3f) * damp;
        Vector2 tilt = Vector2.Zero;
        float sum = 0;
        float whole = 0;
        for (int i = 0; i < Waves; i++)
        {
            float share = (float)i / (Waves - 1);
            float turn = 0.75f + (float.DegreesToRadians(look.Spread) * (((i * 0.618f) % 1) - 0.5f));
            Vector2 way = new Vector2(MathF.Cos(turn), MathF.Sin(turn));
            float number = MathF.Tau / (length * float.Lerp(1.3f, 0.35f, share));
            float phase = (Vector2.Dot(place, way) * number) + (i * 2.4f);
            float weight = 1 - (share * 0.6f);
            tilt += way * (MathF.Cos(phase) * steep * weight * 1.6f);
            sum += MathF.Sin(phase) * weight;
            whole += weight;
        }

        crest = sum / whole * 1.7f * damp;
        float scale = 2.6f / look.Values.DetailScale;
        float small = look.Values.DetailStrength * 0.34f;
        float ripple = Noise(place * scale);
        tilt.X += (Noise((place * scale) + new Vector2(0.35f, 0)) - ripple) * small;
        tilt.Y += (Noise((place * scale) + new Vector2(0, 0.35f)) - ripple) * small;
        return tilt;
    }

    private static Vector3 Exp(Vector3 value)
    {
        return new Vector3(MathF.Exp(value.X), MathF.Exp(value.Y), MathF.Exp(value.Z));
    }

    // Smooth noise from 0 to 1, a value each metre.
    private static float Noise(Vector2 place)
    {
        int x = (int)MathF.Floor(place.X);
        int y = (int)MathF.Floor(place.Y);
        float shareX = place.X - x;
        float shareY = place.Y - y;
        shareX = shareX * shareX * (3 - (2 * shareX));
        shareY = shareY * shareY * (3 - (2 * shareY));
        float upper = float.Lerp(Hash(x, y), Hash(x + 1, y), shareX);
        float lower = float.Lerp(Hash(x, y + 1), Hash(x + 1, y + 1), shareX);
        return float.Lerp(upper, lower, shareY);
    }

    private static float Hash(int x, int y)
    {
        uint hash = ((uint)x * 374761393u) + ((uint)y * 668265263u);
        hash = (hash ^ (hash >> 13)) * 1274126177u;
        return ((hash ^ (hash >> 16)) & 0xFFFF) / 65535f;
    }

    // Linear light as a screen's byte, its brightest rolled off.
    private static byte ToByte(float value)
    {
        float held = MathF.Max(value, 0);
        held = held * (1 + (held * 0.12f)) / (1 + (held * 0.55f));
        float shown = 1.055f * MathF.Pow(MathF.Min(held, 1), 1 / 2.4f) - 0.055f;
        return (byte)Math.Clamp((shown * 255) + 0.5f, 0, 255);
    }
}
