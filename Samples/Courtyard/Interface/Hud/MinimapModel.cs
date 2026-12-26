using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Framework.Elements.Models;
using Straylight.Kits.Map.Markers;

namespace Straylight.Samples.Courtyard.Interface.Hud;

/// <summary>
/// The minimap (Hud/Minimap.slview): the grid under the player, turned so where it faces points up, and the markers near it at
/// their offsets. A fixed set of dots, so a frame makes nothing.
/// </summary>
public sealed partial class MinimapModel : ViewModel
{
    /// <summary>The minimap's pixels to a metre.</summary>
    public const float PixelsPerMetre = 4;

    /// <summary>How far from the middle a dot still shows, in pixels.</summary>
    public const float Radius = 84;

    /// <summary>The grid's tile, in pixels.</summary>
    public const float Tile = 128;

    public const int DotCount = 16;

    private readonly List<MinimapDot> _markers = new List<MinimapDot>();
    private bool _visible;
    private float _ring;
    private float _mapX;
    private float _mapY;

    public MinimapModel()
    {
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
        Set(ref _visible, visible);
        if (!visible)
        {
            return;
        }

        Set(ref _ring, -heading * (180 / MathF.PI));
        Set(ref _mapX, -Repeat(place.X * PixelsPerMetre));
        Set(ref _mapY, -Repeat(place.Z * PixelsPerMetre));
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
