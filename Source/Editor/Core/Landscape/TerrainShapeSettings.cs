using System;
using System.Collections.Generic;

using CommunityToolkit.Mvvm.ComponentModel;

namespace Straylight.Editor.Core.Landscape;

/// <summary>
/// The numbers of the road or area in hand, read from its row and written to it at once; with none in hand, what the next one starts
/// with.
/// </summary>
public sealed class TerrainShapeSettings : ObservableObject
{
    // By the number of the choice.
    private static readonly string[] _modes = new string[] { "set", "raise", "lower" };

    private readonly TerrainShapeTool _shape;
    private double _width;
    private double _bank;
    private double _height;
    private string _layer = string.Empty;
    private int _mode;
    private bool _isHole;

    public TerrainShapeSettings(TerrainShapeTool shape, bool isRoad)
    {
        _shape = shape;
        IsRoad = isRoad;
        _width = 5;
        _bank = 3;
    }

    /// <summary>Whether it is a road, which has a width; an area has a height and may be a hole.</summary>
    public bool IsRoad { get; }

    public bool IsArea
    {
        get { return !IsRoad; }
    }

    /// <summary>What to do next, or which shape is in hand.</summary>
    public string Title
    {
        get { return _shape.Title; }
    }

    public string PointsText
    {
        get { return _shape.PointsText; }
    }

    /// <summary>Metres across, at the point in hand or all along.</summary>
    public double Width
    {
        get
        {
            LandscapePoint point;
            if (_shape.Entity is null || !_shape.TryGetPoint(out point))
            {
                return _width;
            }

            return Math.Round(point.Width, 2);
        }
        set
        {
            _width = value;
            _shape.SetSize(LandscapeHandleType.Width, (float)value);
            Tell();
        }
    }

    /// <summary>Metres from the shape's edge to where the ground is as it was.</summary>
    public double Bank
    {
        get { return _shape.Read("bank", _bank); }
        set
        {
            _bank = value;
            _shape.Write("bank", value);
            Tell();
        }
    }

    /// <summary>The height an area brings the ground to, in the world.</summary>
    public double Height
    {
        get { return Math.Round(_shape.Lift + _shape.Read("height", _height), 2); }
        set
        {
            _height = value - _shape.Lift;
            _shape.Write("height", Math.Round(_height, 2));
            Tell();
        }
    }

    /// <summary>How it meets the ground: 0 sets it, 1 only raises it, 2 only lowers it.</summary>
    public int Mode
    {
        get
        {
            string mode = _shape.ReadText("mode", _modes[_mode]);
            return Math.Max(Array.IndexOf(_modes, mode), 0);
        }
        set
        {
            if (value >= 0 && value != Mode)
            {
                _mode = value;
                _shape.WriteText("mode", _modes[value]);
                Tell();
            }
        }
    }

    public string ModeName
    {
        get { return _modes[Mode]; }
    }

    /// <summary>Whether the area cuts the ground out in place of levelling it.</summary>
    public bool IsHole
    {
        get { return _shape.ReadSwitch("hole", _isHole); }
        set
        {
            _isHole = value;
            _shape.WriteSwitch("hole", value);
            Tell();
        }
    }

    /// <summary>The Kind row's choice: 0 levels the ground inside, 1 cuts it out.</summary>
    public int HoleIndex
    {
        get
        {
            if (IsHole)
            {
                return 1;
            }

            return 0;
        }
        set
        {
            bool isHole = value == 1;
            if (value >= 0 && isHole != IsHole)
            {
                IsHole = isHole;
            }
        }
    }

    /// <summary>What the drawing says under the flat part.</summary>
    public string SectionCaption
    {
        get
        {
            if (IsRoad)
            {
                return Width.ToString("0.##") + " m";
            }

            if (IsHole)
            {
                return "cut out";
            }

            return "level";
        }
    }

    public bool ShowsBanks
    {
        get { return IsRoad || !IsHole; }
    }

    public bool ShowsHeight
    {
        get { return !IsRoad && !IsHole; }
    }

    /// <summary>The ground's layers to lay over the shape, after None.</summary>
    public IReadOnlyList<string> Layers
    {
        get { return _shape.Layers; }
    }

    public int LayerIndex
    {
        get
        {
            string layer = LayerName;
            for (int i = 1; i < Layers.Count; i++)
            {
                if (string.Equals(Layers[i], layer, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return 0;
        }
        set
        {
            if (value < 0 || value >= Layers.Count || value == LayerIndex)
            {
                return;
            }

            _layer = string.Empty;
            if (value > 0)
            {
                _layer = Layers[value];
            }

            _shape.WriteText("layer", _layer);
            Tell();
        }
    }

    /// <summary>The layer laid over the shape, or empty for the ground's own.</summary>
    public string LayerName
    {
        get { return _shape.ReadText("layer", _layer); }
    }

    /// <summary>Tells every row to read the shape again.</summary>
    public void Tell()
    {
        OnPropertyChanged(string.Empty);
    }
}
