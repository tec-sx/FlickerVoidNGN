using System;
using System.Collections.Generic;
using System.Numerics;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Landscape;
using Straylight.Extensions.Terrain;
using Straylight.Extensions.Terrain.Ground;
using Straylight.Framework.Rules;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Viewports;

/// <summary>
/// The Tool tab in Landscape: the brush and the tool in hand, the ground's layers, and the ground itself, made and resized here.
/// </summary>
public sealed partial class LandscapeToolsViewModel : ObservableObject
{
    private const float Kilo = 1024;

    // A sample's height and layers twice, sculpted and as the shapes lay over it, its tone, and its cell's holes twice.
    private const int BytesPerSample = 22;

    // By the number of the choice.
    private static readonly int[] _sizes = new int[] { 256, 512, 1024, 2048 };
    private static readonly float[] _cells = new float[] { 0.25f, 0.5f, 1, 2 };

    private readonly ViewportViewModel _viewport;
    private bool _hadGround;
    private bool _isBrushOpen = true;
    private bool _isPlantBrushOpen;
    private int _shownGeneration;

    public LandscapeToolsViewModel(ViewportViewModel viewport)
    {
        _viewport = viewport;
        LayerColor = new ColorFieldViewModel(new LandscapeColor("Layer", GetLayerColor, SetLayerColor));
        LayerAutumn = new ColorFieldViewModel(new LandscapeColor("Layer in autumn", GetLayerAutumn, SetLayerAutumn));
        LayerWinter = new ColorFieldViewModel(new LandscapeColor("Layer in winter", GetLayerWinter, SetLayerWinter));
        LayerSurface = new TagsFieldViewModel(new LandscapeTag("Surface", GetLayerSurface, SetLayerSurface));
        _hadGround = HasGround;
        Tab = LandscapeTabType.Ground;
        if (_hadGround)
        {
            Tab = LandscapeTabType.Tool;
        }

        Mode.Changed += Refresh;
    }

