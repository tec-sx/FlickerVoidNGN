using System;
using Straylight.Framework.Interface.UI.Layers;
using Straylight.Framework.Interface.UI.Views;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Interface.UI.Hud;

/// <summary>
/// The heads-up layer: nine places a panel can sit in, at the corners, the middles of the sides and the middle, the panels of a
/// place one under another by their order, and the notes. It is a layer, at <see cref="LayerStack.HudOrder"/>, only while it holds
/// a panel, so a game that shows none pays nothing for it.
/// </summary>
public sealed class HudLayer
{
    private const int PlaceCount = 9;

    /// <summary>Short notes of what just happened; a panel of the kit's shows them.</summary>
    public readonly NoteQueue Notes;

    private readonly LayerStack _layers;
    private readonly Noesis.Grid _root;
    private readonly View _view;
    private readonly OrderedViews[] _places;
    private int _count;

    internal HudLayer(LayerStack layers, TextManager texts)
    {
        _layers = layers;
        _root = new Noesis.Grid();
        _places = new OrderedViews[PlaceCount];
        for (int i = 0; i < PlaceCount; i++)
        {
            Noesis.StackPanel panel = new Noesis.StackPanel();
            panel.HorizontalAlignment = ToHorizontal((HudPlaceType)i);
            panel.VerticalAlignment = ToVertical((HudPlaceType)i);
            _root.Children.Add(panel);
            _places[i] = new OrderedViews(panel);
        }

        _view = new View("HUD", _root, View.NoModel, null);
        Notes = new NoteQueue(texts);
    }

    /// <summary>How many panels it holds.</summary>
    public int Count
    {
        get
        {
            return _count;
        }
    }

    /// <summary>The panels, place by place in the order of <see cref="HudPlaceType"/>, each place's in its order.</summary>
    public View this[int index]
    {
        get
        {
            for (int i = 0; i < PlaceCount; i++)
            {
                OrderedViews place = _places[i];
                if (index < place.Count)
                {
                    return place[index];
                }

                index -= place.Count;
            }

            throw new ArgumentOutOfRangeException(nameof(index));
        }
    }

    /// <summary>Hidden, its panels are neither drawn nor hit, and the notes' time stands still.</summary>
    public bool IsVisible
    {
        get
        {
            return _view.IsVisible;
        }
        set
        {
            if (_view.IsVisible != value)
            {
                _view.IsVisible = value;
            }
        }
    }

    /// <summary>Shows the panel in the place, under the place's panels of a lower or equal order; throws when it shows somewhere already.</summary>
    public void Place(HudPlaceType place, View panel, int order)
    {
        _places[(int)place].Add(panel, order);
        _count++;
        if (_count == 1)
        {
            _layers.Add(_view, LayerStack.HudOrder);
        }
    }

    /// <summary>Takes the panel off; false when it was not on the HUD.</summary>
    public bool Remove(View panel)
    {
        for (int i = 0; i < PlaceCount; i++)
        {
            if (_places[i].Remove(panel))
            {
                Forget(1);
                return true;
            }
        }

        return false;
    }

    public bool Contains(View panel)
    {
        for (int i = 0; i < PlaceCount; i++)
        {
            if (_places[i].IndexOf(panel) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The place the panel sits in; throws when it is not on the HUD.</summary>
    public HudPlaceType GetPlace(View panel)
    {
        for (int i = 0; i < PlaceCount; i++)
        {
            if (_places[i].IndexOf(panel) >= 0)
            {
                return (HudPlaceType)i;
            }
        }

        throw new ArgumentException(panel.Path + " is not on the HUD.", nameof(panel));
    }

    /// <summary>Forgets the panels disposed, then lets the notes' time go by while it shows.</summary>
    internal void Update(float seconds)
    {
        int removed = 0;
        for (int i = 0; i < PlaceCount; i++)
        {
            removed += _places[i].RemoveDisposed();
        }

        if (removed > 0)
        {
            Forget(removed);
        }

        if (_view.IsVisible)
        {
            Notes.Update(seconds);
        }
    }

    internal void Dispose()
    {
        Notes.Dispose();
    }

    private void Forget(int removed)
    {
        _count -= removed;
        if (_count == 0)
        {
            _layers.Remove(_view);
        }
    }

    private static Noesis.HorizontalAlignment ToHorizontal(HudPlaceType place)
    {
        switch (place)
        {
            case HudPlaceType.TopLeft:
            case HudPlaceType.Left:
            case HudPlaceType.BottomLeft:
                return Noesis.HorizontalAlignment.Left;
            case HudPlaceType.TopRight:
            case HudPlaceType.Right:
            case HudPlaceType.BottomRight:
                return Noesis.HorizontalAlignment.Right;
            default:
                return Noesis.HorizontalAlignment.Center;
        }
    }

    private static Noesis.VerticalAlignment ToVertical(HudPlaceType place)
    {
        switch (place)
        {
            case HudPlaceType.TopLeft:
            case HudPlaceType.Top:
            case HudPlaceType.TopRight:
                return Noesis.VerticalAlignment.Top;
            case HudPlaceType.BottomLeft:
            case HudPlaceType.Bottom:
            case HudPlaceType.BottomRight:
                return Noesis.VerticalAlignment.Bottom;
            default:
                return Noesis.VerticalAlignment.Center;
        }
    }
}
