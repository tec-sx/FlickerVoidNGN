using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Interface.UI.Menus;

/// <summary>
/// A place in a menu's tree: the menu itself, a page, a page's section or a section's part. It holds up to three children, one of
/// them chosen, shown as tabs, or a content of its own, or both; choosing a child shows it, and the children it has chosen, in
/// place of the one before while the node shows.
/// </summary>
public sealed class MenuNode : INotifyPropertyChanged
{
    /// <summary>At most three of anything the player sees.</summary>
    public const int MaxChildren = 3;

    private static readonly PropertyChangedEventArgs TextChanged = new PropertyChangedEventArgs(nameof(Text));
    private static readonly PropertyChangedEventArgs SelectedChanged = new PropertyChangedEventArgs(nameof(Selected));
    private static readonly PropertyChangedEventArgs IsSelectedChanged = new PropertyChangedEventArgs(nameof(IsSelected));
    private static readonly PropertyChangedEventArgs EnabledChanged = new PropertyChangedEventArgs(nameof(IsEnabled));
    private static readonly PropertyChangedEventArgs ShownChanged = new PropertyChangedEventArgs(nameof(IsShown));

    public readonly LocalizedText Title;

    /// <summary>What it shows itself, beside its children's: a view model with a view of its own.</summary>
    public MenuContent? Content { get; }

    /// <summary>Chooses it among its parent's children, as a click on its tab does.</summary>
    public UICommand SelectCommand { get; }

    private readonly MenuNode[] _children;
    private string _number;
    private MenuNode? _parent;
    private MenuNode? _selected;
    private Menu? _owner;
    private string _text;
    private bool _isSelected;
    private bool _enabled = true;
    private bool _shown;

