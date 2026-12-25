using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Straylight.Framework.Elements.Controls;
using Straylight.Framework.Elements.Drawings;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Templates;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Elements.Tree;

/// <summary>
/// Has the elements show what their models say. A model that changed is read again by what reads it, the lists' elements are made and
/// taken away as their items come and go, and what doesn't show is left until it does.
/// </summary>
internal sealed class ElementBinder
{
    // How often in one update the models are read again for what the reading showed; more is a model that is never done.
    private const int MostTurns = 16;

    private readonly ElementTree _tree;
    private readonly ElementModels _models;
    private readonly ElementStyler _styler;
    private readonly ElementControls _controls;
    private readonly ViewLibrary _library;
    private readonly List<int> _next = new List<int>();
    private char[] _letters = new char[256];
    private int _letterCount;
    private int _seenChanges;

    public ElementBinder(ElementTree tree, ElementModels models, ElementStyler styler, ElementControls controls, ViewLibrary library)
    {
        _tree = tree;
        _models = models;
        _styler = styler;
        _controls = controls;
        _library = library;
    }

    /// <summary>Whether a model has changed, or something shows, since the views were brought up to date.</summary>
    public bool IsStale
    {
        get
        {
            return _seenChanges != ViewModel.Changes || _styler.HasShown;
        }
    }

    /// <summary>Makes a view's elements for a model and returns their block.</summary>
    public int Add(ViewPlan plan, ViewModel? model)
    {
        int block = _tree.AddBlock(plan, 0, ElementTree.None, ElementTree.None);
        Begin(block, model);
        return block;
    }

    /// <summary>Takes a block's elements away, and all that lie in them.</summary>
    public void Remove(int block)
    {
        PlanBlock plan = _tree.Blocks[block].Plan;
        int start = _tree.Blocks[block].Start;
        for (int i = 0; i < plan.Hosts.Count; i++)
        {
            int host = start + plan.Hosts[i];
            switch (_tree.Plans[host].Type)
            {
                case ElementType.Show:
                    RemoveShown((ShowControl)GetControl(host));
                    break;
                case ElementType.Pages:
                    PagesControl pages = (PagesControl)GetControl(host);
                    RemoveAll(pages.Blocks);
                    break;
                default:
                    ListControl list = (ListControl)GetControl(host);
                    RemoveAll(list.Blocks);
                    break;
            }
        }

        for (int i = 0; i < plan.Acting.Count; i++)
        {
            _controls.Remove(start + plan.Acting[i]);
        }

        _styler.Forget(block);
        _models.Remove(block);
        _tree.RemoveBlock(block);
    }

    private void RemoveAll(List<int> blocks)
    {
        for (int i = 0; i < blocks.Count; i++)
        {
            Remove(blocks[i]);
        }

        blocks.Clear();
    }

    /// <summary>Brings the views up to date, each block by the block it was given; nothing is read while no model has changed.</summary>
    public void Update(List<int> roots)
    {
        // What a change shows may show more, so again until nothing new does.
        for (int turn = 0; turn < MostTurns && IsStale; turn++)
        {
            _seenChanges = ViewModel.Changes;
            _styler.HasShown = false;
            for (int i = 0; i < roots.Count; i++)
            {
                UpdateBlock(roots[i]);
            }
        }

        if (IsStale)
        {
            _library.Problems.Add("A model changes each time it is read, so its views are never done: reading a property has to change nothing.");
        }
    }

    /// <summary>Has everything said again, as after the language or a font changed.</summary>
    public void Refresh(List<int> roots)
    {
        for (int i = 0; i < roots.Count; i++)
        {
            RefreshBlock(roots[i]);
        }

        _styler.HasShown = true;
    }

    public ElementControl GetControl(int node)
    {
        return _tree.Controls[_tree.Rows[node]]!;
    }

