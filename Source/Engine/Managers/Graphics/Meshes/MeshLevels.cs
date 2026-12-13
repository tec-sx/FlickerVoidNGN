using System;
using System.Collections.Generic;
using System.Globalization;

namespace Straylight.Engine.Managers.Graphics.Meshes;

/// <summary>
/// Levels of detail authored by name: a part whose node, or a node it hangs under, is named <c>Name_LOD1</c> takes the place of
/// the parts named <c>Name</c> from level 1 on, and so on up; at each level every name draws its highest parts not above it, so a
/// part without coarser ones draws at every level.
/// </summary>
internal static class MeshLevels
{
    private const string Suffix = "_LOD";

    /// <summary>The level the first node named with one gives, innermost first, and that name without it; else level 0 and the innermost name.</summary>
    public static int ReadLevel(string[] nodes, out string name)
    {
        for (int index = 0; index < nodes.Length; index++)
        {
            string node = nodes[index];
            int at = node.LastIndexOf(Suffix, StringComparison.OrdinalIgnoreCase);
            if (at <= 0)
            {
                continue;
            }

            ReadOnlySpan<char> digits = node.AsSpan(at + Suffix.Length);
            int level;
            if (!digits.IsEmpty && int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out level))
            {
                name = node.Substring(0, at);
                return level;
            }
        }

        name = string.Empty;
        if (nodes.Length > 0)
        {
            name = nodes[0];
        }

        return 0;
    }

    /// <summary>The parts each level draws, one level after another, and where each level's run starts, one more start after the last.</summary>
    public static void Plan(List<string[]> partNodes, List<int> levelParts, List<int> levelStarts)
    {
        levelParts.Clear();
        levelStarts.Clear();
        int count = partNodes.Count;
        int[] levels = new int[count];
        string[] names = new string[count];
        int levelCount = 1;
        for (int part = 0; part < count; part++)
        {
            levels[part] = ReadLevel(partNodes[part], out names[part]);
            levelCount = Math.Max(levelCount, levels[part] + 1);
        }

        for (int level = 0; level < levelCount; level++)
        {
            levelStarts.Add(levelParts.Count);
            for (int part = 0; part < count; part++)
            {
                if (IsDrawnAt(part, level, levels, names))
                {
                    levelParts.Add(part);
                }
            }
        }

        levelStarts.Add(levelParts.Count);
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
}
