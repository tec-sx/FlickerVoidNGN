using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Assets;
using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Landscape;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Game;
using Straylight.Extensions.Foliage.Plants;

namespace Straylight.Editor.Plants;

/// <summary>
/// The New Plant creator and the editor of a plant's file: a gallery of the habits to start from, the numbers the eye sees, and the plant
/// turning in a wind and a season that are the preview's alone. Every edit is in the file's unsaved contents at once.
/// </summary>
public sealed partial class PlantEditorViewModel : ObservableObject, IDisposable
{
    private const float TurnSpeed = 0.5f;
    private const string LeafEnd = " Leaf.slmat";

    // What the leaf materials turn to when no file says another colour.
    private static readonly Vector3 LeafAutumn = new Vector3(0.62f, 0.26f, 0.05f);
    private static readonly Vector3 GrassAutumn = new Vector3(0.5f, 0.36f, 0.13f);

    private readonly UnsavedContent _content;
    private readonly PlantPreview _preview;
    private readonly List<string> _problems = new List<string>();
    private readonly Random _random = new Random();
    private PlantDocument _document;
    private PlantTraits _traits;
    private PlantPicture? _picture;
    private string _text = string.Empty;
    private float _turn = 0.5f;
    private int _undrawn;

    public PlantEditorViewModel(UnsavedContent content, EditorScene scene, string path)
    {
        _content = content;
        _preview = new PlantPreview(scene);
        _document = new PlantDocument(content, path);
        Path = path;
        Name = System.IO.Path.GetFileNameWithoutExtension(path);
        PlantHabitType[] habits = Enum.GetValues<PlantHabitType>();
        PlantHabitChoice[] choices = new PlantHabitChoice[habits.Length];
        for (int i = 0; i < habits.Length; i++)
        {
            choices[i] = new PlantHabitChoice(this, habits[i]);
        }

        Habits = choices;
        Summer = MakeColor("Summer", GetSummer, SetSummer);
        Autumn = MakeColor("Autumn", GetAutumn, SetAutumn);
        BlossomColor = MakeColor("Blossom", GetBlossom, SetBlossom);
        Bark = MakeColor("Bark", GetBark, SetBark);
        content.Restored += HandleRestored;
        Read();
    }

    public string Path { get; }

    public string Name { get; }

    public IReadOnlyList<PlantHabitChoice> Habits { get; }

    public ColorFieldViewModel Summer { get; }

    public ColorFieldViewModel Autumn { get; }

    public ColorFieldViewModel BlossomColor { get; }

    public ColorFieldViewModel Bark { get; }

    /// <summary>The plant as it stands now; null until it is drawn, and where the game draws nothing.</summary>
    public PlantPicture? Picture
    {
        get { return _picture; }
        private set { SetProperty(ref _picture, value); }
    }

    /// <summary>Metres a second the preview's wind blows; in no file.</summary>
    [ObservableProperty]
    public partial double Wind { get; set; } = 4;

    /// <summary>The preview's season in percent: 0 in summer, 50 in full colour, 100 bare; in no file.</summary>
    [ObservableProperty]
    public partial double Season { get; set; }

    [ObservableProperty]
    public partial bool IsTurning { get; set; } = true;

    public double Height
    {
        get { return Math.Round(_traits.Height, 2); }
        set { Write("height", null, Math.Round(value, 2)); }
    }

    /// <summary>How wide it is: for wood the reach of its limbs in percent of its height, for a tuft its width in centimetres.</summary>
    public double Crown
    {
        get
        {
            if (_traits.Lengths.Length == 0)
            {
                return 0;
            }

            return Math.Round(_traits.Lengths[0] * 100.0);
        }
        set
        {
            if (_traits.Lengths.Length == 0)
            {
                return;
            }

            double width = value / 100;
            if (_traits.IsTuft)
            {
                Write("tuft", "width", width);
                return;
            }

            JsonArray lengths = new JsonArray(width);
            for (int i = 1; i < _traits.Lengths.Length; i++)
            {
                lengths.Add(Math.Round(_traits.Lengths[i], 3));
            }

            Write("branches", "length", lengths);
        }
    }

    public string CrownUnit
    {
        get
        {
            if (_traits.IsTuft)
            {
                return "cm";
            }

            return "%";
        }
    }

    public double CrownMost
    {
        get
        {
            if (_traits.IsTuft)
            {
                return 200;
            }

            return 400;
        }
    }