    // What new elements always are, then what their models say, then how their texts are written.
    private void Begin(int block, object? item)
    {
        _models.Add(block, item);
        PlanBlock plan = _tree.Blocks[block].Plan;
        int start = _tree.Blocks[block].Start;
        for (int i = 0; i < plan.Hosts.Count; i++)
        {
            AddControl(start + plan.Hosts[i]);
        }

        for (int i = 0; i < plan.Acting.Count; i++)
        {
            _controls.Add(start + plan.Acting[i]);
        }

        SayOwn(block);
        int host = _tree.Blocks[block].Host;
        if (host != ElementTree.None && (_tree.States[host] & ElementStates.Disabled) != 0)
        {
            _styler.RefreshEnabled(host);
        }

        for (int i = 0; i < plan.Nodes.Count; i++)
        {
            if (plan.Nodes[i].AsksOthers || plan.Nodes[i].BoundStyles.Length > 0)
            {
                _styler.Restyle(start + i);
            }
        }

        for (int i = 0; i < plan.Nodes.Count; i++)
        {
            if (plan.Nodes[i].Type == ElementType.Text)
            {
                _styler.RefreshWords(start + i);
            }
        }

        _styler.HasShown = true;
        UpdateBlock(block);
    }

    private void AddControl(int node)
    {
        if (_tree.Plans[node].Type == ElementType.Show)
        {
            _tree.AddControl(node, new ShowControl());
        }
        else if (_tree.Plans[node].Type == ElementType.Each)
        {
            _tree.AddControl(node, new ListControl());
        }
    }

    // What the file itself says of a block's elements.
    private void SayOwn(int block)
    {
        PlanBlock plan = _tree.Blocks[block].Plan;
        int start = _tree.Blocks[block].Start;
        for (int i = 0; i < plan.Nodes.Count; i++)
        {
            PlanBinding[] attributes = plan.Nodes[i].Attributes;
            for (int attribute = 0; attribute < attributes.Length; attribute++)
            {
                Apply(block, start + i, attributes[attribute]);
            }
        }
    }

    private void RefreshBlock(int block)
    {
        SayOwn(block);
        PlanBlock plan = _tree.Blocks[block].Plan;
        for (int i = 0; i < plan.Scopes.Count; i++)
        {
            _models.Rows[_tree.Blocks[block].Scopes + i].IsNew = true;
        }

        for (int i = 0; i < plan.Hosts.Count; i++)
        {
            int host = _tree.Blocks[block].Start + plan.Hosts[i];
            switch (_tree.Plans[host].Type)
            {
                case ElementType.Show:
                    ShowControl shown = (ShowControl)GetControl(host);
                    if (shown.Block != ElementTree.None)
                    {
                        RefreshBlock(shown.Block);
                    }

                    break;
                case ElementType.Pages:
                    RefreshAll(((PagesControl)GetControl(host)).Blocks);
                    break;
                default:
                    RefreshAll(((ListControl)GetControl(host)).Blocks);
                    break;
            }
        }
    }

    private void RefreshAll(List<int> blocks)
    {
        for (int i = 0; i < blocks.Count; i++)
        {
            RefreshBlock(blocks[i]);
        }
    }

    private void UpdateBlock(int block)
    {
        PlanBlock plan = _tree.Blocks[block].Plan;
        for (int i = 0; i < plan.Scopes.Count; i++)
        {
            PlanScope scope = plan.Scopes[i];
            if (!_models.Refresh(_tree.Blocks[block].Scopes + i))
            {
                continue;
            }

            for (int binding = 0; binding < scope.Bindings.Count; binding++)
            {
                PlanBinding said = scope.Bindings[binding];
                Apply(block, _tree.Blocks[block].Start + said.Local, said);
            }
        }

        for (int i = 0; i < plan.Hosts.Count; i++)
        {
            int host = _tree.Blocks[block].Start + plan.Hosts[i];
            if (!_tree.IsVisible(host))
            {
                continue;
            }

            switch (_tree.Plans[host].Type)
            {
                case ElementType.Show:
                    UpdateShown((ShowControl)GetControl(host));
                    break;
                case ElementType.Pages:
                    UpdatePages((PagesControl)GetControl(host));
                    break;
                default:
                    UpdateList((ListControl)GetControl(host));
                    break;
            }
        }
    }

    private void UpdateList(ListControl control)
    {
        if (control.IsStale)
        {
            control.IsStale = false;
            Match(control);
        }

        for (int i = 0; i < control.Blocks.Count; i++)
        {
            UpdateBlock(control.Blocks[i]);
        }
    }

