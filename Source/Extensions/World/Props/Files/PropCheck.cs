using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Props.Matter;

namespace Straylight.Extensions.Props.Files;

/// <summary>What a prop's file asks for that would look or behave badly in a game, told when the content is checked.</summary>
internal static class PropCheck
{
    public static void Tell(PropFile file, PropLibrary library, PropMatterTable matter, ResourceManager resources)
    {
        for (int i = 0; i < file.Looks.Length; i++)
        {
            CheckFile(file, library, resources, file.Looks[i].File);
            CheckFile(file, library, resources, file.Looks[i].Worn);
            CheckFile(file, library, resources, file.Looks[i].Burnt);
            for (int variant = 0; variant < file.Variants.Length; variant++)
            {
                CheckFile(file, library, resources, file.Variants[variant].Files[i]);
            }
        }

        for (int i = 0; i < file.Helpers.Length; i++)
        {
            CheckFile(file, library, resources, file.Helpers[i].GlowFile);
            CheckFile(file, library, resources, file.Helpers[i].Sound);
        }

        PropMatter stuff = matter.Get(file.Matter);
        CheckFile(file, library, resources, stuff.Soft);
        CheckFile(file, library, resources, stuff.Hard);
        CheckFile(file, library, resources, stuff.Scrape);
        CheckFile(file, library, resources, stuff.Break);
        CheckFile(file, library, resources, stuff.Mark);
        if (file.Break is not null && file.Break.Speed <= 0 && stuff.BreakSpeed <= 0 && file.Break.Parts.Length == 0)
        {
            library.Warn(file.Path + ": it has a break, but neither it nor its matter says how fast a knock breaks it.");
        }
    }

    private static void CheckFile(PropFile file, PropLibrary library, ResourceManager resources, string? path)
    {
        if (!string.IsNullOrEmpty(path) && !resources.Exists(path))
        {
            library.Warn(file.Path + ": " + path + ", which it names, can't be found.");
        }
    }
}
