using System;
using System.Collections.Generic;
using System.Numerics;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Inspector;
using Straylight.Extensions.Terrain;
using Straylight.Extensions.Terrain.Ground;

namespace Straylight.Editor.Core.Landscape;

/// <summary>What the ground's tools are set to beside the brush, kept while another is in hand; the Tool tab shows the rows of the one that is.</summary>
public sealed partial class TerrainToolSettings : ObservableObject
{
    private const int Tools = (int)TerrainToolType.Stamp + 1;
    private const int MostSeed = 9999;

    // By the tools' numbers: what a drag does and, with Ctrl held or chosen instead, its opposite; empty for one that has none.
    private static readonly string[] Does = new string[Tools] { "Raise", "", "", "", "", "", "Cut", "Paint", "Tint", "Damp", "", "" };
    private static readonly string[] Undoes = new string[Tools] { "Lower", "", "", "", "", "", "Mend", "Take away", "Clear", "Dry", "", "" };

    private readonly int[] _directions = new int[Tools];
    private readonly Random _random = new Random();
    private TerrainToolType _tool;
    private LandscapeMode? _mode;

    public TerrainToolSettings()
    {
        ToneColor = Vector3.One;
        LandscapeColor tone = new LandscapeColor("Tone", GetTone, SetTone);
        Tone = new ColorFieldViewModel(tone);
        Tone.Refresh();
    }

    /// <summary>The tool in hand, whose rows show.</summary>
    public TerrainToolType Tool
    {
        get { return _tool; }
    }

    /// <summary>0 for what the tool does, 1 for its opposite, which Ctrl turns round while it is held.</summary>
    public int Direction
    {
        get { return _directions[(int)_tool]; }
        set
        {
            // A list being filled again asks for none.
            if (value >= 0 && value != _directions[(int)_tool])
            {
                _directions[(int)_tool] = value;
                OnPropertyChanged();
            }
        }
    }

    public string DoesName
    {
        get { return Does[(int)_tool]; }
    }

    public string UndoesName
    {
        get { return Undoes[(int)_tool]; }
    }

    public bool HasDirection
    {
        get { return DoesName.Length > 0; }
    }

    /// <summary>Whether the tool has any row of its own beside the brush.</summary>
    public bool HasRows
    {
        get { return _tool != TerrainToolType.Smooth && _tool != TerrainToolType.Erode; }
    }

    public bool IsLevel
    {
        get { return _tool == TerrainToolType.Level; }
    }

    public bool IsNoise
    {
        get { return _tool == TerrainToolType.Noise; }
    }

    public bool IsTerrace
    {
        get { return _tool == TerrainToolType.Terrace; }
    }

    public bool IsHole
    {
        get { return _tool == TerrainToolType.Hole; }
    }

    public bool IsPaint
    {
        get { return _tool == TerrainToolType.Paint; }
    }

    public bool IsTone
    {
        get { return _tool == TerrainToolType.Tone; }
    }

    public bool IsRamp
    {
        get { return _tool == TerrainToolType.Ramp; }
    }

    public bool IsStamp
    {
        get { return _tool == TerrainToolType.Stamp; }
    }

    /// <summary>The height Level brings the ground to, in the world.</summary>
    [ObservableProperty]
    public partial double LevelHeight { get; set; }

    /// <summary>Whether Level takes the height from where each drag starts.</summary>
    [ObservableProperty]
    public partial bool PicksOnPress { get; set; } = true;

    [ObservableProperty]
    public partial double RampWidth { get; set; } = 6;

    /// <summary>The share of its width over which a ramp fades into the ground, in percent.</summary>
    [ObservableProperty]
    public partial double RampEdge { get; set; } = 50;

    /// <summary>Metres from one rise of the noise to the next.</summary>
    [ObservableProperty]
    public partial double NoiseSize { get; set; } = 20;

    [ObservableProperty]
    public partial int NoiseSeed { get; set; } = 7;