    /// <summary>How much of the sky shows through it, in percent.</summary>
    public double Openness
    {
        get { return Math.Round(100 - (_traits.Leaves * 100.0 / MostLeaves)); }
        set
        {
            int leaves = (int)Math.Round((100 - value) * MostLeaves / 100);
            if (_traits.IsTuft)
            {
                Write("tuft", "cards", Math.Max(leaves, 1));
                return;
            }

            Write("leaves", "clumps", leaves);
        }
    }

    /// <summary>A clump of leaves across, in metres.</summary>
    public double LeafSize
    {
        get { return Math.Round(_traits.LeafSize, 2); }
        set { Write("leaves", "size", Math.Round(value, 2)); }
    }

    /// <summary>How many clumps are blossom, in percent.</summary>
    public double Blossom
    {
        get { return Math.Round(_traits.Blossom * 100.0); }
        set { Write("leaves", "blossom", value / 100); }
    }

    /// <summary>The flowers or heads of a tuft.</summary>
    public double Heads
    {
        get { return _traits.Blossom; }
        set { Write("tuft", "heads", (int)value); }
    }

    /// <summary>How many different individuals grow of it.</summary>
    public int VariantIndex
    {
        get { return _traits.Variants - 1; }
        set
        {
            if (value >= 0 && value != VariantIndex)
            {
                Write("variants", null, value + 1);
            }
        }
    }

    public double Seed
    {
        get { return _traits.Seed; }
        set { Write("seed", null, (int)value); }
    }

    public bool IsTuft
    {
        get { return _traits.IsTuft; }
    }

    public bool HasWood
    {
        get { return !_traits.IsTuft; }
    }

    public bool HasLeaves
    {
        get { return _traits.Leaves > 0; }
    }

    /// <summary>Whether its leaves turn; needles and scales stay as they are.</summary>
    public bool Turns
    {
        get { return HasLeaves && !_traits.LeafMaterial.Contains("Evergreen", StringComparison.Ordinal); }
    }

    public bool HasBlossom
    {
        get { return _traits.Blossom > 0; }
    }

    public string SeasonName
    {
        get
        {
            if (Season < 15)
            {
                return "summer";
            }

            if (Season < 65)
            {
                return "autumn";
            }

            return "winter";
        }
    }

    /// <summary>What is wrong in the file, a line each.</summary>
    public string Problems
    {
        get { return string.Join("\n", _problems); }
    }

    public bool HasProblems
    {
        get { return _problems.Count > 0; }
    }

    private int MostLeaves
    {
        get
        {
            if (_traits.IsTuft)
            {
                return PlantTraits.MostBlades;
            }

            return PlantTraits.MostClumps;
        }
    }

    [RelayCommand]
    public void RollSeed()
    {
        Seed = _random.Next(1, 10000);
    }

    /// <summary>Begins again from a habit's numbers: what the file said of the shape is gone, its species and seed stay.</summary>
    public void Start(PlantHabitType habit)
    {
        if (habit == _traits.Habit)
        {
            return;
        }

        JsonObject plant = _document.Plant;
        List<string> fields = new List<string>();
        foreach (KeyValuePair<string, JsonNode?> field in plant)
        {
            if (field.Key != "$schema" && field.Key != "species" && field.Key != "seed")
            {
                fields.Add(field.Key);
            }
        }

        for (int i = 0; i < fields.Count; i++)
        {
            plant.Remove(fields[i]);
        }

        plant["habit"] = habit.ToString().ToLowerInvariant();
        _document.Hold();
        Read();
    }

    /// <summary>Draws the plant so many seconds on and so large, and a habit's tile that is not drawn yet.</summary>
    public void Draw(float seconds, int width, int height)
    {
        if (_undrawn < Habits.Count)
        {
            PlantHabitChoice habit = Habits[_undrawn];
            _undrawn++;
            habit.Picture = _preview.DrawTile("{ \"habit\": \"" + habit.Name + "\", \"seed\": 4 }");
        }

        if (IsTurning)
        {
            _turn = (_turn + (seconds * TurnSpeed)) % MathF.Tau;
        }

        float season = (float)Season / 50;
        float turned = Math.Clamp(season, 0, 1);
        float fallen = Math.Clamp(season - 1, 0, 1);
        List<string> problems = new List<string>();
        Picture = _preview.DrawText(_text, problems, _turn, (float)Wind, turned, fallen, width, height);
    }

