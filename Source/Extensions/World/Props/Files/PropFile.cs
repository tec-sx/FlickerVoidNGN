using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Straylight.Extensions.Props.Files;

/// <summary>
/// What a <c>.slprop</c> says: a thing a level is filled with, from a mug to a wardrobe, made of simple solids, and what it is made of,
/// what of it moves and shines, and how it breaks. Placed many times, it is read and made once.
/// </summary>
public sealed class PropFile
{
    public const string Extension = ".slprop";

    public const int MostParts = 48;
    public const int MostHelpers = 16;
    public const int MostLooks = 16;
    public const int MostVariants = 16;
    public const int MostPieces = 32;

    public readonly string Path;

    /// <summary>Its matter by its number in the matter table.</summary>
    public int Matter;

    /// <summary>Kilograms of the whole; 0 follows from its matter and its size.</summary>
    public float Mass;
    public PropBodyType Body;

    /// <summary>A still one turns loose when it is knocked so fast; 0 never does.</summary>
    public float Loosens;
    public PropHandleType Handle;

    /// <summary>Whether paths go round it while it is still.</summary>
    public bool IsObstacle = true;

    /// <summary>False keeps it from burning whatever it is made of.</summary>
    public bool Burns = true;

    /// <summary>False keeps it from leaving dust or a scorch where it broke or burnt.</summary>
    public bool Marks = true;
    public PropLook[] Looks = Array.Empty<PropLook>();
    public PropVariant[] Variants = Array.Empty<PropVariant>();
    public PropPart[] Parts = Array.Empty<PropPart>();
    public PropHelper[] Helpers = Array.Empty<PropHelper>();

    /// <summary>Null for one that does not break.</summary>
    public PropBreak? Break;

    public PropFile(string path)
    {
        Path = path;
    }

    /// <summary>The number of the part of the name, or -1.</summary>
    public int FindPart(string name)
    {
        for (int i = 0; i < Parts.Length; i++)
        {
            if (string.Equals(Parts[i].Name, name, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    public int FindLook(string name)
    {
        for (int i = 0; i < Looks.Length; i++)
        {
            if (string.Equals(Looks[i].Name, name, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    public int FindVariant(string name)
    {
        for (int i = 0; i < Variants.Length; i++)
        {
            if (string.Equals(Variants[i].Name, name, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    public int FindHelper(string name)
    {
        for (int i = 0; i < Helpers.Length; i++)
        {
            if (string.Equals(Helpers[i].Name, name, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>The part whose joint the part moves by, itself or one it is on; -1 for one that is part of the prop itself.</summary>
    public int FindMoving(int part)
    {
        int at = part;
        while (at >= 0 && Parts[at].Joint.Type == PropJointType.None)
        {
            at = Parts[at].Parent;
        }

        return at;
    }

    /// <summary>The prop a file's root describes, what is wrong in it added to the problems; null for one with no part.</summary>
    public static PropFile? Read(JsonElement root, string path, Matter.PropMatterTable matter, List<string> problems)
    {
        return PropFileReader.Read(root, path, matter, problems);
    }
}
