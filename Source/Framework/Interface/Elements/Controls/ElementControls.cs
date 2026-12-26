using System.Collections.Generic;
using System.Numerics;
using Straylight.Framework.Elements.Templates;
using Straylight.Framework.Elements.Tree;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Controls;

/// <summary>The controls on a screen that act by themselves: what has to be fitted again, what is on its way and what shows a scene.</summary>
internal sealed class ElementControls
{
    public readonly ElementTree Tree;
    public readonly ElementStyler Styler;
    public readonly ElementLayout Layout;
    public readonly ElementPainter Painter;
    public readonly ElementCalls Calls;

    /// <summary>Pages whose page came since the focus was last settled, the outer before the inner.</summary>
    public readonly List<PagesControl> Arrived = new List<PagesControl>();

    private readonly List<ActingControl> _stale = new List<ActingControl>();
    private readonly List<ActingControl> _moving = new List<ActingControl>();
    private readonly List<StageControl> _stages = new List<StageControl>();

    public ElementControls(ElementTree tree, ElementStyler styler, ElementLayout layout, ElementPainter painter, ElementCalls calls)
    {
        Tree = tree;
        Styler = styler;
        Layout = layout;
        Painter = painter;
        Calls = calls;
    }

    /// <summary>The field the player writes in, or null.</summary>
    public FieldControl? Written { get; private set; }

    /// <summary>The pixels scenes are seen on, which look different each frame without anything here having changed.</summary>
    public PaintArea Live { get; private set; }

    /// <summary>Gives an element the control its type has.</summary>
    public void Add(int node)
    {
        ActingControl control;
        switch (Tree.Plans[node].Type)
        {
            case ElementType.Slider:
                control = new SliderControl(this, node);
                break;
            case ElementType.Field:
                control = new FieldControl(this, node);
                break;
            case ElementType.Scroll:
                control = new ScrollControl(this, node);
                break;
            case ElementType.PanZoom:
                control = new PanZoomControl(this, node);
                break;
            case ElementType.Pages:
                control = new PagesControl(this, node);
                break;
            default:
                StageControl stage = new StageControl(this, node);
                _stages.Add(stage);
                control = stage;
                break;
        }

        Tree.AddControl(node, control);
    }

    /// <summary>Forgets an element's control before the element is taken away.</summary>
    public void Remove(int node)
    {
        ActingControl control = Tree.GetActing(node);
        control.End();
        _stale.Remove(control);
        _moving.Remove(control);
        if (ReferenceEquals(control, Written))
        {
            Written = null;
        }

        StageControl? stage = control as StageControl;
        if (stage != null)
        {
            _stages.Remove(stage);
        }

        PagesControl? pages = control as PagesControl;
        if (pages != null)
        {
            Arrived.Remove(pages);
        }
    }

    /// <summary>A field is written in from now, and any other no longer.</summary>
    public void Write(FieldControl field)
    {
        StopWriting(true);
        Written = field;
    }

    /// <summary>Ends the writing in a field if there is any; not kept, the field has what it had before.</summary>
    public void StopWriting(bool isKept)
    {
        FieldControl? field = Written;
        Written = null;
        if (field != null)
        {
            field.Stop(isKept);
        }
    }

    /// <summary>Remembers pages whose page came, before those that lie in it.</summary>
    public void AddArrived(PagesControl pages)
    {
        Arrived.Remove(pages);
        int place = 0;
        while (place < Arrived.Count && !Tree.IsInside(Arrived[place].Node, pages.Node))
        {
            place++;
        }

        Arrived.Insert(place, pages);
    }

    /// <summary>Has a control fitted again before the next picture.</summary>
    public void MarkStale(ActingControl control)
    {
        if (!control.IsStale)
        {
            control.IsStale = true;
            _stale.Add(control);
        }
    }

    /// <summary>Has a control told of the time from the next update on, until it is where it goes.</summary>
    public void Move(ActingControl control)
    {
        if (!control.IsMoving)
        {
            control.IsMoving = true;
            _moving.Add(control);
        }
    }

    public void Advance(float seconds)
    {
        for (int i = _moving.Count - 1; i >= 0; i--)
        {
            ActingControl control = _moving[i];
            if (!control.Advance(seconds))
            {
                control.IsMoving = false;
                _moving.Remove(control);
            }
        }
    }

    /// <summary>Whether a control has to be fitted.</summary>
    public bool IsStale
    {
        get
        {
            return _stale.Count > 0;
        }
    }

    public void Fit()
    {
        // One that is fitted may place others anew.
        for (int i = 0; i < _stale.Count; i++)
        {
            _stale[i].IsStale = false;
            _stale[i].Fit();
        }

        _stale.Clear();
    }

    /// <summary>Has all that an element lies in show it.</summary>
    public void Reveal(int node, bool isAtOnce)
    {
        int around = Tree.Parents[node];
        while (around != ElementTree.None)
        {
            if (Tree.Plans[around].IsActing)
            {
                ActingControl control = Tree.GetActing(around);
                control.Reveal(node, isAtOnce);
            }

            around = Tree.Parents[around];
        }
    }

    /// <summary>Has the views painted again where a scene's picture came, went or was made anew.</summary>
    public void CheckStages()
    {
        for (int i = 0; i < _stages.Count; i++)
        {
            _stages[i].Check();
        }
    }

    /// <summary>Tells the scenes that are on the screen how large they are there, and the others that they are not.</summary>
    public void ShowStages()
    {
        PaintArea live = PaintArea.None;
        for (int i = 0; i < _stages.Count; i++)
        {
            StageControl stage = _stages[i];
            if (stage.Show())
            {
                live = PaintArea.Join(live, stage.Area);
            }
        }

        Live = live;
    }
}
