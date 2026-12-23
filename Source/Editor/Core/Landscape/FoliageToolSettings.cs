using System;
using System.Collections.Generic;
using System.Numerics;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Game;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Foliage;
using Straylight.Extensions.Foliage.Placing;
using Straylight.Extensions.Terrain;

namespace Straylight.Editor.Core.Landscape;

/// <summary>
/// The palette of the plants' tools: every plant of the project as a tile, those in hand, and by what rule each is planted. The painted
/// plants' own palette is read as a scene is opened and written as its rules are painted with; with an area in hand the tiles are the
/// area's plants, written to it at once.
/// </summary>
public sealed partial class FoliageToolSettings : ObservableObject
{
    private const float MostHeight = 10000;

    private List<FoliagePlantChoice> _plants = new List<FoliagePlantChoice>();
    private readonly List<string> _layers = new List<string>();
    private LandscapeMode? _mode;
    private FoliageAreaTool? _area;
    private PlantPreview? _preview;
    private EditorView? _readView;
    private string? _readScene;
    private FoliageToolType _type;
    private FoliageSelectTool? _select;
    private FoliagePlantChoice? _active;
    private int _drawnVersion = -1;
    private EditorView? _drawnView;

    /// <summary>The project's plants, in the order of their names.</summary>
    public IReadOnlyList<FoliagePlantChoice> Plants
    {
        get { return _plants; }
    }

    /// <summary>The plants in hand.</summary>
    public IReadOnlyList<FoliagePlantChoice> Chosen { get; private set; } = Array.Empty<FoliagePlantChoice>();

    /// <summary>The plant whose rule shows: the one chosen last.</summary>
    public FoliagePlantChoice? Active
    {
        get { return _active; }
    }

    public string ActiveName
    {
        get
        {
            if (_active is null)
            {
                return string.Empty;
            }

            return _active.Name;
        }
    }

    public string Summary
    {
        get
        {
            if (_area is not null && _area.Entity is not null)
            {
                return _area.Entity.Name;
            }

            FoliageField? painted = Document.Field;
            if (painted is null)
            {
                return "none painted";
            }

            return painted.Count.ToString("N0") + " painted";
        }
    }

    public bool HasPlants
    {
        get { return _plants.Count > 0; }
    }

    /// <summary>Whether the rule's rows show: a tool that lays plants is in hand, and a plant to lay.</summary>
    public bool ShowsRule
    {
        get { return _active is not null && (_type == FoliageToolType.Paint || _type == FoliageToolType.Area); }
    }

    public bool ShowsShares
    {
        get { return Chosen.Count > 0 && (_type == FoliageToolType.Paint || _type == FoliageToolType.Area); }
    }

    public bool ShowsSingle
    {
        get { return _type == FoliageToolType.Single; }
    }

    public bool ShowsPicked
    {
        get { return _type == FoliageToolType.Select; }
    }

    public bool ShowsFollows
    {
        get { return _type == FoliageToolType.Paint; }
    }

    /// <summary>Whether Paint keeps to the rules, or lays wherever there is ground.</summary>
    [ObservableProperty]
    public partial bool FollowsRules { get; set; } = true;

    /// <summary>The size and turn of what Single stands; the turn is picked at random for a click without a drag.</summary>
    [ObservableProperty]
    public partial double SingleScale { get; set; } = 1;

    [ObservableProperty]
    public partial bool TurnsAtRandom { get; set; } = true;

    [ObservableProperty]
    public partial double SingleTurn { get; set; }

    /// <summary>The names of the ground's layers after "Any".</summary>
    public IReadOnlyList<string> Layers
    {
        get { return _layers; }
    }

    public int LayerIndex
    {
        get { return Math.Max(_layers.IndexOf(Rule.Layer), 0); }
        set
        {
            if (value < 0 || value == LayerIndex)
            {
                return;
            }

            PlantRule rule = Rule;
            rule.Layer = string.Empty;
            if (value > 0)
            {
                rule.Layer = _layers[value];
            }

            SetRule(in rule);
        }
    }

    public bool HasLayer
    {
        get { return Rule.Layer is not null && Rule.Layer.Length > 0; }
    }

    /// <summary>Metres between neighbours at a share of 100 %.</summary>
    public double Spacing
    {
        get { return Math.Round(FindSpacing(), 2); }
        set
        {
            PlantRule rule = Rule;
            rule.Spacing = (float)value;
            SetRule(in rule);
        }
    }

