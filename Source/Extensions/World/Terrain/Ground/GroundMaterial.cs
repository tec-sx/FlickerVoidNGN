using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Services.Resources;

namespace Straylight.Extensions.Terrain.Ground;

/// <summary>
/// The content check of a ground's material, by its files alone: one of the master <c>Ground</c>, itself or through its parents, with
/// a painting for each of the ground's layers and none for the whole, which would take the place of the ground's own picture.
/// </summary>
internal static class GroundMaterial
{
    public const string Master = "Extensions/Terrain/Masters/Ground.slmaster";

    private const string WholeTexture = "texture";

    public static void Check(ResourceManager resources, TerrainHead head, string ground, List<string> problems)
    {
        HashSet<string> set = new HashSet<string>(StringComparer.Ordinal);
        HashSet<string> visited = new HashSet<string>(ResourcePath.Comparer);
        string? path = head.Material;
        while (path is not null && !MasterFile.IsMaster(path))
        {
            if (!visited.Add(path))
            {
                problems.Add(ground + ": the parents of its material come back to " + path + ".");
                return;
            }

            MaterialFile material;
            try
            {
                using Stream file = resources.Open(path);
                using JsonDocument document = MaterialJson.Parse(file, path);
                material = MaterialJson.ReadMaterial(document.RootElement, path);
            }
            catch (Exception exception) when (exception is ResourceException || exception is IOException)
            {
                problems.Add(ground + ": its material " + path + " can't be read: " + exception.Message);
                return;
            }

            foreach (KeyValuePair<string, JsonElement> parameter in material.Parameters)
            {
                if (parameter.Value.ValueKind == JsonValueKind.String)
                {
                    set.Add(parameter.Key);
                }
            }

            path = material.Parent;
        }

        if (path is null || !ResourcePath.Comparer.Equals(path, Master))
        {
            problems.Add(ground + ": its material " + head.Material + " is not one of " + Master + ", so its layers don't show.");
            return;
        }

        if (set.Contains(WholeTexture))
        {
            problems.Add(ground + ": its material " + head.Material + " sets " + WholeTexture + ", which takes the place of the ground's own colour.");
        }

        ReadOnlySpan<TerrainLayer> layers = head.Layers;
        for (int i = 0; i < layers.Length; i++)
        {
            string slot = "layer" + i.ToString(CultureInfo.InvariantCulture);
            if (!set.Contains(slot))
            {
                problems.Add(ground + ": the layer " + layers[i].Name + " has no painting, as its material " + head.Material + " sets no " + slot + ".");
            }
        }
    }
}
