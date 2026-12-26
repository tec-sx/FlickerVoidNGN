using System.Collections.Generic;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Tree;

namespace Straylight.Framework.Elements.Input;

/// <summary>A state an element and all it lies in are in together, as being under the pointer or around the focus.</summary>
internal sealed class StateChain
{
    private readonly ElementTree _tree;
    private readonly ElementStyler _styler;
    private readonly ElementStates _state;
    private readonly List<ElementHandle> _worn = new List<ElementHandle>();
    private ElementHandle _innermost = ElementHandle.None;

    public StateChain(ElementTree tree, ElementStyler styler, ElementStates state)
    {
        _tree = tree;
        _styler = styler;
        _state = state;
    }

    /// <summary>The innermost element in the state, or none.</summary>
    public int Innermost
    {
        get
        {
            return _tree.Find(_innermost);
        }
    }

    /// <summary>Puts the state on an element and all it lies in, and takes it off all others; none takes it off everywhere.</summary>
    public void Set(int node)
    {
        if (node == _tree.Find(_innermost) && (node != ElementTree.None || _worn.Count == 0))
        {
            return;
        }

        _innermost = _tree.GetHandle(node);
        for (int i = _worn.Count - 1; i >= 0; i--)
        {
            int worn = _tree.Find(_worn[i]);
            if (worn != ElementTree.None && node != ElementTree.None && _tree.IsInside(node, worn))
            {
                continue;
            }

            _worn.RemoveAt(i);
            if (worn != ElementTree.None)
            {
                _styler.SetStates(worn, _state, false);
            }
        }

        while (node != ElementTree.None)
        {
            if ((_tree.States[node] & _state) == 0)
            {
                ElementHandle handle = _tree.GetHandle(node);
                _worn.Add(handle);
                _styler.SetStates(node, _state, true);
            }

            node = _tree.Parents[node];
        }
    }
}
