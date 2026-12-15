using System;
using System.Collections.Generic;
using Straylight.Framework.Interface.UI.Views;

namespace Straylight.Framework.Interface.UI.Layers;

/// <summary>Views in an element, kept in the order they were given, the later of two equal orders after the earlier.</summary>
internal sealed class OrderedViews
{
    private readonly Noesis.Panel _panel;
    private readonly List<View> _views = new List<View>();
    private readonly List<int> _orders = new List<int>();

    public OrderedViews(Noesis.Panel panel)
    {
        _panel = panel;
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

    public int IndexOf(View view)
    {
        return _views.IndexOf(view);
    }

    /// <summary>Throws when the view shows somewhere already or was disposed.</summary>
    public void Add(View view, int order)
    {
        int index = _orders.Count;
        while (index > 0 && _orders[index - 1] > order)
        {
            index--;
        }

        view.Attach(_panel, index);
        _views.Insert(index, view);
        _orders.Insert(index, order);
    }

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

    public int GetOrder(int index)
    {
        return _orders[index];
    }

    /// <summary>Forgets the views disposed while they were here; how many there were.</summary>
    public int RemoveDisposed()
    {
        int removed = 0;
        for (int i = _views.Count - 1; i >= 0; i--)
        {
            if (_views[i].IsDisposed)
            {
                _views.RemoveAt(i);
                _orders.RemoveAt(i);
                removed++;
            }
        }

        return removed;
    }
}