    // Keeps the elements of the items that are still there, in the order they are in now.
    private void Match(ListControl control)
    {
        int count = ViewList.GetCount(control.List);
        List<int> blocks = control.Blocks;
        bool isSame = count == blocks.Count;
        for (int i = 0; i < count && isSame; i++)
        {
            isSame = ViewList.IsSame(_tree.Blocks[blocks[i]].Item, ViewList.GetItem(control.List!, i));
        }

        if (isSame)
        {
            return;
        }

        // The items' elements may hold lists of their own, which are matched after this one.
        int node = control.Node;
        int around = _tree.BlockOf[node];
        ViewPlan view = _tree.Blocks[around].View;
        int planned = _tree.Plans[node].Items;
        _next.Clear();
        for (int i = 0; i < count; i++)
        {
            int kept = FindBlock(blocks, i, ViewList.GetItem(control.List!, i));
            if (kept != ElementTree.None)
            {
                _tree.Blocks[kept].IsKept = true;
            }

            _next.Add(kept);
        }

        for (int i = 0; i < blocks.Count; i++)
        {
            if (!_tree.Blocks[blocks[i]].IsKept)
            {
                Remove(blocks[i]);
            }
        }

        blocks.Clear();
        for (int i = 0; i < count; i++)
        {
            int block = _next[i];
            if (block == ElementTree.None)
            {
                block = _tree.AddBlock(view, planned, around, node);
                _tree.Blocks[block].IsKept = true;
            }

            _tree.Blocks[block].IsKept = false;
            blocks.Add(block);
        }

        _next.Clear();
        ReadOnlySpan<int> linked = CollectionsMarshal.AsSpan(blocks);
        _tree.Link(node, linked);
        for (int i = 0; i < count; i++)
        {
            if (_tree.Blocks[blocks[i]].Item == null)
            {
                Begin(blocks[i], ViewList.GetItem(control.List!, i));
            }
        }
    }

    // The block that shows an item already: most often the one in its place.
    private int FindBlock(List<int> blocks, int index, object? item)
    {
        if (index < blocks.Count && !_tree.Blocks[blocks[index]].IsKept && ViewList.IsSame(_tree.Blocks[blocks[index]].Item, item))
        {
            return blocks[index];
        }

        for (int i = 0; i < blocks.Count; i++)
        {
            if (!_tree.Blocks[blocks[i]].IsKept && ViewList.IsSame(_tree.Blocks[blocks[i]].Item, item))
            {
                return blocks[i];
            }
        }

        return ElementTree.None;
    }

    private void UpdatePages(PagesControl control)
    {
        if (control.IsChanged)
        {
            control.IsChanged = false;
            MatchPages(control);
        }

        if (control.Going != ElementTree.None)
        {
            UpdateBlock(control.Going);
        }

        if (control.Showing != ElementTree.None)
        {
            UpdateBlock(control.Showing);
        }
    }

    // Drops the pages the list has no longer and shows the one it is to, made now if it never showed.
    private void MatchPages(PagesControl control)
    {
        int count = ViewList.GetCount(control.List);
        for (int i = control.Blocks.Count - 1; i >= 0; i--)
        {
            int block = control.Blocks[i];
            if (!IsListed(control.List, count, _tree.Blocks[block].Item))
            {
                control.RemoveAt(i);
                Remove(block);
            }
        }

        int shown = ElementTree.None;
        bool isNew = false;
        if (control.Shown != null && IsListed(control.List, count, control.Shown))
        {
            for (int i = 0; i < control.Blocks.Count; i++)
            {
                if (ViewList.IsSame(_tree.Blocks[control.Blocks[i]].Item, control.Shown))
                {
                    shown = control.Blocks[i];
                }
            }

            isNew = shown == ElementTree.None;
        }

        int node = control.Node;
        if (isNew)
        {
            int around = _tree.BlockOf[node];
            shown = _tree.AddBlock(_tree.Blocks[around].View, _tree.Plans[node].Items, around, node);
            control.Add(shown);
        }

        ReadOnlySpan<int> linked = CollectionsMarshal.AsSpan(control.Blocks);
        _tree.Link(node, linked);
        if (isNew)
        {
            Begin(shown, control.Shown);
        }

        control.Turn(shown);
    }

