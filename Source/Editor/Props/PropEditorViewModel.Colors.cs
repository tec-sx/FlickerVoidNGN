using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Assets;
using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Landscape;
using Straylight.Extensions.Props.Files;

namespace Straylight.Editor.Props;

/// <summary>
/// The colours of the prop, a row for each paint it wears, and the ways it is painted otherwise. Another colour is in a material of the
/// prop's own beside its file, of the plain prop or of the variant that is shown.
/// </summary>
public sealed partial class PropEditorViewModel
{
    private const string MaterialEnd = ".slmat";

    private string _variant = string.Empty;
    private string _painted = string.Empty;

    /// <summary>The variant that is shown and painted; empty for the plain prop.</summary>
    public string Variant
    {
        get { return _variant; }
    }

    public bool HasVariant
    {
        get { return _variant.Length > 0; }
    }

    public bool HasVariants
    {
        get { return _file.Variants.Length > 0; }
    }

    public bool CanAddVariant
    {
        get { return _file.Variants.Length < PropFile.MostVariants; }
    }

    /// <summary>The plain prop and its variants, by name.</summary>
    public IReadOnlyList<string> Variants { get; private set; } = Array.Empty<string>();

    public int VariantIndex
    {
        get { return _file.FindVariant(_variant) + 1; }
        set
        {
            if (value < 0 || value == VariantIndex)
            {
                return;
            }

            _variant = string.Empty;
            if (value > 0)
            {
                _variant = _file.Variants[value - 1].Name;
            }

            ReadColors();
            OnPropertyChanged(string.Empty);
            _stage?.ShowVariant();
        }
    }

    public IReadOnlyList<ColorFieldViewModel> Colors { get; private set; } = Array.Empty<ColorFieldViewModel>();

    public IReadOnlyList<PropPaintChoice> Paints { get; private set; } = Array.Empty<PropPaintChoice>();

    /// <summary>The project's own materials.</summary>
    public IReadOnlyList<PropPaintChoice> OwnPaints { get; private set; } = Array.Empty<PropPaintChoice>();

    /// <summary>The name of the paint the part chosen wears.</summary>
    public string Paint
    {
        get
        {
            int part = ChosenPart;
            if (part < 0)
            {
                return string.Empty;
            }

            return _file.Looks[_file.Parts[part].Look].Name;
        }
    }

    public string VariantName
    {
        get { return _variant; }
        set
        {
            int variant = _file.FindVariant(_variant);
            string name = (value ?? string.Empty).Trim();
            if (variant < 0 || name.Length == 0 || _file.FindVariant(name) >= 0)
            {
                OnPropertyChanged(nameof(VariantName));
                return;
            }

            _file.Variants[variant].Name = name;
            _variant = name;
            Keep();
            _stage?.ShowVariant();
        }
    }

    /// <summary>Adds another way to paint it, as it is painted now, and shows it.</summary>
    [RelayCommand]
    public void AddVariant()
    {
        if (!CanAddVariant)
        {
            return;
        }

        PropVariant variant = new PropVariant();
        int number = _file.Variants.Length + 2;
        variant.Name = "Colour " + number;
        while (_file.FindVariant(variant.Name) >= 0)
        {
            number++;
            variant.Name = "Colour " + number;
        }

        variant.Files = new string[_file.Looks.Length];
        Array.Fill(variant.Files, string.Empty);
        int shown = _file.FindVariant(_variant);
        if (shown >= 0)
        {
            _file.Variants[shown].Files.CopyTo(variant.Files, 0);
        }

        Array.Resize(ref _file.Variants, _file.Variants.Length + 1);
        _file.Variants[_file.Variants.Length - 1] = variant;
        _variant = variant.Name;
        Keep();
        _stage?.ShowVariant();
    }

    [RelayCommand]
    public void RemoveVariant()
    {
        int variant = _file.FindVariant(_variant);
        if (variant < 0)
        {
            return;
        }

        List<PropVariant> kept = new List<PropVariant>(_file.Variants);
        kept.RemoveAt(variant);
        _file.Variants = kept.ToArray();
        _variant = string.Empty;
        Keep();
        _stage?.ShowVariant();
    }

    // Those the game has, then the project's.
    private void ListPaints()
    {
        List<PropPaintChoice> paints = new List<PropPaintChoice>();
        for (int i = 0; i < PropPaints.Files.Length; i++)
        {
            string file = PropPaints.Files[i];
            JsonObject? material = ReadMaterial(file);
            if (material is not null)
            {
                Vector3 tint = ReadVector(material["parameters"]?["tint"] as JsonArray, new Vector3(0.6f));
                PropPaintChoice paint = new PropPaintChoice(this, file, tint);
                paints.Add(paint);
            }
        }

        Paints = paints;
        List<string> own = PropPaints.FindOwn(Content);
        PropPaintChoice[] owned = new PropPaintChoice[own.Count];
        for (int i = 0; i < owned.Length; i++)
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(own[i]);
            string full = Content.GetFullPath(own[i]);
            AssetEntry picture = new AssetEntry(own[i], name, AssetTypes.Material) { Thumbnail = full };
            owned[i] = new PropPaintChoice(this, own[i], Vector3.One) { Picture = picture };
        }

