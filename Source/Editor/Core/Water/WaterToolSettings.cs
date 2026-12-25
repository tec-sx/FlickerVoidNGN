using System;
using System.Collections.Generic;
using System.Numerics;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Landscape;
using Straylight.Extensions.Water;

namespace Straylight.Editor.Core.Water;

/// <summary>
/// The numbers of the water in hand, read from its row and written to it at once; with none in hand, what the next one starts with.
/// </summary>
public sealed class WaterToolSettings : ObservableObject
{
    private readonly WaterTool _water;
    private double _width = 5;
    private double _depth = 0.8;
    private double _speed = 1;
    private double _raise = 1;
    private double _basinDepth = 2;
    private double _bank = 1.5;
    private double _heading;
    private double _shore = 1024;
    private bool _carves = true;

    public WaterToolSettings(WaterTool water, string look)
    {
        _water = water;
        NewLook = look;
    }

    /// <summary>The look the next body of water starts with.</summary>
    public string NewLook { get; set; }

    public bool IsRiver
    {
        get { return _water.Shape == WaterShapeType.River; }
    }

    public bool IsLake
    {
        get { return _water.Shape == WaterShapeType.Lake; }
    }

    public bool IsSea
    {
        get { return _water.Shape == WaterShapeType.Sea; }
    }

    public int Shape
    {
        get { return (int)_water.Shape; }
    }

    public string Icon
    {
        get { return _water.Icon; }
    }

    public bool HasWater
    {
        get { return _water.Entity is not null; }
    }

    /// <summary>Which water is in hand, or that the next is new.</summary>
    public string Title
    {
        get { return _water.Title; }
    }

    public string PointsText
    {
        get { return _water.PointsText; }
    }

    /// <summary>A river's numbers at the point in hand, or at its last one; a change with none in hand is for all.</summary>
    public double Width
    {
        get { return Read(LandscapeHandleType.Width, _width); }
        set
        {
            _width = value;
            SetSize(LandscapeHandleType.Width, value);
        }
    }

    public double Depth
    {
        get { return Read(LandscapeHandleType.Depth, _depth); }
        set
        {
            _depth = value;
            SetSize(LandscapeHandleType.Depth, value);
        }
    }

    public double Speed
    {
        get { return Read(LandscapeHandleType.Speed, _speed); }
        set
        {
            _speed = value;
            SetSize(LandscapeHandleType.Speed, value);
        }
    }

    public bool HasPoint
    {
        get { return IsRiver && _water.Hot >= 0; }
    }

    /// <summary>The surface's height at the point in hand, in the world.</summary>
    public double Height
    {
        get { return Read(LandscapeHandleType.Level, 0); }
        set
        {
            _water.SetHeight((float)value);
            Tell();
        }
    }

    /// <summary>The height a lake or the sea stands at, in the world.</summary>
    public double Level
    {
        get { return Math.Round(_water.Level, 2); }
        set
        {
            if (value != Level)
            {
                _water.SetLevel((float)value);
                Tell();
            }
        }
    }

    /// <summary>How far over the ground that is clicked a new lake fills.</summary>
    public double Raise
    {
        get { return _raise; }
        set
        {
            _raise = value;
            OnPropertyChanged();
        }
    }

    public bool ShowsLevel
    {
        get { return !IsRiver && HasWater; }
    }

    public bool ShowsRaise
    {
        get { return IsLake && !HasWater; }
    }

    /// <summary>Whether it cuts its bed into the ground.</summary>
    public bool Carves
    {
        get { return _water.ReadSwitch("carve", _carves); }
        set
        {
            _carves = value;
            _water.WriteField("carve", value);
            Tell();
        }
    }

    public bool OffersCarve
    {
        get { return IsRiver || (IsLake && HasWater); }
    }

    public bool ShowsBank
    {
        get { return OffersCarve && Carves; }
    }

    public bool ShowsBasin
    {
        get { return IsLake && HasWater && Carves; }
    }

