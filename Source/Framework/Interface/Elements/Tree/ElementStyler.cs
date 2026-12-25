using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Straylight.Framework.Elements.Markup;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Templates;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Tree;

/// <summary>
/// Keeps every element's style what its rules, its states and its models say, and marks what follows from a change: a new layout, a
/// new picture or only another place. A change an element takes time for is a motion, whose way is worked out each frame.
/// </summary>
internal sealed class ElementStyler
{
    private readonly ElementTree _tree;
    private readonly StyleTable _styles;
    private readonly ElementModels _models;
    private readonly ViewProblems _problems;
    private readonly WordValues _words;
    private readonly List<ElementHandle> _new = new List<ElementHandle>();
    private MotionRow[] _motions = new MotionRow[16];
    private bool _isOldNews;

    public ElementStyler(ElementTree tree, ElementModels models, ViewProblems problems)
    {
        _tree = tree;
        _styles = tree.Styles;
        _models = models;
        _problems = problems;
        _words = new WordValues(problems);
    }

    /// <summary>The elements on their way to another look.</summary>
    public int MotionCount { get; private set; }

    /// <summary>Whether something that was not shown shows now, so what lies in it has to be brought up to date.</summary>
    public bool HasShown { get; set; }

    /// <summary>Puts states on an element or takes them off, and has it and what its states matter to look as they say.</summary>
    public void SetStates(int node, ElementStates states, bool isOn)
    {
        ElementStates before = _tree.States[node];
        ElementStates now = before & ~states;
        if (isOn)
        {
            now = before | states;
        }

        if (now == before)
        {
            return;
        }

        _tree.States[node] = now;
        PlanNode plan = _tree.Plans[node];
        if (((now ^ before) & plan.Watched) == 0)
        {
            return;
        }

        Restyle(node);
        if (!plan.IsWatchedFromInside)
        {
            return;
        }

        int inside = _tree.GetNextInside(node, node);
        while (inside != ElementTree.None)
        {
            if (_tree.Plans[inside].AsksOthers)
            {
                Restyle(inside);
            }

            inside = _tree.GetNextInside(inside, node);
        }
    }

    /// <summary>Has an element and all in it be of use or not, by what is said of each and of what it lies in.</summary>
    public void RefreshEnabled(int node)
    {
        int inside = node;
        while (inside != ElementTree.None)
        {
            int around = _tree.Parents[inside];
            bool isOff = (_tree.Flags[inside] & ElementFlags.Off) != 0
                || (around != ElementTree.None && (_tree.States[around] & ElementStates.Disabled) != 0);
            SetStates(inside, ElementStates.Disabled, isOff);
            inside = _tree.GetNextInside(inside, node);
        }
    }

    /// <summary>Works out an element's style from what holds now.</summary>
    public void Restyle(int node)
    {
        PlanNode plan = _tree.Plans[node];
        ulong holding = FindHolding(node, plan);
        ViewPlan view = _tree.Blocks[_tree.BlockOf[node]].View;
        int found = view.FindStyle(plan, holding);
        if (plan.BoundStyles.Length > 0)
        {
            RestyleOwn(node, plan, found);
            return;
        }

        int before = FindTarget(node);
        if (found != before)
        {
            Change(node, found, false, _styles.Layouts[found], _styles.Looks[found], _styles.Words[found]);
        }
    }

    /// <summary>Has the texts in an element, itself with them, written as they are said to be now.</summary>
    public void RefreshWords(int node)
    {
        int inside = node;
        while (inside != ElementTree.None)
        {
            if (_tree.Plans[inside].Type == ElementType.Text)
            {
                RefreshText(inside);
            }

            inside = _tree.GetNextInside(inside, node);
        }
    }

    /// <summary>The colour an element's texts and icons have now, its own or the nearest around it.</summary>
    public PaintColor FindColor(int node)
    {
        while (node != ElementTree.None)
        {
            ref WordStyle words = ref _styles.Words[_tree.StyleOf[node]];
            if (words.HasColor)
            {
                return words.Color;
            }

            node = _tree.Parents[node];
        }

        return PaintColor.White;
    }

