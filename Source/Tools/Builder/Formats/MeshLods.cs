using System.Globalization;
using System.Numerics;


namespace FlickerVoid.Tools.Builder.Formats;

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
}