    /// <summary>Degrees of the ground it grows on.</summary>
    public double SlopeLeast
    {
        get { return Rule.Slope.X; }
        set
        {
            PlantRule rule = Rule;
            rule.Slope.X = MathF.Min((float)value, rule.Slope.Y);
            SetRule(in rule);
        }
    }

    public double SlopeMost
    {
        get { return Rule.Slope.Y; }
        set
        {
            PlantRule rule = Rule;
            rule.Slope.Y = MathF.Max((float)value, rule.Slope.X);
            SetRule(in rule);
        }
    }

    /// <summary>Heights in the world; empty for no bound.</summary>
    public double HeightLeast
    {
        get { return ToBound(Rule.Altitude.X, -MostHeight); }
        set
        {
            PlantRule rule = Rule;
            rule.Altitude.X = MathF.Min((float)value, rule.Altitude.Y);
            SetRule(in rule);
        }
    }

    public double HeightMost
    {
        get { return ToBound(Rule.Altitude.Y, MostHeight); }
        set
        {
            PlantRule rule = Rule;
            rule.Altitude.Y = MathF.Max((float)value, rule.Altitude.X);
            SetRule(in rule);
        }
    }

    /// <summary>How much of the ground must be the layer, in percent.</summary>
    public double LayerLeast
    {
        get { return Math.Round(Rule.LayerLeast * 100.0); }
        set
        {
            PlantRule rule = Rule;
            rule.LayerLeast = (float)(value / 100);
            SetRule(in rule);
        }
    }

    /// <summary>Metres from the water's edge; empty for any.</summary>
    public double ShoreLeast
    {
        get { return Rule.Shore.X; }
        set
        {
            PlantRule rule = Rule;
            rule.Shore.X = MathF.Min((float)value, rule.Shore.Y);
            SetRule(in rule);
        }
    }

    public double ShoreMost
    {
        get { return ToBound(Rule.Shore.Y, PlantRule.MostShore); }
        set
        {
            PlantRule rule = Rule;
            rule.Shore.Y = MathF.Max((float)value, rule.Shore.X);
            SetRule(in rule);
        }
    }

    /// <summary>Metres of water it stands in; none to none for dry ground.</summary>
    public double DepthLeast
    {
        get { return Math.Round(Rule.Depth.X, 2); }
        set
        {
            PlantRule rule = Rule;
            rule.Depth.X = MathF.Min((float)value, rule.Depth.Y);
            SetRule(in rule);
        }
    }

    public double DepthMost
    {
        get { return Math.Round(Rule.Depth.Y, 2); }
        set
        {
            PlantRule rule = Rule;
            rule.Depth.Y = MathF.Max((float)value, rule.Depth.X);
            SetRule(in rule);
        }
    }

    /// <summary>Metres across the patches it grows in, and how far it thins between them.</summary>
    public double PatchSize
    {
        get { return Rule.Noise.X; }
        set
        {
            PlantRule rule = Rule;
            rule.Noise.X = (float)value;
            SetRule(in rule);
        }
    }

    public double PatchStrength
    {
        get { return Math.Round(Rule.Noise.Y * 100.0); }
        set
        {
            PlantRule rule = Rule;
            rule.Noise.Y = (float)(value / 100);
            SetRule(in rule);
        }
    }

    /// <summary>Metres round it left free of its own kind, and of what an area places after it.</summary>
    public double KeepsClear
    {
        get { return Math.Round(Rule.KeepsClear, 2); }
        set
        {
            PlantRule rule = Rule;
            rule.KeepsClear = (float)value;
            SetRule(in rule);
        }
    }

    public double ScaleLeast
    {
        get { return Math.Round(FindScale().X, 2); }
        set
        {
            PlantRule rule = Rule;
            rule.Scale = new Vector2(MathF.Min((float)value, FindScale().Y), FindScale().Y);
            SetRule(in rule);
        }
    }

    public double ScaleMost
    {
        get { return Math.Round(FindScale().Y, 2); }
        set
        {
            PlantRule rule = Rule;
            rule.Scale = new Vector2(FindScale().X, MathF.Max((float)value, FindScale().X));
            SetRule(in rule);
        }
    }

    /// <summary>The plants picked with Select.</summary>
    public string PickedText
    {
        get
        {
            if (_select is null || _select.Picked.Count == 0)
            {
                return "none";
            }

            return _select.Picked.Count.ToString("N0");
        }
    }

    public bool HasPicked
    {
        get { return _select is not null && _select.Picked.Count > 0; }
    }