    /// <summary>Moves all that is on its way on by a time.</summary>
    public void Advance(float seconds)
    {
        for (int i = MotionCount - 1; i >= 0; i--)
        {
            ref MotionRow motion = ref _motions[i];
            motion.Time += seconds;
            if (motion.Time >= motion.Wait + motion.Seconds)
            {
                Finish(i);
            }
            else if (motion.Time > motion.Wait)
            {
                Show(motion);
            }
        }
    }

    /// <summary>Has an element that is about to be painted, and wasn't in the picture before, look as its style says it does at first.</summary>
    public void Greet(int node)
    {
        ElementHandle handle = _tree.GetHandle(node);
        _new.Add(handle);
        SetStates(node, ElementStates.New, true);
    }

    /// <summary>Has what was new in the last picture change to what it is, in the time its look at first says.</summary>
    public void EndNew()
    {
        _isOldNews = true;
        for (int i = 0; i < _new.Count; i++)
        {
            int node = _tree.Find(_new[i]);
            if (node != ElementTree.None)
            {
                SetStates(node, ElementStates.New, false);
            }
        }

        _isOldNews = false;
        _new.Clear();
    }

    /// <summary>Ends what a block's elements are on their way to, before they are taken away.</summary>
    public void Forget(int block)
    {
        int start = _tree.Blocks[block].Start;
        int end = start + _tree.Blocks[block].Plan.Nodes.Count;
        for (int i = MotionCount - 1; i >= 0; i--)
        {
            if (_motions[i].Node >= start && _motions[i].Node < end)
            {
                Finish(i);
            }
        }
    }

    /// <summary>Which of an element's rules that come and go hold now, a bit for each in their order.</summary>
    public ulong FindHolding(int node, PlanNode plan)
    {
        ulong holding = 0;
        ulong bit = 1;
        PlanStep[] steps = plan.Steps;
        for (int i = 0; i < steps.Length; i++)
        {
            PlanNeed[] needs = steps[i].Needs;
            if (needs.Length == 0)
            {
                continue;
            }

            bool holds = true;
            for (int need = 0; need < needs.Length && holds; need++)
            {
                holds = Holds(node, needs[need]);
            }

            if (holds)
            {
                holding |= bit;
            }

            bit <<= 1;
        }

        return holding;
    }

    /// <summary>What a model says of an element's style; false when it says nothing.</summary>
    public bool TryRead(int node, PlanBinding binding, out StyleValue value)
    {
        ViewValue read = default;
        int row = _models.FindRow(_tree.BlockOf[node], binding.Parts[0]);
        _models.Read(row, binding.Parts[0], ref read);
        return _words.TryConvert(read, binding, out value);
    }

    private bool Holds(int node, in PlanNeed need)
    {
        int block = _tree.BlockOf[node];
        for (int i = 0; i < need.Outward; i++)
        {
            block = _tree.Blocks[block].Around;
        }

        int asked = _tree.Blocks[block].Start + need.Local;
        return (_tree.States[asked] & need.States) == need.States;
    }

    // What a model says of a style is in a row of the element's own, over what its rules say.
    private void RestyleOwn(int node, PlanNode plan, int found)
    {
        LayoutStyle layout = _styles.Layouts[found];
        LookStyle look = _styles.Looks[found];
        WordStyle words = _styles.Words[found];
        StyleValue value;
        for (int i = 0; i < plan.BoundStyles.Length; i++)
        {
            if (TryRead(node, plan.BoundStyles[i], out value))
            {
                StyleTable.Apply(value, ref layout, ref look, ref words);
            }
        }

        if ((_tree.Flags[node] & ElementFlags.OwnStyle) == 0)
        {
            // Seen for the first time, so there is nothing to compare it with.
            _tree.StyleOf[node] = _styles.Add(layout, look, words);
            _tree.Flags[node] |= ElementFlags.OwnStyle;
            _tree.MarkUnmeasured(node);
            _tree.IsPaintStale = true;
            HasShown |= layout.IsVisible;
            RefreshWords(node);
            return;
        }

        Change(node, FindTarget(node), true, layout, look, words);
    }

    // The style an element has, or is on its way to.
    private int FindTarget(int node)
    {
        if ((_tree.Flags[node] & ElementFlags.InMotion) == 0)
        {
            return _tree.StyleOf[node];
        }

        return _motions[FindMotion(node)].To;
    }

