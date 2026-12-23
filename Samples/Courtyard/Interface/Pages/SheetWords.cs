using Straylight.Framework.Rules;

namespace Straylight.Samples.Courtyard.Interface.Pages;

/// <summary>The words of a sheet page's groups.</summary>
internal static class SheetWords
{
    /// <summary>The last name of a tag in capitals: SKILL for Skill; empty for none.</summary>
    public static string LastName(TagRegistry tags, Tag tag)
    {
        if (tag.IsNone)
        {
            return string.Empty;
        }

        string name = tags.GetName(tag);
        int dot = name.LastIndexOf('.');
        return name.Substring(dot + 1).ToUpperInvariant();
    }
}