    public string ReplaceText
    {
        get { return "Replace with " + ActiveName; }
    }

    public bool CanReplace
    {
        get { return HasPicked && _active is not null; }
    }

    /// <summary>The scale of the plants picked; empty when they differ.</summary>
    public double PickedScale
    {
        get
        {
            if (_select is null)
            {
                return double.NaN;
            }

            return _select.ReadScale();
        }
        set
        {
            _select?.SetScale((float)value);
            Tell();
        }
    }

    /// <summary>Degrees the plants picked are turned; empty when they differ.</summary>
    public double PickedTurn
    {
        get
        {
            if (_select is null)
            {
                return double.NaN;
            }

            return _select.ReadTurn();
        }
        set
        {
            _select?.SetTurn((float)value);
            Tell();
        }
    }

    /// <summary>The document of the plants painted in the scene.</summary>
    public FoliageDocument Document
    {
        get { return _mode!.Plants; }
    }

    private PlantRule Rule
    {
        get
        {
            if (_active is null)
            {
                return default;
            }

            return _active.Rule;
        }
    }

    /// <summary>Shows the rows of a tool as it is taken; an area tool gives itself, as its area's plants are the tiles then.</summary>
    public void Show(LandscapeMode mode, FoliageToolType type, FoliageAreaTool? area, FoliageSelectTool? select)
    {
        _mode = mode;
        _type = type;
        _area = area;
        _select = select;
        ReadPlants();
        ReadLayers();
        if (area is not null)
        {
            ReadArea();
            return;
        }

        Tell();
    }

    /// <summary>Draws the picture of one more plant, so opening the palette never holds the view; each again when a plant's file changed.</summary>
    public void DrawPicture()
    {
        FoliageExtension? extension = Document.Extension;
        if (extension is null)
        {
            return;
        }

        if (extension.Library.Version != _drawnVersion || _mode!.Scene.View != _drawnView)
        {
            _drawnVersion = extension.Library.Version;
            _drawnView = _mode!.Scene.View;
            for (int i = 0; i < _plants.Count; i++)
            {
                _plants[i].IsDrawn = false;
            }
        }

        for (int i = 0; i < _plants.Count; i++)
        {
            if (!_plants[i].IsDrawn)
            {
                if (_preview is null)
                {
                    _preview = new PlantPreview(_mode!.Scene);
                }

                _plants[i].IsDrawn = true;
                _plants[i].Picture = _preview.DrawFile(_plants[i].Path);
                return;
            }
        }
    }

    public void Toggle(FoliagePlantChoice plant)
    {
        // A click on a chosen plant shows its rule first; a second one lets it go.
        if (plant.IsChosen && plant != _active)
        {
            Activate(plant);
        }
        else
        {
            plant.IsChosen = !plant.IsChosen;
            Collect();
            if (plant.IsChosen)
            {
                Activate(plant);
            }
            else
            {
                FoliagePlantChoice? next = null;
                if (Chosen.Count > 0)
                {
                    next = Chosen[Chosen.Count - 1];
                }

                Activate(next);
            }

            WriteArea();
        }

        Tell();
    }

    /// <summary>Gives a plant another rule, and the area in hand with it.</summary>
    public void SetRule(FoliagePlantChoice plant, in PlantRule rule)
    {
        if (plant.Rule.Equals(rule))
        {
            return;
        }

        plant.Rule = rule;
        plant.Tell();
        WriteArea();
        Tell();
    }

    /// <summary>The rules of the plants in hand.</summary>
    public PlantRule[] GetRules()
    {
        PlantRule[] rules = new PlantRule[Chosen.Count];
        for (int i = 0; i < rules.Length; i++)
        {
            rules[i] = Chosen[i].Rule;
        }

        return rules;
    }

    /// <summary>Takes the plants of the area in hand for the tiles; with none, those there are fill the next one.</summary>
    public void ReadArea()
    {
        if (_area is not null && _area.Entity is not null)
        {
            PlantRule[] rules = Document.GetRules(_area.Entity);
            Take(rules, true);
        }

        Tell();
    }

    /// <summary>Tells the panel to read everything again.</summary>
    public void Tell()
    {
        OnPropertyChanged(string.Empty);
    }

    [RelayCommand]
    public void ReplacePicked()
    {
        if (_select is not null && _active is not null)
        {
            _select.Replace(_active.Rule);
            Tell();
        }
    }