    private int FindMotion(int node)
    {
        for (int i = 0; i < MotionCount; i++)
        {
            if (_motions[i].Node == node)
            {
                return i;
            }
        }

        return -1;
    }

    // Has an element change from what it shows to a style, at once or on the way it is said to take. A row of its own is written over.
    private void Change(int node, int to, bool isOwn, in LayoutStyle layout, in LookStyle look, in WordStyle words)
    {
        int target = FindTarget(node);
        ref LayoutStyle layoutNow = ref _styles.Layouts[target];
        ref LookStyle lookNow = ref _styles.Looks[target];
        ref WordStyle wordsNow = ref _styles.Words[target];
        bool isLayoutSame = LayoutStyle.IsSame(layoutNow, layout);
        bool isPlaceSame = LookStyle.IsSamePlace(lookNow, look);
        bool isLookSame = LookStyle.IsSameLook(lookNow, look);
        bool isWritingSame = WordStyle.IsSameWriting(wordsNow, words);
        bool isColorSame = wordsNow.HasColor == words.HasColor && wordsNow.Color == words.Color;
        bool isMoving = (_tree.Flags[node] & ElementFlags.InMotion) != 0;
        if (isLayoutSame && isPlaceSame && isLookSame && isWritingSame && isColorSame)
        {
            // Nothing to see, though the time the next change takes may be another.
            if (isOwn)
            {
                lookNow = look;
            }

            if (isMoving)
            {
                _motions[FindMotion(node)].To = to;
            }
            else
            {
                _tree.StyleOf[node] = to;
            }

            return;
        }

        bool wasVisible = layoutNow.IsVisible;
        bool isShown = layout.IsVisible;
        bool isSeen = _tree.IsPainted(node);
        MotionRow way = default;
        SetTime(ref way, node, look);
        if (_isOldNews)
        {
            SetTime(ref way, node, lookNow);
        }

        bool takesTime = way.Wait + way.Seconds > 0 && isSeen && wasVisible && isShown;
        if (takesTime)
        {
            way.MovesLayout = !isLayoutSame;
            way.MovesLook = !isLookSame;
            way.MovesColor = !isColorSame;
            Begin(node, isMoving, way);
        }
        else if (isMoving)
        {
            Finish(FindMotion(node));
        }

        if (isOwn)
        {
            // The motion may have moved the tables.
            _styles.Layouts[target] = layout;
            _styles.Looks[target] = look;
            _styles.Words[target] = words;
        }

        if (takesTime)
        {
            ref MotionRow motion = ref _motions[FindMotion(node)];
            motion.To = to;
            Show(motion);
        }
        else
        {
            _tree.StyleOf[node] = to;
        }

        HasShown |= isShown && !wasVisible;
        if (!isLayoutSame)
        {
            _tree.MarkUnmeasured(node);
        }

        if (!isPlaceSame)
        {
            MarkMoved(node);
        }

        if (!isLookSame || !isColorSame || wasVisible != isShown)
        {
            _tree.IsPaintStale = true;
        }

        if (!isWritingSame)
        {
            RefreshWords(node);
        }
    }

    // A group of its own is moved without painting again what lies in it.
    private void MarkMoved(int node)
    {
        if ((_tree.Flags[node] & ElementFlags.Grouped) != 0)
        {
            _tree.IsPlaceStale = true;
        }
        else
        {
            _tree.IsPaintStale = true;
        }
    }

