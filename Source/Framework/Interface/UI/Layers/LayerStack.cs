using System;
using System.Collections.Generic;
using Straylight.Framework.Interface.UI.Views;

namespace Straylight.Framework.Interface.UI.Layers;

/// <summary>
/// What is drawn over what: views over the whole screen, each at an order, a higher order over a lower and the later of two equal
/// ones over the earlier, hit in the same order. The HUD, the markers and the menus are layers of their own. Pattern: Layers.
/// </summary>
public sealed class LayerStack
{
    /// <summary>The HUD's order.</summary>
    public const int HudOrder = 0;

    /// <summary>The markers' order: under the HUD's panels.</summary>
    public const int MarkerOrder = -100;

    /// <summary>The order of the lowest menu; each open menu over it is one higher.</summary>
    public const int MenuOrder = 1000;

    private readonly Noesis.Grid _root;
    private readonly List<View> _views = new List<View>();
    private readonly List<int> _orders = new List<int>();

    internal LayerStack(Noesis.Grid root)
    {
        _root = root;
    }

    public int Count
    {
        get
        {
            return _views.Count;
        }
    }

    public View this[int index]
    {
        get
        {
            return _views[index];
        }
    }

    public bool Contains(View view)
    {
        return _views.IndexOf(view) >= 0;
    }

    /// <summary>Shows the view over the screen at the order; throws when it shows somewhere already.</summary>
    public void Add(View view, int order)
    {
        int index = _orders.Count;
        while (index > 0 && _orders[index - 1] > order)
        {
            index--;
        }

        view.Attach(_root, index);
        _views.Insert(index, view);
        _orders.Insert(index, order);
    }

    /// <summary>Takes the view off; false when it was not a layer.</summary>
    public bool Remove(View view)
    {
        int index = _views.IndexOf(view);
        if (index < 0)
        {
            return false;
        }

        view.Detach();
        _views.RemoveAt(index);
        _orders.RemoveAt(index);
        return true;
    }

    /// <summary>The order the view was added at; throws when it is not a layer.</summary>
    public int GetOrder(View view)
    {
        int index = _views.IndexOf(view);
        if (index < 0)
        {
            throw new ArgumentException(view.Path + " is not a layer.", nameof(view));
        }

        return _orders[index];
    }

    /// <summary>Forgets views disposed while they were layers.</summary>
    internal void RemoveDisposed()
    {
        for (int i = _views.Count - 1; i >= 0; i--)
        {
            if (_views[i].IsDisposed)
            {
                _views.RemoveAt(i);
                _orders.RemoveAt(i);
            }
        }
    }
}
