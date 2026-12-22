using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Numerics;
using Straylight.Kits.Interface;
using Straylight.Kits.Map.Markers;

namespace Straylight.Samples.Courtyard.Interface.Hud;

/// <summary>
/// The minimap (Hud/MinimapView.xaml): the grid under the player, turned so where it faces points up, and the markers near it at
/// their offsets. A fixed set of dots, so a frame makes nothing.
/// </summary>
public sealed class MinimapModel : Model
{
    /// <summary>The minimap's pixels to a metre.</summary>
    public const float PixelsPerMetre = 4;

    /// <summary>How far from the middle a dot still shows, in pixels.</summary>
    public const float Radius = 84;

    /// <summary>The grid's tile, in pixels.</summary>
    public const float Tile = 128;

    public const int DotCount = 16;

    private static readonly PropertyChangedEventArgs VisibleChanged = new PropertyChangedEventArgs(nameof(IsVisible));
    private static readonly PropertyChangedEventArgs RingChanged = new PropertyChangedEventArgs(nameof(RingAngle));
    private static readonly PropertyChangedEventArgs MapXChanged = new PropertyChangedEventArgs(nameof(MapX));
    private static readonly PropertyChangedEventArgs MapYChanged = new PropertyChangedEventArgs(nameof(MapY));

    private readonly List<MinimapDot> _markers = new List<MinimapDot>();
    private bool _visible;
    private float _ring;
    private float _mapX;
    private readonly float _facing;
    private float _mapY;

    public MinimapModel()
    {
        _facing = 0;
        for (int i = 0; i < DotCount; i++)
        {
            _markers.Add(new MinimapDot());
        }
    }

    public bool IsVisible
    {
        get
        {
            return _visible;
        }
    }

    /// <summary>How far the grid and the ring are turned, in degrees: where the player faces is up.</summary>
    public float RingAngle
    {
        get
        {
            return _ring;
        }
    }

    public float MapX
    {
        get
        {
            return _mapX;
        }
    }

    public float MapY
    {
        get
        {
            return _mapY;
        }
    }

    /// <summary>The arrow always points up: the map turns under it.</summary>
    public float FacingAngle
    {
        get
        {
            return _facing;
        }
    }

    public List<MinimapDot> Markers
    {
        get
        {
            return _markers;
        }
    }

    /// <summary>Lays it out for the player's place and heading and the marks the maps read for the compass.</summary>
    public void Update(bool visible, Vector3 place, float heading, ReadOnlySpan<CompassMark> marks)
    {
        Set(ref _visible, visible, VisibleChanged);
        if (!visible)
        {
            return;
        }

        Set(ref _ring, -heading * (180 / MathF.PI), RingChanged);
        Set(ref _mapX, -Repeat(place.X * PixelsPerMetre), MapXChanged);
        Set(ref _mapY, -Repeat(place.Z * PixelsPerMetre), MapYChanged);
        int dot = 0;
        for (int i = 0; i < marks.Length && dot < _markers.Count; i++)
        {
            float away = marks[i].Distance * PixelsPerMetre;
            if (away > Radius)
            {
                continue;
            }

            float x = MathF.Sin(marks[i].Bearing) * away;
            float y = -MathF.Cos(marks[i].Bearing) * away;
            _markers[dot].Show(x, y, marks[i].Tracked);
            dot++;
        }

        for (int i = dot; i < _markers.Count; i++)
        {
            _markers[i].Hide();
        }
    }

    private static float Repeat(float value)
    {
        float wrapped = value % Tile;
        if (wrapped < 0)
        {
            wrapped += Tile;
        }

        return wrapped;
    }
}
