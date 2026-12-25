using System;
using System.Collections.Generic;
using System.IO;

using Straylight.Editor.Assets;
using Straylight.Extensions.Props.Files;
using Straylight.Extensions.Vehicles.Files;

namespace Straylight.Editor.Props;

/// <summary>
/// What a part can be painted with, by the materials' files: the woods, paints, glazes, metals, stone, cloth, leather and glass there
/// are for every game, and the project's own materials.
/// </summary>
public static class PropPaints
{
    private const string Props = "Extensions/Props/Materials/";
    private const string Engine = "Engine/Rendering/Materials/";
    private const string End = ".slmat";

    public static readonly string[] Files = new string[]
    {
        Props + "Pine" + End, Props + "Oak" + End, Props + "Dark Wood" + End, Props + "Red Paint" + End, Props + "Teal Paint" + End,
        Engine + "Painted Metal" + End, Props + "Cream Glaze" + End, Props + "Blue Glaze" + End, Props + "Clay" + End, Engine + "Brick" + End,
        Engine + "Stone" + End, Engine + "Brass" + End, Engine + "Steel" + End, Engine + "Chrome" + End, Props + "Iron" + End,
        Props + "Wicker" + End, Props + "Sackcloth" + End, Engine + "Fabric" + End, Props + "Red Leather" + End, Props + "Green Leather" + End,
        Props + "Pages" + End, Props + "Lamp Shade" + End, Engine + "Wax" + End, Engine + "Plastic" + End, Engine + "Rubber" + End,
        Props + "Clear Glass" + End, Engine + "Bottle" + End,
    };

    private static readonly string[] Searched = new string[] { End, PropFile.Extension, VehicleFile.Extension };

    /// <summary>The project's materials, without those a creation keeps for itself: the colours beside its file, named after it.</summary>
    public static List<string> FindOwn(UnsavedContent content)
    {
        ContentFileFinder finder = new ContentFileFinder(content);
        IReadOnlyList<string> files = finder.Find(Searched);
        List<string> own = new List<string>();
        for (int i = 0; i < files.Count; i++)
        {
            if (files[i].EndsWith(End, StringComparison.OrdinalIgnoreCase) && !IsKept(files, files[i]))
            {
                own.Add(files[i]);
            }
        }

        return own;
    }

    private static bool IsKept(IReadOnlyList<string> files, string material)
    {
        for (int i = 0; i < files.Count; i++)
        {
            string name = Path.ChangeExtension(files[i], null) + " ";
            if (!files[i].EndsWith(End, StringComparison.OrdinalIgnoreCase) && material.StartsWith(name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