    private static bool IsListed(object? list, int count, object? item)
    {
        for (int i = 0; i < count; i++)
        {
            if (ViewList.IsSame(ViewList.GetItem(list!, i), item))
            {
                return true;
            }
        }

        return false;
    }

    private void UpdateShown(ShowControl control)
    {
        if (control.IsStale)
        {
            control.IsStale = false;
            ViewPlan? plan = null;
            if (control.Model != null)
            {
                plan = FindPlan(control);
            }

            if (control.Block != ElementTree.None && ReferenceEquals(plan, control.Plan))
            {
                _models.SetGiven(control.Block, control.Model);
            }
            else
            {
                RemoveShown(control);
                AddShown(control, plan);
            }
        }

        if (control.Block != ElementTree.None)
        {
            UpdateBlock(control.Block);
        }
    }

    private ViewPlan? FindPlan(ShowControl control)
    {
        if (control.View != null)
        {
            return _library.FindPlan(control.View);
        }

        string? path = _library.FindViewFor(control.Model!.ModelType);
        if (path == null)
        {
            return null;
        }

        return _library.FindPlan(path);
    }

    private void AddShown(ShowControl control, ViewPlan? plan)
    {
        if (plan == null)
        {
            return;
        }

        int block = _tree.AddBlock(plan, 0, _tree.BlockOf[control.Node], control.Node);
        control.Plan = plan;
        control.Block = block;
        _tree.Link(control.Node, new ReadOnlySpan<int>(in block));
        Begin(block, control.Model);
    }

    private void RemoveShown(ShowControl control)
    {
        if (control.Block == ElementTree.None)
        {
            return;
        }

        Remove(control.Block);
        control.Block = ElementTree.None;
        control.Plan = null;
        _tree.Link(control.Node, ReadOnlySpan<int>.Empty);
    }

    private void Apply(int block, int node, PlanBinding binding)
    {
        if (binding.Attribute == ElementAttributeType.Style)
        {
            _styler.Restyle(node);
            return;
        }

        if (binding.Attribute == ElementAttributeType.Text)
        {
            SetText(block, node, binding);
            return;
        }

        ViewValue value = default;
        Read(block, binding.Parts[0], ref value);
        switch (binding.Attribute)
        {
            case ElementAttributeType.Class:
                _styler.SetStates(node, binding.Class, value.IsGiven);
                break;
            case ElementAttributeType.Checked:
                _styler.SetStates(node, ElementStates.Checked, IsYes(value));
                break;
            case ElementAttributeType.Enabled:
                SetFlag(node, ElementFlags.Off, !IsYes(value));
                _styler.RefreshEnabled(node);
                break;
            case ElementAttributeType.Focusable:
                SetFlag(node, ElementFlags.Focusable, IsYes(value));
                break;
            case ElementAttributeType.First:
                SetFlag(node, ElementFlags.First, IsYes(value));
                break;
            case ElementAttributeType.HoldsFocus:
                SetFlag(node, ElementFlags.HoldsFocus, IsYes(value));
                break;
            case ElementAttributeType.In:
                SetList(GetControl(node), value.Object);
                break;
            case ElementAttributeType.Shown:
                PagesControl pages = (PagesControl)GetControl(node);
                pages.IsChanged |= !ReferenceEquals(pages.Shown, value.Object);
                pages.Shown = value.Object;
                break;
            case ElementAttributeType.Model:
                ShowControl shown = (ShowControl)GetControl(node);
                ViewModel? model = value.Object as ViewModel;
                shown.IsStale |= !ReferenceEquals(model, shown.Model);
                shown.Model = model;
                break;
            case ElementAttributeType.View:
                ShowControl named = (ShowControl)GetControl(node);
                named.View = value.Object as string;
                named.IsStale = true;
                break;
            case ElementAttributeType.Name:
            case ElementAttributeType.Path:
            case ElementAttributeType.Source:
                SetDrawing(node, binding, value.Object);
                break;
            default:
                _tree.GetActing(node).Say(binding.Attribute, value);
                break;
        }
    }

