using System;
using System.Collections.Generic;

using FlickerVoid.Tools.Builder.Formats;

namespace Straylight.Editor.Assets.Models;

/// <summary>A model's authored levels of detail (<see cref="MeshLods"/>): how many there are and the parts each draws, by their place in the model.</summary>
public sealed class MeshLevels
{
    private readonly int[][] _levels;

    public MeshLevels(int[][] levels)
    {
        _levels = levels;
    }

    public int Count
    {
        get { return _levels.Length; }
    }

    /// <summary>The levels of a model whose parts hang under the nodes given, part by part, innermost first.</summary>
    public static MeshLevels Plan(IReadOnlyList<IReadOnlyList<string>> parts)
    {
        int[] levels = new int[parts.Count];
        string[] names = new string[parts.Count];
        int count = 1;
        for (int part = 0; part < parts.Count; part++)
        {
            string name;
            levels[part] = MeshLods.ReadLevel(parts[part], out name);
            names[part] = name;
            count = Math.Max(count, levels[part] + 1);
        }

        int[][] drawn = new int[count][];
        List<int> drawnParts = new List<int>();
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

            drawn[level] = drawnParts.ToArray();
        }

        return new MeshLevels(drawn);
    }

    public ReadOnlySpan<int> PartsAt(int level)
    {
        return _levels[level];
    }

    /// <summary>Whether the part draws at the level: not above it, and no higher part of its name not above it takes its place.</summary>
    private static bool IsDrawnAt(int part, int level, int[] levels, string[] names)
    {
        if (levels[part] > level)
        {
            return false;
        }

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
