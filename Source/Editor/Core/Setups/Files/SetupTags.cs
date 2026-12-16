using System;

using Straylight.Framework.Rules;

namespace Straylight.Editor.Core.Setups.Files;

/// <summary>The edited game's tags by name, as the setup editor's lists and chips show and take them; the game's registry once one is read.</summary>
public static class SetupTags
{
    private static TagRegistry s_registry = new TagRegistry();

    public static TagRegistry Registry
    {
        get
        {
            return s_registry;
        }
    }

    /// <summary>Names tags by the registry of the game whose files are edited.</summary>
    public static void Use(TagRegistry registry)
    {
        s_registry = registry;
    }

    public static string Name(Tag tag)
    {
        if (tag.IsNone)
        {
            return "";
        }

        return s_registry.GetName(tag);
    }

    /// <summary>The tag of the name, declared when the game has none yet; none for an empty name or one that is not a tag's.</summary>
    public static Tag Get(string name)
    {
        if (name.Length == 0)
        {
            return Tag.None;
        }

        try
        {
            return s_registry.Declare(name);
        }
        catch (ArgumentException)
        {
            return Tag.None;
        }
    }
}
