using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Landscape;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Vehicles.Files;

namespace Straylight.Editor.Vehicles;

/// <summary>
/// The colours it is painted in: every material of it with a tint and no lamp behind it. Another colour is in a material of the
/// vehicle's own beside its file, and so is the dented one.
/// </summary>
public sealed partial class VehicleEditorViewModel
{
    private const string MaterialEnd = ".slmat";

    // What looks the same on any vehicle: nobody comes to paint it, so it has no row.
    private static readonly string[] Plain = new string[] { "glass", "chrome", "steel", "trim", "tyre" };

    private string _painted = string.Empty;

    public IReadOnlyList<ColorFieldViewModel> Colors { get; private set; } = Array.Empty<ColorFieldViewModel>();

    private void ReadColors()
    {
        string painted = string.Empty;
        List<string> names = new List<string>();
        for (int i = 0; i < _file.Materials.Length; i++)
        {
            VehicleMaterial material = _file.Materials[i];
            Vector3 tint;
            bool isPainted = material.Lit.Length == 0 && Array.IndexOf(Plain, material.Name) < 0;
            if (isPainted && TryReadTint(material.File, out tint))
            {
                names.Add(material.Name);
                painted += material.Name + "\n";
            }
        }

        // A swatch being dragged keeps its row, which only shows another colour.
        if (painted == _painted)
        {
            for (int i = 0; i < Colors.Count; i++)
            {
                Colors[i].Refresh();
            }

            return;
        }

        _painted = painted;
        ColorFieldViewModel[] rows = new ColorFieldViewModel[names.Count];
        for (int i = 0; i < rows.Length; i++)
        {
            string name = names[i];
            string label = char.ToUpperInvariant(name[0]) + name.Substring(1);
            LandscapeColor color = new LandscapeColor(label, GetTint, SetTint);
            rows[i] = new ColorFieldViewModel(color);
            rows[i].Refresh();

            Vector3 GetTint()
            {
                return ReadTint(name);
            }

            void SetTint(Vector3 value)
            {
                WriteTint(name, value);
            }
        }

        Colors = rows;
    }

    private Vector3 ReadTint(string name)
    {
        int material = _file.FindMaterial(name);
        Vector3 tint = Vector3.One;
        if (material >= 0)
        {
            TryReadTint(_file.Materials[material].File, out tint);
        }

        return tint;
    }

    private void WriteTint(string name, Vector3 tint)
    {
        int found = _file.FindMaterial(name);
        if (found < 0)
        {
            return;
        }

        VehicleMaterial material = _file.Materials[found];
        string own = System.IO.Path.ChangeExtension(Path, null) + " " + char.ToUpperInvariant(name[0]) + name.Substring(1);
        History.BeginGroup("Paint");
        string file = Paint(material.File, own + MaterialEnd, tint);
        string dented = material.Dented;
        if (dented.Length > 0 && !dented.StartsWith("Engine/", StringComparison.Ordinal))
        {
            dented = Paint(dented, own + " Dented" + MaterialEnd, tint);
        }

        bool isNew = file != material.File || dented != material.Dented;
        if (isNew)
        {
            _file.Materials[found].File = file;
            _file.Materials[found].Dented = dented;
            Keep();
        }

        History.EndGroup();
        if (!isNew)
        {
            Read();
        }
    }

    /// <summary>Writes the vehicle's own material of the colour, over the one it had; its path.</summary>
    private string Paint(string from, string own, Vector3 tint)
    {
        JsonObject material = new JsonObject();
        if (from == own)
        {
            JsonObject? before = ReadMaterial(from);
            if (before is not null)
            {
                material = before;
            }
        }
        else
        {
            material["parent"] = from;
        }

        JsonObject? parameters = material["parameters"] as JsonObject;
        if (parameters is null)
        {
            parameters = new JsonObject();
            material["parameters"] = parameters;
        }

        parameters["tint"] = new JsonArray(Math.Round(tint.X, 3), Math.Round(tint.Y, 3), Math.Round(tint.Z, 3));
        HoldBeside(own, material);
        return own;
    }

    private bool TryReadTint(string path, out Vector3 tint)
    {
        tint = Vector3.One;
        JsonObject? material = ReadMaterial(path);
        JsonArray? color = material?["parameters"]?["tint"] as JsonArray;
        if (color is null || color.Count < 3)
        {
            return false;
        }

        tint = new Vector3((float)color[0]!, (float)color[1]!, (float)color[2]!);
        return true;
    }

    // As edited where it is the project's, else as the game has it, such as the extension's own.
    private JsonObject? ReadMaterial(string path)
    {
        JsonDocumentOptions options = new JsonDocumentOptions();
        options.CommentHandling = JsonCommentHandling.Skip;
        options.AllowTrailingCommas = true;
        try
        {
            string full = Content.GetFullPath(path);
            if (Content.IsUnsaved(path) || System.IO.File.Exists(full))
            {
                byte[] contents = Content.Read(path);
                return JsonNode.Parse(contents, null, options) as JsonObject;
            }

            ResourceManager resources = _scene.Game.Engine.Resources;
            if (path.Length == 0 || !resources.Exists(path))
            {
                return null;
            }

            using Stream stream = resources.Open(path);
            return JsonNode.Parse(stream, null, options) as JsonObject;
        }
        catch (Exception exception) when (exception is IOException || exception is JsonException)
        {
            return null;
        }
    }
}