    // A motion begins from what shows, which may be a place on the way of another.
    private void Begin(int node, bool isMoving, in MotionRow way)
    {
        int shown = _tree.StyleOf[node];
        LayoutStyle layout = _styles.Layouts[shown];
        LookStyle look = _styles.Looks[shown];
        WordStyle words = _styles.Words[shown];
        words.Color = FindColor(node);
        words.Said |= WordStyle.GetBit(StylePropertyType.Color);
        int index;
        if (isMoving)
        {
            index = FindMotion(node);
            _styles.Layouts[_motions[index].From] = layout;
            _styles.Looks[_motions[index].From] = look;
            _styles.Words[_motions[index].From] = words;
        }
        else
        {
            index = MotionCount;
            MotionCount++;
            if (index == _motions.Length)
            {
                Array.Resize(ref _motions, index * 2);
            }

            ref MotionRow made = ref _motions[index];
            made = default;
            made.Node = node;
            made.From = _styles.Add(layout, look, words);
            made.Shown = _styles.Add(layout, look, words);
            _tree.Flags[node] |= ElementFlags.InMotion;
            _tree.StyleOf[node] = made.Shown;
        }

        ref MotionRow motion = ref _motions[index];
        motion.Time = 0;
        motion.Wait = way.Wait;
        motion.Seconds = way.Seconds;
        motion.IsEven = way.IsEven;
        motion.MovesLayout |= way.MovesLayout;
        motion.MovesLook |= way.MovesLook;
        motion.MovesColor |= way.MovesColor;
    }

    // How long a style says that a change takes.
    private void SetTime(ref MotionRow way, int node, in LookStyle look)
    {
        way.Seconds = look.TransitionSeconds;
        way.IsEven = look.IsEven;
        way.Wait = look.TransitionAfter;
        if (look.TransitionEach > 0)
        {
            way.Wait += look.TransitionEach * _tree.FindItemIndex(node);
        }
    }

    // Works out what a motion shows now.
    private void Show(in MotionRow motion)
    {
        LookStyle look = _styles.Looks[motion.To];
        float amount = 0;
        if (motion.Time > motion.Wait)
        {
            amount = (motion.Time - motion.Wait) / motion.Seconds;
        }

        if (!motion.IsEven)
        {
            // Quickly first and gently last.
            float left = 1 - amount;
            amount = 1 - (left * left * left);
        }

        look.Mix(_styles.Looks[motion.From], amount);
        _styles.Looks[motion.Shown] = look;
        if (motion.MovesLayout)
        {
            LayoutStyle layout = _styles.Layouts[motion.To];
            layout.Mix(_styles.Layouts[motion.From], amount);
            _styles.Layouts[motion.Shown] = layout;
            _tree.MarkUnmeasured(motion.Node);
        }
        else
        {
            _styles.Layouts[motion.Shown] = _styles.Layouts[motion.To];
        }

        WordStyle words = _styles.Words[motion.To];
        if (motion.MovesColor)
        {
            PaintColor to = words.Color;
            if (!words.HasColor)
            {
                to = FindColor(_tree.Parents[motion.Node]);
                words.Said |= WordStyle.GetBit(StylePropertyType.Color);
            }

            words.Color = PaintColor.Mix(_styles.Words[motion.From].Color, to, amount);
        }

        _styles.Words[motion.Shown] = words;
        if (motion.MovesLook || motion.MovesColor)
        {
            _tree.IsPaintStale = true;
        }
        else
        {
            MarkMoved(motion.Node);
        }
    }

    // The element is where it was going.
    private void Finish(int index)
    {
        MotionRow motion = _motions[index];
        _tree.StyleOf[motion.Node] = motion.To;
        _tree.Flags[motion.Node] &= ~ElementFlags.InMotion;
        _styles.Remove(motion.From);
        _styles.Remove(motion.Shown);
        MotionCount--;
        _motions[index] = _motions[MotionCount];
        if (motion.MovesLayout)
        {
            _tree.MarkUnmeasured(motion.Node);
        }

        if (motion.MovesLook || motion.MovesColor)
        {
            _tree.IsPaintStale = true;
        }
        else
        {
            MarkMoved(motion.Node);
        }
    }

    private void RefreshText(int node)
    {
        WordStyle words = _styles.Words[_tree.StyleOf[node]];
        int around = _tree.Parents[node];
        while (around != ElementTree.None && words.Said != ushort.MaxValue)
        {
            words.Inherit(_styles.Words[_tree.StyleOf[around]]);
            around = _tree.Parents[around];
        }

        WordStyle root = WordStyle.CreateRoot();
        words.Inherit(root);
        if (_tree.Texts.SetStyle(_tree.Rows[node], words))
        {
            _tree.MarkUnmeasured(node);
        }

        _tree.IsPaintStale = true;
    }
}