    private static void SetList(ElementControl control, object? items)
    {
        PagesControl? pages = control as PagesControl;
        if (pages != null)
        {
            pages.List = items;
            pages.IsChanged = true;
            return;
        }

        ListControl list = (ListControl)control;
        list.List = items;
        list.IsStale = true;
    }

    private static bool IsYes(in ViewValue value)
    {
        if (value.Type == ViewValueType.Text)
        {
            // The file's own words.
            return string.Equals(Unsafe.As<string>(value.Object), "true", StringComparison.Ordinal);
        }

        return value.IsGiven;
    }

    private void SetFlag(int node, ElementFlags flag, bool isOn)
    {
        if (isOn)
        {
            _tree.Flags[node] |= flag;
        }
        else
        {
            _tree.Flags[node] &= ~flag;
        }
    }

    private void SetDrawing(int node, PlanBinding binding, object? source)
    {
        ref DrawingRow row = ref _tree.Drawings.Rows[_tree.Rows[node]];
        Vector2 size;
        object? found = _library.FindDrawing(source, binding, out size);
        if (ReferenceEquals(found, row.Source) && size == row.Size)
        {
            return;
        }

        row.Source = found;
        if (size != row.Size)
        {
            row.Size = size;
            _tree.MarkUnmeasured(node);
        }

        _tree.IsPaintStale = true;
    }

    private void SetText(int block, int node, PlanBinding binding)
    {
        _letterCount = 0;
        for (int i = 0; i < binding.Parts.Length; i++)
        {
            Write(block, binding.Parts[i]);
        }

        if (_tree.Texts.SetLetters(_tree.Rows[node], new ReadOnlySpan<char>(_letters, 0, _letterCount)))
        {
            _tree.MarkUnmeasured(node);
            _tree.IsPaintStale = true;
        }
    }

    private void Read(int block, PlanPart part, ref ViewValue value)
    {
        if (part.Scope != PlanNode.None)
        {
            int row = _models.FindRow(block, part);
            _models.Read(row, part, ref value);
            return;
        }

        value.Set(part.Words);
    }

    // Adds what a part says to the letters of a text.
    private void Write(int block, PlanPart part)
    {
        if (part.Key != null)
        {
            string keyed = _library.GetText(part.Key);
            Write(keyed);
            return;
        }

        ViewValue value = default;
        Read(block, part, ref value);
        switch (value.Type)
        {
            case ViewValueType.Text:
                string words = Unsafe.As<string>(value.Object)!;
                if (value.Key != null)
                {
                    words = _library.GetText(value.Key, words);
                }

                Write(words);
                break;
            case ViewValueType.Choice:
                Write((string?)value.Object);
                break;
            case ViewValueType.Number:
                WriteNumber(value.Number, part.Format);
                break;
            case ViewValueType.Switch:
                Write(value.Number != 0 ? "true" : "false");
                break;
        }
    }

    private void Write(string? words)
    {
        if (words == null)
        {
            return;
        }

        Reserve(words.Length);
        words.CopyTo(0, _letters, _letterCount, words.Length);
        _letterCount += words.Length;
    }

    private void WriteNumber(double number, string? format)
    {
        Reserve(64);
        Span<char> room = new Span<char>(_letters, _letterCount, _letters.Length - _letterCount);
        int written;
        long whole = (long)number;
        if (format == null && whole == number)
        {
            whole.TryFormat(room, out written, default, CultureInfo.InvariantCulture);
        }
        else if (format == null)
        {
            // As exact as the numbers of a game are.
            float single = (float)number;
            single.TryFormat(room, out written, default, CultureInfo.InvariantCulture);
        }
        else
        {
            number.TryFormat(room, out written, format, CultureInfo.InvariantCulture);
        }

        _letterCount += written;
    }

    private void Reserve(int count)
    {
        if (_letterCount + count > _letters.Length)
        {
            Array.Resize(ref _letters, Math.Max(_letterCount + count, _letters.Length * 2));
        }
    }
}
