using System;
using System.Numerics;

using Straylight.Engine.Managers.Graphics.Cameras;

namespace Straylight.Engine.Managers.Graphics.Rendering.Geometry;

/// <summary>
/// Picks the level of detail a mesh draws at by its size on screen: half the view's height parts the first two levels and each next
/// threshold is half the one before, with a margin either side kept so a mesh at a threshold does not flicker between them.
/// </summary>
public static class LevelOfDetail
{
    private const float FirstThreshold = 0.5f;
    private const float Margin = 0.1f;

    /// <summary>
    /// The level a mesh <paramref name="size"/> high on screen, as a share of the view's height, draws at, given the level it drew
    /// at before (-1 for none): it moves to a coarser level once it is a margin below that level's threshold, and back once it is
    /// a margin above it.
    /// </summary>
    public static int Pick(float size, int current, int count)
    {
        if (current < 0 || current >= count)
        {
            return Level(size, count, 1);
        }

        int coarser = Level(size, count, 1 - Margin);
        if (coarser > current)
        {
            return coarser;
        }

        int finer = Level(size, count, 1 + Margin);
        if (finer < current)
        {
            return finer;
        }

        return current;
    }

    /// <summary>How high a ball looks in the view, as a share of its height: its diameter over the height the view shows at its centre.</summary>
    public static float SizeOnScreen(Vector3 center, float radius, in CameraView view)
    {
        Vector4 point = new Vector4(center, 1);
        Vector4 clip = Vector4.Transform(point, view.ViewProjection);
        if (clip.W <= 1e-4f)
        {
            return float.MaxValue;
        }

        return radius * view.Projection.M22 / clip.W;
    }

    // The level whose thresholds, scaled, the size is below.
    private static int Level(float size, int count, float scale)
    {
        int level = 0;
        float threshold = FirstThreshold * scale;
        while (level + 1 < count && size < threshold)
        {
            level++;
            threshold /= 2;
        }

        return level;
    }
}
