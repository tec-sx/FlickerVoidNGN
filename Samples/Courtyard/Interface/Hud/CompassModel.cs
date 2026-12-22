using System;
using System.Collections.Generic;
using System.ComponentModel;
using Straylight.Framework.Texts;
using Straylight.Kits.Interface;
using Straylight.Kits.Map.Markers;

namespace Straylight.Samples.Courtyard.Interface.Hud;

/// <summary>
/// The HUD's compass strip: the four ways and the markers in sight, each at the X its bearing falls on, a quarter turn either side
/// of where the player faces. A fixed set of slots, so a frame makes nothing.
/// </summary>
public sealed class CompassModel : Model
{
    /// <summary>The strip's width; its middle is straight ahead.</summary>
    public const float StripWidth = 640;

    /// <summary>A slot's width; X is its left.</summary>
    public const float SlotWidth = 40;

    /// <summary>The bearing from straight ahead to either end of the strip.</summary>
    public const float HalfSpan = MathF.PI / 2;

    public const int MarkSlots = 16;

    private static readonly PropertyChangedEventArgs VisibleChanged = new PropertyChangedEventArgs(nameof(IsVisible));

    private readonly List<CompassSlot> _marks = new List<CompassSlot>();
    private bool _visible;

    public CompassModel(TextManager texts)
    {
        _marks.Add(new CompassSlot(texts.Get(in CourtyardTexts.North)));
        _marks.Add(new CompassSlot(texts.Get(in CourtyardTexts.East)));
        _marks.Add(new CompassSlot(texts.Get(in CourtyardTexts.South)));
        _marks.Add(new CompassSlot(texts.Get(in CourtyardTexts.West)));
        for (int i = 0; i < MarkSlots; i++)
        {
            _marks.Add(new CompassSlot(string.Empty));
        }
    }

    public bool IsVisible
    {
        get
        {
            return _visible;
        }
    }

    public List<CompassSlot> Marks
    {
        get
        {
            return _marks;
        }
    }

    /// <summary>The X on the strip of a bearing from straight ahead, or false past either end.</summary>
    public static bool TryPlace(float bearing, out float x)
    {
        x = (StripWidth / 2) + (bearing / HalfSpan * (StripWidth / 2)) - (SlotWidth / 2);
        return bearing >= -HalfSpan && bearing <= HalfSpan;
    }

    /// <summary>Lays out the ways for the heading (the bearing faced) and the marks read from the maps.</summary>
    public void Update(bool visible, float heading, ReadOnlySpan<CompassMark> marks)
    {
        Set(ref _visible, visible, VisibleChanged);
        if (!visible)
        {
            return;
        }

        for (int way = 0; way < 4; way++)
        {
            float bearing = Wrap((way * MathF.PI / 2) - heading);
            float x;
            if (TryPlace(bearing, out x))
            {
                _marks[way].Show(x, false);
            }
            else
            {
                _marks[way].Hide();
            }
        }

        int slot = 4;
        for (int i = 0; i < marks.Length && slot < _marks.Count; i++)
        {
            float x;
            if (TryPlace(marks[i].Bearing, out x))
            {
                _marks[slot].Show(x, marks[i].Tracked);
                slot++;
            }
        }

        for (int i = slot; i < _marks.Count; i++)
        {
            _marks[i].Hide();
        }
    }

    private static float Wrap(float angle)
    {
        float turned = angle;
        while (turned > MathF.PI)
        {
            turned -= 2 * MathF.PI;
        }

        while (turned < -MathF.PI)
        {
            turned += 2 * MathF.PI;
        }

        return turned;
    }
}
