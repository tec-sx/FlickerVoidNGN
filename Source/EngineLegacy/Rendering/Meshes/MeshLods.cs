using System.Globalization;
using System.Numerics;

using FlickerVoid.EngineLegacy.Rendering.Cameras;
using FlickerVoid.EngineLegacy.Runtime.Geometry;

namespace FlickerVoid.EngineLegacy.Rendering.Meshes;

/// <summary>
/// Levels of detail authored by name: a part whose glTF node, or a node it hangs under, is named <c>Name_LOD1</c> takes the place
/// of the parts named <c>Name</c> from level 1 on, and so on up; at each level every name draws its highest parts not above it, so
/// a part without coarser ones draws at every level. A mesh picks its level by its size on screen, half the view's height parting
/// the first two levels and each next threshold half the one before, with a margin either side kept so a mesh at a threshold
/// does not flicker between them; each level from the second halves the most joints a vertex blends (8, 4, 2, 1).
/// </summary>
public static class MeshLods
{
    private const string Suffix = "_LOD";
    private const float FirstThreshold = 0.5f;
    private const float Margin = 0.1f;

    /// <summary>The level the first node named with a level gives, innermost first, and that name without it; level 0 and the innermost name without one.</summary>
    public static int ReadLevel(IReadOnlyList<string> nodes, out string name)
    {
        foreach (string node in nodes)
        {
            int at = node.LastIndexOf(Suffix, StringComparison.OrdinalIgnoreCase);
            if (at <= 0)
            {
                continue;
            }

            ReadOnlySpan<char> digits = node.AsSpan(at + Suffix.Length);
            if (!digits.IsEmpty && int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out int level))
            {
                name = node[..at];
                return level;
            }
        }

        name = nodes.Count > 0 ? nodes[0] : string.Empty;
        return 0;
    }

    /// <summary>The levels of a model whose parts hang under the nodes given, part by part, innermost first.</summary>
    public static MeshLevels Plan(IReadOnlyList<IReadOnlyList<string>> parts)
    {
        int[] levels = new int[parts.Count];
        string[] names = new string[parts.Count];
        int count = 1;
        for (int part = 0; part < parts.Count; part++)
        {
            levels[part] = ReadLevel(parts[part], out names[part]);
            count = Math.Max(count, levels[part] + 1);
        }

        int[][] drawn = new int[count][];
        List<int> drawnParts = [];
        for (int level = 0; level < count; level++)
        {
            drawnParts.Clear();
            for (int part = 0; part < levels.Length; part++)
            {
                if (IsDrawnAt(part, level, levels, names))
                {
                    drawnParts.Add(part);
                }
            }

            drawn[level] = [.. drawnParts];
        }

        return new MeshLevels(drawn);
    }

    /// <summary>
    /// The level a mesh <paramref name="size"/> high on screen, as a share of the view's height, draws at, given the level it drew
    /// at before (-1 for none): it moves to a coarser level once it is a margin below that level's threshold, and back once it is
    /// a margin above it.
    /// </summary>
    internal static int Pick(float size, int current, int count)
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

    /// <summary>The most joints a vertex blends at the level: the setting's, halved at each level from the second, at least one.</summary>
    internal static int MaxWeights(int level, int setting)
    {
        int halved = SkinData.MostInfluences >> Math.Min(level, 3);
        return Math.Max(1, Math.Min(setting, halved));
    }

    /// <summary>How high the box looks in the view, as a share of its height: the box's diagonal over the height the view shows at its centre.</summary>
    internal static float SizeOnScreen(in Bounds box, in CameraView view)
    {
        float radius = (box.Max - box.Min).Length() / 2;
        Vector4 centre = new(box.Center, 1);
        Vector4 clip = Vector4.Transform(centre, view.ViewProjection);
        if (clip.W <= 1e-4f)
        {
            return float.MaxValue;
        }

        return radius * view.Projection.M22 / clip.W;
    }

    private static bool IsDrawnAt(int part, int level, int[] levels, string[] names)
    {
        if (levels[part] > level)
        {
            return false;
        }

        // A higher part of the same name, still not above the level, takes this one's place.
        for (int other = 0; other < levels.Length; other++)
        {
            if (levels[other] > levels[part] && levels[other] <= level && string.Equals(names[other], names[part], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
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
