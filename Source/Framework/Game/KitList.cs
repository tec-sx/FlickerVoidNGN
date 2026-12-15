using System;
using System.Collections.Generic;

namespace Straylight.Framework;

/// <summary>The loaded kits, in load order. Looked up once, when a kit starts, never in a frame. Pattern: Registry.</summary>
public sealed class KitList
{
    private readonly Kit[] _kits;

    internal KitList(Kit[] kits)
    {
        _kits = kits;
    }

    public ReadOnlySpan<Kit> All
    {
        get
        {
            return _kits;
        }
    }

    /// <summary>The first kit of the class; throws when the game has none.</summary>
    public T Get<T>() where T : Kit
    {
        T? kit;
        if (!TryGet(out kit))
        {
            throw new InvalidOperationException("The game has no kit of that class.");
        }

        return kit!;
    }

    public bool TryGet<T>(out T? kit) where T : Kit
    {
        for (int i = 0; i < _kits.Length; i++)
        {
            if (_kits[i] is T found)
            {
                kit = found;
                return true;
            }
        }

        kit = null;
        return false;
    }

    /// <summary>The kits in an order where each comes after those it requires; a missing kit or a ring of kits throws.</summary>
    internal static Kit[] Sort(Kit[] kits)
    {
        Dictionary<string, Kit> byName = new Dictionary<string, Kit>(StringComparer.Ordinal);
        for (int i = 0; i < kits.Length; i++)
        {
            if (!byName.TryAdd(kits[i].Name, kits[i]))
            {
                throw new InvalidOperationException("Two kits are named '" + kits[i].Name + "'.");
            }
        }

        for (int i = 0; i < kits.Length; i++)
        {
            ReadOnlySpan<string> requires = kits[i].Requires;
            for (int r = 0; r < requires.Length; r++)
            {
                if (!byName.ContainsKey(requires[r]))
                {
                    throw new InvalidOperationException("The kit '" + kits[i].Name + "' requires the kit '" + requires[r] + "', which the game lacks.");
                }
            }
        }

        Kit[] sorted = new Kit[kits.Length];
        HashSet<string> placed = new HashSet<string>(StringComparer.Ordinal);
        int count = 0;
        while (count < kits.Length)
        {
            int before = count;
            for (int i = 0; i < kits.Length; i++)
            {
                Kit kit = kits[i];
                if (placed.Contains(kit.Name) || !AllPlaced(kit.Requires, placed))
                {
                    continue;
                }

                sorted[count] = kit;
                count++;
                placed.Add(kit.Name);
            }

            if (count == before)
            {
                throw new InvalidOperationException("The kits " + ListUnplaced(kits, placed) + " require each other.");
            }
        }

        return sorted;
    }

    private static bool AllPlaced(ReadOnlySpan<string> requires, HashSet<string> placed)
    {
        for (int i = 0; i < requires.Length; i++)
        {
            if (!placed.Contains(requires[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static string ListUnplaced(Kit[] kits, HashSet<string> placed)
    {
        List<string> names = new List<string>();
        for (int i = 0; i < kits.Length; i++)
        {
            if (!placed.Contains(kits[i].Name))
            {
                names.Add(kits[i].Name);
            }
        }

        return string.Join(", ", names);
    }
}