    public double Bank
    {
        get { return _water.Read("bank", _bank); }
        set
        {
            _bank = value;
            _water.WriteField("bank", value);
            Tell();
        }
    }

    /// <summary>How deep a lake's basin is dug.</summary>
    public double BasinDepth
    {
        get { return _water.Read("depth", _basinDepth); }
        set
        {
            _basinDepth = value;
            _water.WriteField("depth", value);
            Tell();
        }
    }

    public bool HasWaves
    {
        get { return !IsRiver; }
    }

    /// <summary>The compass degrees the waves run toward.</summary>
    public double Heading
    {
        get { return _water.Read("heading", _heading); }
        set
        {
            _heading = value;
            _water.WriteField("heading", value);
            Tell();
        }
    }

    /// <summary>The side of the square whose shores the sea finds.</summary>
    public double Shore
    {
        get { return _water.Read("shore", _shore); }
        set
        {
            _shore = value;
            _water.WriteField("shore", value);
            Tell();
        }
    }

    public bool Sounds
    {
        get { return _water.ReadSwitch("sound", true); }
        set
        {
            _water.WriteField("sound", value);
            Tell();
        }
    }

    public IReadOnlyList<WaterLookSwatch> Looks
    {
        get { return _water.Looks; }
    }

    /// <summary>The look in hand, for its name and the colours of the drawing.</summary>
    public WaterLookSwatch? Look
    {
        get
        {
            for (int i = 0; i < Looks.Count; i++)
            {
                if (Looks[i].IsChosen)
                {
                    return Looks[i];
                }
            }

            return null;
        }
    }

    public string LookName
    {
        get
        {
            WaterLookSwatch? look = Look;
            if (look is null)
            {
                return string.Empty;
            }

            return look.Name;
        }
    }

    /// <summary>What the drawing measures: metres across the water and down to its bed.</summary>
    public double SectionWidth
    {
        get
        {
            LakeTool? lake = _water as LakeTool;
            if (lake is not null && lake.Points.Count > 2)
            {
                // As far across as a round lake of the area is.
                return Math.Round(2 * Math.Sqrt(lake.Area / Math.PI), 1);
            }

            return Width;
        }
    }

    public double SectionDepth
    {
        get
        {
            LakeTool? lake = _water as LakeTool;
            if (lake is not null)
            {
                return Math.Round(lake.Deepest, 1);
            }

            return Depth;
        }
    }

    public string AreaText
    {
        get
        {
            LakeTool? lake = _water as LakeTool;
            if (lake is null || !HasWater)
            {
                return string.Empty;
            }

            return lake.Area.ToString("#,0") + " m²";
        }
    }

    /// <summary>A river's surface from its spring on, metres along it and its height.</summary>
    public IReadOnlyList<Vector2> Profile
    {
        get
        {
            RiverTool? river = _water as RiverTool;
            if (river is null)
            {
                return Array.Empty<Vector2>();
            }

            return river.Profile;
        }
    }

    public bool HasProfile
    {
        get { return IsRiver && HasWater; }
    }

    /// <summary>Tells every row to read the water again.</summary>
    public void Tell()
    {
        OnPropertyChanged(string.Empty);
    }

    private double Read(LandscapeHandleType size, double otherwise)
    {
        LandscapePoint point;
        if (_water.Entity is null || !_water.TryGetPoint(out point))
        {
            return otherwise;
        }

        float value = point.Place.Y;
        if (size == LandscapeHandleType.Width)
        {
            value = point.Width;
        }
        else if (size == LandscapeHandleType.Depth)
        {
            value = point.Depth;
        }
        else if (size == LandscapeHandleType.Speed)
        {
            value = point.Speed;
        }

        return Math.Round(value, 2);
    }

    private void SetSize(LandscapeHandleType size, double value)
    {
        _water.SetSize(size, (float)value);
        Tell();
    }
}