    [ObservableProperty]
    public partial double TerraceStep { get; set; } = 2;

    [ObservableProperty]
    public partial double TerraceSharpness { get; set; } = 70;

    /// <summary>The number of the layer Paint lays.</summary>
    [ObservableProperty]
    public partial int Layer { get; set; } = 1;

    /// <summary>What Tone multiplies the paint by, linear; one changes nothing.</summary>
    public Vector3 ToneColor { get; set; }

    /// <summary>The tone as a colour field: half grey, in linear light, changes nothing.</summary>
    public ColorFieldViewModel Tone { get; }

    [ObservableProperty]
    public partial int StampPicture { get; set; }

    [ObservableProperty]
    public partial double StampSize { get; set; } = 32;

    [ObservableProperty]
    public partial double StampTurn { get; set; }

    [ObservableProperty]
    public partial double StampHeight { get; set; } = 6;

    /// <summary>How a stamp meets the ground: 0 sets it, 1 only raises it, 2 only lowers it.</summary>
    [ObservableProperty]
    public partial int StampMode { get; set; } = 1;

    public TerrainModifierModeType StampModeType
    {
        get
        {
            switch (StampMode)
            {
                case 1:
                    return TerrainModifierModeType.Raise;
                case 2:
                    return TerrainModifierModeType.Lower;
                default:
                    return TerrainModifierModeType.Set;
            }
        }
    }

    /// <summary>The pictures a stamp can lay, by number.</summary>
    public IReadOnlyList<TerrainStampPicture> Pictures
    {
        get { return TerrainStampPicture.All; }
    }

    /// <summary>The ground's layers as swatches to choose from.</summary>
    public IReadOnlyList<TerrainLayerSwatch> Swatches
    {
        get
        {
            List<TerrainLayerSwatch> swatches = new List<TerrainLayerSwatch>();
            TerrainTable? table = null;
            if (_mode is not null)
            {
                table = _mode.Ground.Table;
            }

            if (table is null)
            {
                return swatches;
            }

            ReadOnlySpan<TerrainLayer> layers = table.Layers;
            for (int i = 0; i < layers.Length; i++)
            {
                swatches.Add(new TerrainLayerSwatch(this, i, layers[i].Name, layers[i].Color, i == Layer));
            }

            return swatches;
        }
    }

    /// <summary>The cell of the ground, as Hole's hint tells it.</summary>
    public string CellText
    {
        get
        {
            float cell = 0;
            if (_mode is not null && _mode.Ground.Table is not null)
            {
                cell = _mode.Ground.Table.Cell;
            }

            return "Cuts whole cells of " + cell.ToString("0.##") + " m.";
        }
    }

    [RelayCommand]
    public void RollSeed()
    {
        NoiseSeed = _random.Next(MostSeed);
    }

    // Shown at half, so there is room above no change.
    private Vector3 GetTone()
    {
        return ToneColor / 2;
    }

    private void SetTone(Vector3 shown)
    {
        ToneColor = shown * 2;
    }

    /// <summary>Follows the mode's ground, whose layers the swatches show.</summary>
    internal void Follow(LandscapeMode mode)
    {
        _mode = mode;
        TerrainTable? table = mode.Ground.Table;
        if (table is not null && Layer >= table.Layers.Length)
        {
            Layer = 0;
        }

        OnPropertyChanged(nameof(Swatches));
        OnPropertyChanged(nameof(CellText));
    }

    /// <summary>Shows the rows of a tool taken in hand.</summary>
    internal void Show(LandscapeMode mode, TerrainToolType tool)
    {
        _mode = mode;
        _tool = tool;
        OnPropertyChanged(string.Empty);
    }

    /// <summary>The ground's layers changed, or its scene did.</summary>
    internal void RefreshLayers()
    {
        OnPropertyChanged(nameof(Swatches));
    }

    partial void OnLayerChanged(int value)
    {
        OnPropertyChanged(nameof(Swatches));
    }
}