        OwnPaints = owned;
    }

    // A paint in the prop's own colour is ringed as the one it was made from.
    private void ShowPaint()
    {
        string file = string.Empty;
        int part = ChosenPart;
        if (part >= 0)
        {
            file = _file.Looks[_file.Parts[part].Look].File;
            string? parent = (string?)ReadMaterial(file)?["parent"];
            if (parent is not null && parent.EndsWith(MaterialEnd, StringComparison.Ordinal))
            {
                file = parent;
            }
        }

        for (int i = 0; i < Paints.Count; i++)
        {
            Paints[i].IsChosen = Paints[i].File == file;
        }

        for (int i = 0; i < OwnPaints.Count; i++)
        {
            OwnPaints[i].IsChosen = OwnPaints[i].File == file;
        }
    }

    private void ReadColors()
    {
        string painted = _variant + "\n";
        List<string> names = new List<string>();
        for (int i = 0; i < _file.Looks.Length; i++)
        {
            Vector3 tint;
            string file = GetFile(i);
            if (TryReadTint(file, out tint))
            {
                names.Add(_file.Looks[i].Name);
                painted += _file.Looks[i].Name + "\n";
            }
        }

        for (int i = 0; i < _file.Variants.Length; i++)
        {
            painted += "/" + _file.Variants[i].Name;
        }

        // A colour being dragged keeps its row, which only shows another one.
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
            LandscapeColor color = new LandscapeColor(name, GetTint, SetTint);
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
        List<string> variants = new List<string>();
        variants.Add("Plain");
        for (int i = 0; i < _file.Variants.Length; i++)
        {
            variants.Add(_file.Variants[i].Name);
        }

        if (!IsSame(variants, Variants))
        {
            Variants = variants;
        }
    }

    /// <summary>The material a look has in the variant that is shown.</summary>
    private string GetFile(int look)
    {
        int variant = _file.FindVariant(_variant);
        if (variant >= 0 && _file.Variants[variant].Files[look].Length > 0)
        {
            return _file.Variants[variant].Files[look];
        }

        return _file.Looks[look].File;
    }

    private Vector3 ReadTint(string name)
    {
        int look = _file.FindLook(name);
        Vector3 tint = Vector3.One;
        if (look >= 0)
        {
            string file = GetFile(look);
            TryReadTint(file, out tint);
        }

        return tint;
    }

    private void WriteTint(string name, Vector3 tint)
    {
        int look = _file.FindLook(name);
        if (look < 0)
        {
            return;
        }

        string own = System.IO.Path.ChangeExtension(Path, null);
        int variant = _file.FindVariant(_variant);
        if (variant >= 0)
        {
            own += " " + _variant;
        }

        own += " " + name + MaterialEnd;
        string file = GetFile(look);
        History.BeginGroup("Paint");
        WriteMaterial(file, own, tint);
        bool isNew = file != own;
        if (isNew)
        {
            if (variant >= 0)
            {
                _file.Variants[variant].Files[look] = own;
            }
            else
            {
                _file.Looks[look].File = own;
            }

            Keep();
        }

        History.EndGroup();
        if (!isNew)
        {
            Read();
        }
    }

    /// <summary>Writes a material of the prop's own in the colour, else as the one it was; over the one it had.</summary>
    private void WriteMaterial(string from, string own, Vector3 tint)
    {
        JsonObject material = new JsonObject();
        JsonObject? before = null;
        if (from == own)
        {
            before = ReadMaterial(from);
        }

        if (before is not null)
        {
            material = before;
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

        double red = Math.Round(tint.X, 3);
        double green = Math.Round(tint.Y, 3);
        double blue = Math.Round(tint.Z, 3);
        parameters["tint"] = new JsonArray(red, green, blue);
        HoldBeside(own, material);
    }

    private bool TryReadTint(string path, out Vector3 tint)
    {
        JsonArray? color = ReadMaterial(path)?["parameters"]?["tint"] as JsonArray;
        tint = ReadVector(color, Vector3.One);
        return color is not null && color.Count >= 3;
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

            if (path.Length == 0 || !Resources.Exists(path))
            {
                return null;
            }

            using Stream stream = Resources.Open(path);
            return JsonNode.Parse(stream, null, options) as JsonObject;
        }
        catch (Exception exception) when (exception is IOException || exception is JsonException)
        {
            return null;
        }
    }
}
