using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

using Straylight.Engine.Services.Resources;

namespace Straylight.Editor.Core.Architect;

/// <summary>
/// The fittings the game's content offers: every entity template whose first entity has a <c>fitting</c> row, the plain pack and the
/// game's own packs alike, each pack being the folder its templates are in.
/// </summary>
public static class FittingCatalog
{
    public const string TemplatePattern = "*.slentity";

    /// <summary>The fittings found, by pack and then by name.</summary>
    public static List<FittingChoice> Find(ResourceManager resources)
    {
        List<FittingChoice> found = new List<FittingChoice>();
        string[] paths = resources.List(string.Empty, TemplatePattern);
        for (int i = 0; i < paths.Length; i++)
        {
            string text;
            try
            {
                text = resources.ReadText(paths[i]);
            }
            catch (IOException)
            {
                continue;
            }

            FittingChoice? choice = Read(paths[i], text);
            if (choice is not null)
            {
                found.Add(choice);
            }
        }

        return found;
    }

    /// <summary>The fitting a template's text offers, or null when its first entity has no fitting row or the text is no template.</summary>
    public static FittingChoice? Read(string path, string text)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(text);
        }
        catch (JsonException)
        {
            return null;
        }

        using (document)
        {
            JsonElement root = document.RootElement;
            JsonElement entities;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("entities", out entities))
            {
                return null;
            }

            if (entities.ValueKind != JsonValueKind.Array || entities.GetArrayLength() == 0)
            {
                return null;
            }

            JsonElement first = entities[0];
            JsonElement row;
            if (first.ValueKind != JsonValueKind.Object || !first.TryGetProperty("fitting", out row))
            {
                return null;
            }

            string name = Path.GetFileNameWithoutExtension(path);
            JsonElement named;
            if (first.TryGetProperty("name", out named) && named.ValueKind == JsonValueKind.String)
            {
                name = named.GetString() ?? name;
            }

            string folder = Path.GetDirectoryName(path) ?? string.Empty;
            string pack = Path.GetFileName(folder);
            FittingChoice choice = new FittingChoice(path, name, pack);
            choice.Width = ReadNumber(row, "width", choice.Width);
            choice.Height = ReadNumber(row, "height", choice.Height);
            choice.Lift = ReadNumber(row, "lift", choice.Lift);
            JsonElement anchor;
            if (row.TryGetProperty("anchor", out anchor) && anchor.ValueKind == JsonValueKind.String)
            {
                choice.Anchor = anchor.GetString() ?? choice.Anchor;
            }

            return choice;
        }
    }

    private static float ReadNumber(JsonElement row, string key, float fallback)
    {
        JsonElement value;
        if (row.TryGetProperty(key, out value) && value.ValueKind == JsonValueKind.Number)
        {
            return value.GetSingle();
        }

        return fallback;
    }
}