    [RelayCommand]
    public void DeletePicked()
    {
        _select?.Delete();
        Tell();
    }

    private static double ToBound(float value, float none)
    {
        if (value == none)
        {
            return double.NaN;
        }

        return Math.Round(value, 2);
    }

    private void SetRule(in PlantRule rule)
    {
        if (_active is not null)
        {
            SetRule(_active, in rule);
        }
    }

    private double FindSpacing()
    {
        FoliageExtension? extension = null;
        if (_mode is not null)
        {
            extension = Document.Extension;
        }

        if (_active is null || extension is null)
        {
            return 0;
        }

        PlantRule rule = _active.Rule;
        return extension.Brush.FindSpacing(in rule);
    }

    private Vector2 FindScale()
    {
        FoliageExtension? extension = null;
        if (_mode is not null)
        {
            extension = Document.Extension;
        }

        if (_active is null || extension is null)
        {
            return Vector2.One;
        }

        PlantRule rule = _active.Rule;
        return extension.Brush.FindScale(in rule);
    }

    private void WriteArea()
    {
        if (_area is not null)
        {
            PlantRule[] rules = GetRules();
            _area.WritePlants(rules);
        }
    }

    // Another game or scene brings a palette of its own; a plant made since is one tile more, and those in hand stay.
    private void ReadPlants()
    {
        EditorView view = _mode!.Scene.View;
        bool isOther = view != _readView || _mode.Scene.ScenePath != _readScene;
        _readView = view;
        _readScene = _mode.Scene.ScenePath;
        if (isOther)
        {
            _plants.Clear();
            _active = null;
        }

        ResourceManager resources = _mode.Scene.Game.Engine.Resources;
        string[] paths = resources.List(string.Empty, "*.slfoliage");
        List<FoliagePlantChoice> plants = new List<FoliagePlantChoice>();
        for (int i = 0; i < paths.Length; i++)
        {
            FoliagePlantChoice? plant = FindPlant(paths[i]);
            if (plant is null)
            {
                plant = new FoliagePlantChoice(this, paths[i]);
            }

            plants.Add(plant);
        }

        _plants = plants;
        Collect();
        if (!isOther)
        {
            return;
        }

        SceneEntity? painted = Document.FindEntity();
        PlantRule[] rules = Document.GetRules(painted);
        Take(rules, false);
        if (Chosen.Count == 0 && _plants.Count > 0)
        {
            _plants[0].IsChosen = true;
            Collect();
            Activate(_plants[0]);
        }
    }

    private FoliagePlantChoice? FindPlant(string path)
    {
        for (int i = 0; i < _plants.Count; i++)
        {
            if (ResourcePath.Comparer.Equals(_plants[i].Path, path))
            {
                return _plants[i];
            }
        }

        return null;
    }

    // The rules of an area are its plants; those of the painted plants are only how each was laid last.
    private void Take(PlantRule[] rules, bool areChosen)
    {
        for (int i = 0; i < _plants.Count; i++)
        {
            FoliagePlantChoice plant = _plants[i];
            bool isNamed = false;
            for (int j = 0; j < rules.Length; j++)
            {
                if (ResourcePath.Comparer.Equals(rules[j].Plant, plant.Path))
                {
                    plant.Rule = rules[j];
                    plant.Tell();
                    isNamed = true;
                }
            }

            if (areChosen)
            {
                plant.IsChosen = isNamed;
            }
        }

        Collect();
        if (_active is null || !_active.IsChosen)
        {
            FoliagePlantChoice? first = null;
            if (Chosen.Count > 0)
            {
                first = Chosen[0];
            }

            Activate(first);
        }
    }

    private void Collect()
    {
        List<FoliagePlantChoice> chosen = new List<FoliagePlantChoice>();
        for (int i = 0; i < _plants.Count; i++)
        {
            if (_plants[i].IsChosen)
            {
                chosen.Add(_plants[i]);
            }
        }

        Chosen = chosen;
    }

    private void Activate(FoliagePlantChoice? plant)
    {
        if (_active is not null)
        {
            _active.IsActive = false;
        }

        _active = plant;
        if (plant is not null)
        {
            plant.IsActive = true;
        }
    }

    private void ReadLayers()
    {
        _layers.Clear();
        _layers.Add("Any");
        TerrainTable? table = _mode!.Ground.Table;
        if (table is null)
        {
            return;
        }

        for (int i = 0; i < table.Layers.Length; i++)
        {
            _layers.Add(table.Layers[i].Name);
        }
    }
}