    public void Dispose()
    {
        _content.Restored -= HandleRestored;
        _preview.Dispose();
    }

    partial void OnSeasonChanged(double value)
    {
        OnPropertyChanged(nameof(SeasonName));
    }

    private static ColorFieldViewModel MakeColor(string label, Func<Vector3> get, Action<Vector3> set)
    {
        LandscapeColor color = new LandscapeColor(label, get, set);
        return new ColorFieldViewModel(color);
    }

    private static JsonArray ToArray(Vector3 color)
    {
        return new JsonArray(Math.Round(color.X, 3), Math.Round(color.Y, 3), Math.Round(color.Z, 3));
    }

    private Vector3 GetSummer()
    {
        return _traits.LeafColor;
    }

    private void SetSummer(Vector3 color)
    {
        JsonArray numbers = ToArray(color);
        Write("colors", "leaf", numbers);
    }

    private Vector3 GetBlossom()
    {
        return _traits.BlossomColor;
    }

    private void SetBlossom(Vector3 color)
    {
        JsonArray numbers = ToArray(color);
        Write("colors", "blossom", numbers);
    }

    private Vector3 GetBark()
    {
        return _traits.BarkColor;
    }

    private void SetBark(Vector3 color)
    {
        JsonArray numbers = ToArray(color);
        Write("colors", "bark", numbers);
    }

    // The leaves' material turns them: a plant with a colour of its own has a material of its own beside it.
    private Vector3 GetAutumn()
    {
        JsonArray? color = null;
        if (IsOwnMaterial())
        {
            byte[] contents = _content.Read(_traits.LeafMaterial);
            JsonNode? material = JsonNode.Parse(contents);
            color = material?["parameters"]?["autumn"] as JsonArray;
        }

        if (color is not null && color.Count == 3)
        {
            return new Vector3(ReadAt(color, 0), ReadAt(color, 1), ReadAt(color, 2));
        }

        if (_traits.IsTuft)
        {
            return GrassAutumn;
        }

        return LeafAutumn;
    }

    private void SetAutumn(Vector3 color)
    {
        string path = System.IO.Path.ChangeExtension(Path, null) + LeafEnd;
        JsonObject material = new JsonObject();
        if (IsOwnMaterial())
        {
            byte[] before = _content.Read(path);
            material = (JsonObject)JsonNode.Parse(before)!;
        }
        else
        {
            material["parent"] = _traits.LeafMaterial;
            material["parameters"] = new JsonObject();
        }

        material["parameters"]!["autumn"] = ToArray(color);
        string text = material.ToJsonString();
        byte[] contents = Encoding.UTF8.GetBytes(text);
        _content.Edit(path, contents);
        if (!IsOwnMaterial())
        {
            Write("materials", "leaf", path);
        }
    }

    private bool IsOwnMaterial()
    {
        return _traits.LeafMaterial == System.IO.Path.ChangeExtension(Path, null) + LeafEnd;
    }

    private static float ReadAt(JsonArray numbers, int index)
    {
        JsonNode? number = numbers[index];
        if (number is null)
        {
            return 0;
        }

        return number.GetValue<float>();
    }

    private void Write(string field, string? inner, JsonNode value)
    {
        JsonObject plant = _document.Plant;
        if (inner is null)
        {
            plant[field] = value;
        }
        else
        {
            JsonObject? inside = plant[field] as JsonObject;
            if (inside is null)
            {
                inside = new JsonObject();
                plant[field] = inside;
            }

            inside[inner] = value;
        }

        _document.Hold();
        Read();
    }

    private void HandleRestored(string fullPath)
    {
        string own = _content.GetFullPath(Path);
        if (!ContentManager.PathComparer.Equals(own, fullPath))
        {
            return;
        }

        if (!File.Exists(own) && !_content.IsUnsaved(Path))
        {
            return;
        }

        _document = new PlantDocument(_content, Path);
        Read();
    }

    private void Read()
    {
        _text = _document.Plant.ToJsonString();
        _problems.Clear();
        _traits = PlantTraits.Read(_text, _problems);
        for (int i = 0; i < Habits.Count; i++)
        {
            Habits[i].IsChosen = Habits[i].Habit == _traits.Habit;
        }

        Summer.Refresh();
        Autumn.Refresh();
        BlossomColor.Refresh();
        Bark.Refresh();
        OnPropertyChanged(string.Empty);
    }
}
