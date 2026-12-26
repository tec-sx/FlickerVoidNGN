using System;
using System.Collections.Generic;
using Straylight.Framework.Elements;
using Straylight.Framework.Input;
using Straylight.Framework.Rules;

namespace Straylight.Framework.UI.Menus;

/// <summary>
/// The open menus, one over another, each a view from <see cref="ViewOrders.Menus"/> up. The top one reads the menu actions and moves
/// the focus with them; each holds its input context while open, and the game is held paused while one holds a reason (the game
/// reads <see cref="Events"/> and <see cref="IsPausing"/>). Pattern: State, as a stack.
/// </summary>
public sealed class MenuStack
{
    /// <summary>The actions the top menu reads; the kit names them.</summary>
    public readonly MenuActions Actions = new MenuActions();

    private readonly ViewScreen _screen;
    private readonly ViewProblems _problems;
    private readonly ActionManager _actions;
    private readonly List<Menu> _open = new List<Menu>();
    private readonly MenuNavigation _navigation = new MenuNavigation();
    private MenuEvent[] _pending = new MenuEvent[4];
    private MenuEvent[] _published = new MenuEvent[4];
    private int _pendingCount;
    private int _publishedCount;

    internal MenuStack(ViewScreen screen, ViewProblems problems, ActionManager actions)
    {
        _screen = screen;
        _problems = problems;
        _actions = actions;
    }

    public int Count
    {
        get
        {
            return _open.Count;
        }
    }

    /// <summary>The open menus from the lowest up.</summary>
    public Menu this[int index]
    {
        get
        {
            return _open[index];
        }
    }

    /// <summary>The menu over the others, which reads the actions; null with none open.</summary>
    public Menu? Top
    {
        get
        {
            if (_open.Count == 0)
            {
                return null;
            }

            return _open[_open.Count - 1];
        }
    }

    public bool IsAnyOpen
    {
        get
        {
            return _open.Count > 0;
        }
    }

    /// <summary>The menus opened and closed, in order, since the interface's update before the last, told by the last.</summary>
    public ReadOnlySpan<MenuEvent> Events
    {
        get
        {
            return new ReadOnlySpan<MenuEvent>(_published, 0, _publishedCount);
        }
    }

    /// <summary>Opens the menu over the others, its first page, section and part chosen before showing; an open one stays where it is.</summary>
    public void Open(Menu menu)
    {
        if (menu.IsOpen)
        {
            return;
        }

        int order = ViewOrders.Menus + _open.Count;
        _open.Add(menu);
        if (!menu.InputContext.IsNone)
        {
            _actions.PushContext(menu.InputContext);
        }

        // Filled from the game before its view is made.
        menu.Open(this);
        if (menu.IsOpen)
        {
            menu.View = _screen.Show(menu.Shown, order);
        }

        Tell(menu, MenuEventType.Opened);
    }

    /// <summary>Closes the menu wherever it is in the stack, whether or not the player could.</summary>
    public void Close(Menu menu)
    {
        int index = _open.IndexOf(menu);
        if (index < 0)
        {
            return;
        }

        // Off the stack first: a page that closes its menu as it hides closes nothing more.
        _open.RemoveAt(index);
        menu.Shut();
        if (menu.View != null)
        {
            _screen.Close(menu.View);
            menu.View = null;
        }

        if (!menu.InputContext.IsNone)
        {
            _actions.PopContext(menu.InputContext);

            // Another open menu may hold the same context: theirs are held again, the top innermost.
            for (int i = 0; i < _open.Count; i++)
            {
                Tag context = _open[i].InputContext;
                if (!context.IsNone)
                {
                    _actions.PushContext(context);
                }
            }
        }

        if (_open.Count == 0)
        {
            _navigation.End();
        }

        Tell(menu, MenuEventType.Closed);
    }

    /// <summary>Whether an open menu holds the game paused for the reason.</summary>
    public bool IsPausing(Tag reason)
    {
        for (int i = 0; i < _open.Count; i++)
        {
            if (_open[i].PauseReason == reason)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The top menu reads the actions, moves the focus and keeps its content up; then what happened is told.</summary>
    internal void Update(float seconds)
    {
        Menu? top = Top;
        if (top is not null)
        {
            _navigation.Read(_screen, _actions, Actions, seconds);
        }

        // Asked anew each time, as what was run or Back may have closed the top menu.
        top = Top;
        if (_screen.IsWriting && !Actions.Back.IsNone && _actions.WasPressed(Actions.Back))
        {
            // Back of a gamepad leaves the field, not the menu; the keyboard's is the field's own.
            _screen.StopWriting(false);
        }
        else if (top is not null)
        {
            top.Read(_actions, Actions);
        }

        top = Top;
        if (top is not null)
        {
            top.Update(seconds);
        }

        MenuEvent[] told = _published;
        int toldCount = _publishedCount;
        _published = _pending;
        _publishedCount = _pendingCount;
        Array.Clear(told, 0, toldCount);
        _pending = told;
        _pendingCount = 0;
    }

    /// <summary>Tells what a menu's page or answer threw; the interface goes on.</summary>
    internal void Tell(string what, Exception thrown)
    {
        _problems.Add(what + ": " + thrown);
    }

    private void Tell(Menu menu, MenuEventType type)
    {
        if (_pendingCount == _pending.Length)
        {
            Array.Resize(ref _pending, _pending.Length * 2);
        }

        _pending[_pendingCount] = new MenuEvent(menu, type);
        _pendingCount++;
    }
}