    public IReadOnlyList<LandscapeTabType> Tabs { get; } = new LandscapeTabType[] { LandscapeTabType.Tool, LandscapeTabType.Layers, LandscapeTabType.Ground };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TabTitle), nameof(IsToolTab), nameof(IsLayersTab), nameof(IsGroundTab))]
    public partial LandscapeTabType Tab { get; set; }

    public string TabTitle
    {
        get { return LandscapeTabIcons.FindName(Tab); }
    }

    public bool IsToolTab
    {
        get { return Tab == LandscapeTabType.Tool; }
    }

    public bool IsLayersTab
    {
        get { return Tab == LandscapeTabType.Layers; }
    }

    public bool IsGroundTab
    {
        get { return Tab == LandscapeTabType.Ground; }
    }

    public LandscapeMode Mode
    {
        get { return _viewport.Landscape; }
    }

    public string Title
    {
        get
        {
            if (Mode.Tool is null)
            {
                return "Select";
            }

            return Mode.Tool.Name;
        }
    }

    public string Icon
    {
        get
        {
            if (Mode.Tool is null)
            {
                return nameof(LucideIcons.Select);
            }

            return Mode.Tool.Icon;
        }
    }

    /// <summary>The key that takes the tool, beside its name.</summary>
    public string? Key
    {
        get
        {
            if (Mode.Tool is null)
            {
                return "Esc";
            }

            return Mode.Tools.FindGesture(Mode.Tool);
        }
    }

    /// <summary>What to do with the tool in hand, or without one.</summary>
    public string Hint
    {
        get
        {
            if (Mode.Tool is null)
            {
                return "Pick a tool on the rail, or click a road, a river or plants and press Tab to edit them.";
            }

            return Mode.Tool.Hint;
        }
    }

    public bool ShowsBrush
    {
        get { return Mode.Tool is not null && Mode.Tool.UsesBrush; }
    }

    /// <summary>Whether the brush's rows show under its numbers: folded for the plants' brushes at first, whose palette comes before them.</summary>
    public bool IsBrushOpen
    {
        get
        {
            if (Mode.Tool is FoliageBrushTool)
            {
                return _isPlantBrushOpen;
            }

            return _isBrushOpen;
        }

        set
        {
            if (Mode.Tool is FoliageBrushTool)
            {
                _isPlantBrushOpen = value;
            }
            else
            {
                _isBrushOpen = value;
            }

            OnPropertyChanged(nameof(IsBrushOpen));
        }
    }

    /// <summary>The rows of the tool in hand, whose view a data template gives.</summary>
    public object? Panel
    {
        get
        {
            if (Mode.Tool is null)
            {
                return null;
            }

            return Mode.Tool.Panel;
        }
    }

    public double Size
    {
        get { return Math.Round(Mode.Radius, 2); }
        set { Mode.Radius = (float)value; }
    }

    public double Strength
    {
        get { return Math.Round(Mode.Strength * 100); }
        set { Mode.Strength = (float)value / 100; }
    }

    public double Falloff
    {
        get { return Math.Round(Mode.Falloff * 100); }
        set { Mode.Falloff = (float)value / 100; }
    }

    public string BrushSummary
    {
        get { return Size.ToString("0.##") + " m, " + Strength.ToString("0") + " %"; }
    }

    public bool HasGround
    {
        get { return Mode.Ground.Table is not null; }
    }

    /// <summary>The choices a new ground's size and cell are made from.</summary>
    public IReadOnlyList<string> SizeChoices { get; } = new string[] { "256", "512", "1024", "2048" };

    public IReadOnlyList<string> CellChoices { get; } = new string[] { "0.25", "0.5", "1", "2" };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CreateCells), nameof(CreateMemory), nameof(CreateProblem), nameof(CanCreate))]
    public partial int SizeIndex { get; set; } = 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CreateCells), nameof(CreateMemory), nameof(CreateProblem), nameof(CanCreate))]
    public partial int CellIndex { get; set; } = 1;

    /// <summary>The cells the chosen size and cell come to.</summary>
    public string CreateCells
    {
        get
        {
            int cells = CreateTiles * TerrainDocument.TileCells;
            return cells + " x " + cells;
        }
    }

    public string CreateMemory
    {
        get { return DescribeMemory(CreateTiles, CreateTiles); }
    }

    /// <summary>Why the chosen size and cell don't go together, or empty when they do.</summary>
    public string CreateProblem
    {
        get
        {
            if (CanCreate)
            {
                return string.Empty;
            }

            return "Too fine for this size: " + CreateTiles + " tiles a side, and a ground has " + TerrainHead.MostTiles + " at most.";
        }
    }

    public bool CanCreate
    {
        get
        {
            int tiles = CreateTiles;
            return tiles >= 1 && tiles <= TerrainHead.MostTiles;
        }
    }

    private int CreateTiles
    {
        get
        {
            if (SizeIndex < 0 || CellIndex < 0)
            {
                return 0;
            }

            return TerrainDocument.GetTiles(_sizes[SizeIndex], _cells[CellIndex]);
        }
    }

    public string GroundFile
    {
        get
        {
            TerrainTable? table = Mode.Ground.Table;
            if (table is null)
            {
                return string.Empty;
            }

            return table.Path;
        }
    }

    public string GroundMaterial
    {
        get
        {
            TerrainTable? table = Mode.Ground.Table;
            if (table is null)
            {
                return string.Empty;
            }

            return table.Head.Material;
        }
    }

    public string GroundSize
    {
        get
        {
            TerrainTable? table = Mode.Ground.Table;
            if (table is null)
            {
                return string.Empty;
            }

            float tile = table.Cell * TerrainDocument.TileCells;
            return (table.Head.TilesX * tile).ToString("0.#") + " x " + (table.Head.TilesZ * tile).ToString("0.#") + " m";
        }
    }

    public string GroundCell
    {
        get
        {
            TerrainTable? table = Mode.Ground.Table;
            if (table is null)
            {
                return string.Empty;
            }

            return table.Cell.ToString("0.##") + " m";
        }
    }

    public string GroundMemory
    {
        get
        {
            TerrainTable? table = Mode.Ground.Table;
            if (table is null)
            {
                return string.Empty;
            }

            return DescribeMemory(table.Head.TilesX, table.Head.TilesZ);
        }
    }

    public bool ShowsTiles
    {
        get { return Mode.ShowsTiles; }
        set
        {
            Mode.ShowsTiles = value;
            OnPropertyChanged();
        }
    }

    /// <summary>One tile's side in metres, the step a ground grows and is trimmed by.</summary>
    public string TileText
    {
        get
        {
            TerrainTable? table = Mode.Ground.Table;
            if (table is null)
            {
                return string.Empty;
            }

            float tile = table.Cell * TerrainDocument.TileCells;
            return "Tiles of " + tile.ToString("0.#") + " m";
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanResize))]
    public partial int West { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanResize))]
    public partial int East { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanResize))]
    public partial int North { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanResize))]
    public partial int South { get; set; }

    public bool CanResize
    {
        get { return West != 0 || East != 0 || North != 0 || South != 0; }
    }

    /// <summary>The settings of the ground's tools, for the layers they hold.</summary>
    public TerrainToolSettings? Terrain
    {
        get { return TerrainTools.FindSettings(Mode.Tools); }
    }

    /// <summary>The chosen layer's name, or empty without a ground.</summary>
    public string LayerName
    {
        get
        {
            TerrainTable? table = Mode.Ground.Table;
            if (table is null || LayerNumber >= table.Layers.Length)
            {
                return string.Empty;
            }

            return table.Layers[LayerNumber].Name;
        }
        set
        {
            string name = value.Trim();
            if (name.Length == 0 || name == LayerName)
            {
                OnPropertyChanged();
                return;
            }

            TerrainTable? table = Mode.Ground.Table;
            if (table is null)
            {
                return;
            }

            ReadOnlySpan<TerrainLayer> layers = table.Layers;
            for (int i = 0; i < layers.Length; i++)
            {
                if (i != LayerNumber && string.Equals(layers[i].Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    _viewport.Warn("Another layer is called " + name + " already.");
                    OnPropertyChanged();
                    return;
                }
            }

            TerrainLayer[] changed = layers.ToArray();
            changed[LayerNumber].Name = name;
            Mode.Ground.SetLayers("Rename layer", changed);
            Refresh();
        }
    }

    /// <summary>The chosen layer's mean colour, which the ground's picture, the map and what grows on it read.</summary>
    public ColorFieldViewModel LayerColor { get; }

    /// <summary>Its colour once the mood's leaves have turned.</summary>
    public ColorFieldViewModel LayerAutumn { get; }

    /// <summary>Its colour once they have fallen.</summary>
    public ColorFieldViewModel LayerWinter { get; }

    /// <summary>What the chosen layer is to steps, wheels and rules.</summary>
    public TagsFieldViewModel LayerSurface { get; }

    /// <summary>The number of the chosen layer among the ground's.</summary>
    public int LayerNumber
    {
        get
        {
            TerrainToolSettings? settings = Terrain;
            if (settings is null)
            {
                return 0;
            }

            return settings.Layer;
        }
    }

    /// <summary>Makes the ground with the size and cell chosen and takes Raise in hand.</summary>
    [RelayCommand]
    public void CreateGround()
    {
        if (!CanCreate)
        {
            _viewport.Warn(CreateProblem);
            return;
        }

        _viewport.ChooseLandscape();
        string problem;
        Entity? ground = Mode.Ground.Create(_sizes[SizeIndex], _cells[CellIndex], out problem);
        if (ground is null)
        {
            _viewport.Warn(problem);
            Refresh();
            return;
        }

        // The game loads it now, so the first tool can be taken at once.
        _viewport.Scene.ShowChanges();
        _viewport.Selection.Select(null);
        IReadOnlyList<LandscapeGroup> groups = Mode.Tools.Groups;
        _viewport.TakeLandscapeTool(groups[0].Tools[0]);
        _viewport.Status = "Made a ground of " + GroundSize + ". Drag over it to raise it.";
    }

    [RelayCommand]
    public void Resize()
    {
        string problem;
        if (!Mode.Ground.Resize(West, East, North, South, out problem))
        {
            _viewport.Warn(problem);
            return;
        }

        CancelResize();
        _viewport.Status = "The ground is " + GroundSize + " now.";
        Refresh();
    }

    [RelayCommand]
    public void CancelResize()
    {
        West = 0;
        East = 0;
        North = 0;
        South = 0;
    }

    /// <summary>Adds a layer after the last, grey until it has a colour and its painting in the ground's material.</summary>
    [RelayCommand]
    public void AddLayer()
    {
        TerrainTable? table = Mode.Ground.Table;
        if (table is null)
        {
            return;
        }

        ReadOnlySpan<TerrainLayer> layers = table.Layers;
        if (layers.Length >= TerrainHead.MostLayers)
        {
            _viewport.Warn("A ground has at most " + TerrainHead.MostLayers + " layers.");
            return;
        }

        TerrainLayer[] changed = new TerrainLayer[layers.Length + 1];
        layers.CopyTo(changed);
        changed[layers.Length] = new TerrainLayer("Layer " + (layers.Length + 1), layers[0].Surface, new Vector3(0.2f));
        Mode.Ground.SetLayers("Add layer", changed);
        TerrainToolSettings? settings = Terrain;
        if (settings is not null)
        {
            settings.Layer = layers.Length;
        }

        Refresh();
    }

    /// <summary>Opens the ground's material, where its layers' paintings are chosen.</summary>
    [RelayCommand]
    public void OpenMaterial()
    {
        if (GroundMaterial.Length > 0)
        {
            MaterialRequested?.Invoke(GroundMaterial);
        }
    }

    /// <summary>Raised with a material's path when it is to open in its editor.</summary>
    public event Action<string>? MaterialRequested;

    /// <summary>
    /// Reads the ground again when the game has another, or none: a scene was opened, or one made or undone. A tool that needs one is
    /// put down.
    /// </summary>
    public void Follow()
    {
        TerrainTable? table = Mode.Ground.Table;
        int generation = 0;
        if (table is not null)
        {
            generation = table.Generation;
        }

        if (HasGround == _hadGround && generation == _shownGeneration)
        {
            return;
        }

        _shownGeneration = generation;
        if (Mode.Tool is not null && Mode.Tool.FindProblem(Mode) is not null)
        {
            Mode.Choose(null);
        }

        Refresh();
    }

    /// <summary>Reads the mode again: another tool, brush, layer or ground.</summary>
    public void Refresh()
    {
        bool hasGround = HasGround;
        if (!hasGround)
        {
            Tab = LandscapeTabType.Ground;
        }
        else if (!_hadGround)
        {
            Tab = LandscapeTabType.Tool;
        }

        _hadGround = hasGround;
        TerrainToolSettings? settings = Terrain;
        if (settings is not null)
        {
            settings.Follow(Mode);
        }

        LayerColor.Refresh();
        LayerAutumn.Refresh();
        LayerWinter.Refresh();
        LayerSurface.Refresh();
        OnPropertyChanged(string.Empty);
    }

    private Vector3 GetLayerColor()
    {
        TerrainLayer layer;
        TryGetLayer(out layer);
        return layer.Color;
    }

    // What the year does not change stays as the layer is.
    private void SetLayerColor(Vector3 color)
    {
        TerrainLayer layer;
        if (!TryGetLayer(out layer))
        {
            return;
        }

        if (layer.Winter == layer.Color)
        {
            layer.Winter = color;
        }

        if (layer.Autumn == layer.Color)
        {
            layer.Autumn = color;
        }

        layer.Color = color;
        ColorLayer("Colour layer", in layer);
    }

    private Vector3 GetLayerAutumn()
    {
        TerrainLayer layer;
        TryGetLayer(out layer);
        return layer.Autumn;
    }

    private void SetLayerAutumn(Vector3 color)
    {
        TerrainLayer layer;
        if (TryGetLayer(out layer))
        {
            layer.Autumn = color;
            ColorLayer("Colour layer's autumn", in layer);
        }
    }

    private Vector3 GetLayerWinter()
    {
        TerrainLayer layer;
        TryGetLayer(out layer);
        return layer.Winter;
    }

    private void SetLayerWinter(Vector3 color)
    {
        TerrainLayer layer;
        if (TryGetLayer(out layer))
        {
            layer.Winter = color;
            ColorLayer("Colour layer's winter", in layer);
        }
    }

    private bool TryGetLayer(out TerrainLayer layer)
    {
        TerrainTable? table = Mode.Ground.Table;
        if (table is null || LayerNumber >= table.Layers.Length)
        {
            layer = default;
            return false;
        }

        layer = table.Layers[LayerNumber];
        return true;
    }

    private void ColorLayer(string name, in TerrainLayer layer)
    {
        TerrainLayer[] changed = Mode.Ground.Table!.Layers.ToArray();
        changed[LayerNumber] = layer;
        Mode.Ground.SetLayers(name, changed);
        if (Terrain is not null)
        {
            Terrain.RefreshLayers();
        }
    }

    private string GetLayerSurface()
    {
        TerrainTable? table = Mode.Ground.Table;
        if (table is null || LayerNumber >= table.Layers.Length)
        {
            return string.Empty;
        }

        Tag surface = table.Layers[LayerNumber].Surface;
        if (surface.IsNone)
        {
            return string.Empty;
        }

        return _viewport.Scene.Game.Tags.GetName(surface);
    }

    private void SetLayerSurface(string name)
    {
        TerrainTable? table = Mode.Ground.Table;
        if (table is null || LayerNumber >= table.Layers.Length)
        {
            return;
        }

        Tag surface = default;
        if (name.Length > 0 && !_viewport.Scene.Game.Tags.TryGet(name, out surface))
        {
            _viewport.Warn(name + " is new to the game: save the tags and load the project again to use it.");
            LayerSurface.Refresh();
            return;
        }

        TerrainLayer[] changed = table.Layers.ToArray();
        changed[LayerNumber].Surface = surface;
        Mode.Ground.SetLayers("Change surface", changed);
    }

    private static string DescribeMemory(int tilesX, int tilesZ)
    {
        double samples = (double)tilesX * tilesZ * TerrainDocument.TileCells * TerrainDocument.TileCells;
        double megabytes = samples * BytesPerSample / Kilo / Kilo;
        return megabytes.ToString("0") + " MB";
    }
}