    public MenuNode(LocalizedText title, MenuContent? content, MenuNode[] children)
    {
        if (children.Length > MaxChildren)
        {
            throw new ArgumentException("A menu node holds at most three children: the player sees three of anything at most.", nameof(children));
        }

        Title = title;
        Content = content;
        _children = children;
        _text = title.Text ?? string.Empty;
        _number = "01";
        for (int i = 0; i < children.Length; i++)
        {
            MenuNode child = children[i];
            if (child._parent is not null)
            {
                throw new ArgumentException("A node is in one place of one menu.", nameof(children));
            }

            child._parent = this;
            child.SetNumber(i);
        }

        if (children.Length > 0)
        {
            _selected = children[0];
            _selected._isSelected = true;
        }

        SelectCommand = new UICommand(SelectSelf);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Its title in the chosen language.</summary>
    public string Text
    {
        get
        {
            return _text;
        }
    }

    /// <summary>Its place among its parent's children as a tab shows it: 01, 02 or 03.</summary>
    public string Number
    {
        get
        {
            return _number;
        }
    }

    public MenuNode? Parent
    {
        get
        {
            return _parent;
        }
    }

    public IReadOnlyList<MenuNode> Children
    {
        get
        {
            return _children;
        }
    }

    public bool HasChildren
    {
        get
        {
            return _children.Length > 0;
        }
    }

    /// <summary>The child it shows; null with no children, or none that is on.</summary>
    public MenuNode? Selected
    {
        get
        {
            return _selected;
        }
    }

    /// <summary>Whether it is the child its parent shows.</summary>
    public bool IsSelected
    {
        get
        {
            return _isSelected;
        }
    }

    /// <summary>Off, it can't be chosen, such as a section with no rules yet; one chosen steps aside to the next that is on, or to none until one is.</summary>
    public bool IsEnabled
    {
        get
        {
            return _enabled;
        }
        set
        {
            if (_enabled == value)
            {
                return;
            }

            _enabled = value;
            SelectCommand.IsEnabled = value;
            PropertyChanged?.Invoke(this, EnabledChanged);
            if (_parent is null)
            {
                return;
            }

            if (value && _parent._selected is null)
            {
                _parent.Choose(this);
            }
            else if (!value && _parent._selected == this)
            {
                _parent.Step(1);
                if (_parent._selected == this)
                {
                    _parent.Choose(null);
                }
            }
        }
    }

    /// <summary>Whether it shows now: chosen under a parent that shows, in a menu that is open.</summary>
    public bool IsShown
    {
        get
        {
            return _shown;
        }
    }

    /// <summary>The node shown deepest under it: itself when it has no children.</summary>
    public MenuNode Leaf
    {
        get
        {
            MenuNode node = this;
            while (node._selected is not null)
            {
                node = node._selected;
            }

            return node;
        }
    }

    /// <summary>Chooses a child that can be chosen, showing it in place of the one before while this node shows.</summary>
    public void Select(MenuNode child)
    {
        if (child._parent == this && child._enabled)
        {
            Choose(child);
        }
    }

    /// <summary>Chooses the child at the place, if there is one.</summary>
    public void Select(int index)
    {
        if (index >= 0 && index < _children.Length)
        {
            Select(_children[index]);
        }
    }

    /// <summary>Chooses the next or the previous child round the ring, passing those that can't be chosen.</summary>
    public void Step(int direction)
    {
        if (_selected is null)
        {
            return;
        }

        int count = _children.Length;
        int index = Array.IndexOf(_children, _selected);
        for (int tried = 1; tried < count; tried++)
        {
            int at = (((index + (direction * tried)) % count) + count) % count;
            MenuNode next = _children[at];
            if (next._enabled)
            {
                Select(next);
                return;
            }
        }
    }

    /// <summary>How many levels lie under it.</summary>
    internal int CountLevels()
    {
        int deepest = 0;
        for (int i = 0; i < _children.Length; i++)
        {
            int levels = _children[i].CountLevels() + 1;
            if (levels > deepest)
            {
                deepest = levels;
            }
        }

        return deepest;
    }

    internal Menu? Owner
    {
        get
        {
            return _owner;
        }
        set
        {
            _owner = value;
        }
    }

    /// <summary>Shows it, its content and the child it chose, deepest last.</summary>
    internal void Show(Menu menu)
    {
        if (_shown)
        {
            return;
        }

        _shown = true;
        PropertyChanged?.Invoke(this, ShownChanged);
        if (Content is not null)
        {
            Content.Open(menu);
        }

        if (_selected is not null)
        {
            _selected.Show(menu);
        }
    }

    /// <summary>Hides the child it shows, deepest first, then its content and itself.</summary>
    internal void Hide()
    {
        if (!_shown)
        {
            return;
        }

        _shown = false;
        if (_selected is not null)
        {
            _selected.Hide();
        }

        if (Content is not null)
        {
            Content.Close();
        }

        PropertyChanged?.Invoke(this, ShownChanged);
    }

    /// <summary>Its title and its children's in the chosen language.</summary>
    internal void Localize(TextManager texts)
    {
        string text = string.Empty;
        if (!Title.IsEmpty)
        {
            text = texts.Get(in Title);
        }

        if (!string.Equals(text, _text, StringComparison.Ordinal))
        {
            _text = text;
            PropertyChanged?.Invoke(this, TextChanged);
        }

        for (int i = 0; i < _children.Length; i++)
        {
            _children[i].Localize(texts);
        }
    }

    /// <summary>Shows a child, or none, in place of the one before while this node shows.</summary>
    private void Choose(MenuNode? child)
    {
        MenuNode? before = _selected;
        if (before == child)
        {
            return;
        }

        if (before is not null)
        {
            before.Hide();
            before._isSelected = false;
            before.PropertyChanged?.Invoke(before, IsSelectedChanged);
        }

        _selected = child;
        if (child is not null)
        {
            child._isSelected = true;
            child.PropertyChanged?.Invoke(child, IsSelectedChanged);
            if (_shown)
            {
                Menu? menu = FindOwner();
                child.Show(menu!);
            }
        }

        PropertyChanged?.Invoke(this, SelectedChanged);
        TellSelectionChanged();
    }

    private Menu? FindOwner()
    {
        MenuNode node = this;
        while (node._parent is not null)
        {
            node = node._parent;
        }

        return node._owner;
    }

    private void TellSelectionChanged()
    {
        Menu? menu = FindOwner();
        if (menu is not null)
        {
            menu.TellSelectionChanged();
        }
    }

    private void SelectSelf()
    {
        if (_parent is not null)
        {
            _parent.Select(this);
        }
    }

    private void SetNumber(int index)
    {
        _number = (index + 1).ToString("00", CultureInfo.InvariantCulture);
    }
}
