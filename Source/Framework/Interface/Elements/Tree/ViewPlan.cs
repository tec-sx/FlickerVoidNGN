using System;
using System.Collections.Generic;
using System.Globalization;
using Straylight.Framework.Elements.Markup;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Templates;

namespace Straylight.Framework.Elements.Tree;

/// <summary>A view's template made ready to make elements from: which are made together, the models they read and the styles they start with.</summary>
internal sealed class ViewPlan
{
    /// <summary>Rules of one element that can come and go, one bit of its style's number each.</summary>
    private const int MostSteps = 64;

    public readonly ViewTemplate Template;

    /// <summary>The elements as the template counts them.</summary>
    public readonly PlanNode[] Nodes;

    /// <summary>The view's own elements first, then a block for the items of each list.</summary>
    public readonly List<PlanBlock> Blocks = new List<PlanBlock>();

    private readonly StyleTable _styles;
    private readonly List<Dictionary<int, int>> _scopes = new List<Dictionary<int, int>>();

    public ViewPlan(ViewTemplate template, StyleTable styles)
    {
        Template = template;
        _styles = styles;
        Nodes = new PlanNode[template.Nodes.Count];
        AddBlock(PlanNode.None, PlanNode.None);
        for (int i = 0; i < Nodes.Length; i++)
        {
            AddNode(template.Nodes[i]);
        }

        for (int i = 0; i < Nodes.Length; i++)
        {
            AddSteps(Nodes[i]);
            AddAttributes(Nodes[i]);
        }

        AddBindings();
        for (int i = 0; i < Blocks.Count; i++)
        {
            Link(Blocks[i]);
        }
    }

    /// <summary>Gives back the styles its elements had.</summary>
    public void Release()
    {
        for (int i = 0; i < Nodes.Length; i++)
        {
            PlanNode node = Nodes[i];
            _styles.Remove(node.Style);
            for (int variant = 0; variant < node.Variants.Length; variant++)
            {
                if (node.Variants[variant].Style != node.Style)
                {
                    _styles.Remove(node.Variants[variant].Style);
                }
            }

            node.Variants = Array.Empty<StyleVariant>();
        }
    }

    /// <summary>The style an element has while some of its rules hold, worked out the first time they do.</summary>
    public int FindStyle(PlanNode node, ulong holding)
    {
        if (holding == 0)
        {
            return node.Style;
        }

        StyleVariant[] variants = node.Variants;
        for (int i = 0; i < variants.Length; i++)
        {
            if (variants[i].Holding == holding)
            {
                return variants[i].Style;
            }
        }

        LayoutStyle layout = _styles.Layouts[node.Style];
        LookStyle look = _styles.Looks[node.Style];
        WordStyle words = _styles.Words[node.Style];
        int bit = 0;
        for (int i = 0; i < node.Steps.Length; i++)
        {
            ref PlanStep step = ref node.Steps[i];
            bool holds = true;
            if (step.Needs.Length > 0)
            {
                holds = (holding & (1ul << bit)) != 0;
                bit++;
            }

            if (holds)
            {
                Apply(step.Values, ref layout, ref look, ref words);
            }
        }

        StyleVariant variant;
        variant.Holding = holding;
        variant.Style = _styles.Add(layout, look, words);
        Array.Resize(ref node.Variants, variants.Length + 1);
        node.Variants[variants.Length] = variant;
        return variant.Style;
    }

    private static void Apply(StyleValue[] values, ref LayoutStyle layout, ref LookStyle look, ref WordStyle words)
    {
        for (int i = 0; i < values.Length; i++)
        {
            StyleTable.Apply(values[i], ref layout, ref look, ref words);
        }
    }

    // Backwards, so each is put before those that come after it.
    private static void Link(PlanBlock block)
    {
        int top = PlanNode.None;
        for (int i = block.Nodes.Count - 1; i >= 0; i--)
        {
            PlanNode node = block.Nodes[i];
            if (node.Parent == PlanNode.None)
            {
                node.Next = top;
                top = i;
            }
            else
            {
                PlanNode parent = block.Nodes[node.Parent];
                node.Next = parent.First;
                parent.First = i;
            }
        }
    }

    private int AddBlock(int host, int around)
    {
        PlanBlock block = new PlanBlock(host, around);
        PlanScope given = new PlanScope(ScopeType.Given, 0, 0, null);
        block.Scopes.Add(given);
        Blocks.Add(block);
        _scopes.Add(new Dictionary<int, int>());
        return Blocks.Count - 1;
    }

    private void AddNode(TemplateNode template)
    {
        PlanNode node = new PlanNode(template);
        Nodes[template.Index] = node;
        if (template.Parent != TemplateNode.None)
        {
            PlanNode parent = Nodes[template.Parent];
            node.Block = parent.Block;
            node.Parent = parent.Local;
            if (parent.Items != PlanNode.None)
            {
                node.Block = parent.Items;
                node.Parent = PlanNode.None;
            }
        }

        PlanBlock block = Blocks[node.Block];
        node.Local = block.Nodes.Count;
        block.Nodes.Add(node);
        if (template.Type == ElementType.Each || template.Type == ElementType.Pages)
        {
            block.Hosts.Add(node.Local);
            node.Items = AddBlock(template.Index, node.Block);
            _scopes[node.Items].Add(template.ItemScope, 0);
        }
        else if (template.Type == ElementType.Show)
        {
            block.Hosts.Add(node.Local);
        }

        if (node.IsActing)
        {
            block.Acting.Add(node.Local);
        }

        if (template.Part != ElementPartType.None)
        {
            PlanNode whole = Nodes[template.PartOf];
            node.Part = template.Part;
            node.PartOf = whole.Local;
            whole.Parts[(int)template.Part] = node.Local;
        }
    }

    private void AddSteps(PlanNode node)
    {
        List<StyleStep> steps = node.Template.Steps;
        LayoutStyle layout = LayoutStyle.CreateDefault();
        LookStyle look = LookStyle.CreateDefault();
        WordStyle words = default;
        layout.Layout = node.Template.Layout;
        int first = 0;
        while (first < steps.Count && steps[first].Needs.Length == 0)
        {
            Apply(steps[first].Values, ref layout, ref look, ref words);
            first++;
        }

        // What always holds but comes after what may not has to be said again after it.
        int asked = 0;
        node.Steps = new PlanStep[steps.Count - first];
        for (int i = first; i < steps.Count; i++)
        {
            StyleStep step = steps[i];
            PlanStep planned;
            planned.Values = step.Values;
            planned.Needs = new PlanNeed[step.Needs.Length];
            for (int need = 0; need < step.Needs.Length; need++)
            {
                PlanNode other = Nodes[step.Needs[need].Node];
                planned.Needs[need].Outward = CountOutward(node.Block, other.Block);
                planned.Needs[need].Local = other.Local;
                planned.Needs[need].States = step.Needs[need].States;
                node.AsksOthers |= other != node;
            }

            node.Steps[i - first] = planned;
            if (step.Needs.Length > 0)
            {
                asked++;
                node.IsMover |= IsPlace(step.Values);
            }
            else
            {
                Apply(step.Values, ref layout, ref look, ref words);
            }
        }

        if (asked > MostSteps)
        {
            throw new MarkupException(node.Template.Element, "more than " + MostSteps.ToString(CultureInfo.InvariantCulture) + " rules that come and go speak of this element.");
        }

        node.Style = _styles.Add(layout, look, words);
    }

    private static bool IsPlace(StyleValue[] values)
    {
        for (int i = 0; i < values.Length; i++)
        {
            if (IsPlace(values[i].Property))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsPlace(StylePropertyType property)
    {
        return property == StylePropertyType.X
            || property == StylePropertyType.Y
            || property == StylePropertyType.Scale
            || property == StylePropertyType.Turn
            || property == StylePropertyType.Opacity;
    }

    private int CountOutward(int block, int outer)
    {
        int count = 0;
        while (block != outer)
        {
            block = Blocks[block].Around;
            count++;
        }

        return count;
    }

    private static void AddAttributes(PlanNode node)
    {
        List<TemplateAttribute> attributes = node.Template.Attributes;
        List<PlanBinding> planned = new List<PlanBinding>();
        for (int i = 0; i < attributes.Count; i++)
        {
            TemplateAttribute attribute = attributes[i];
            if (attribute.Attribute == ElementAttributeType.Id)
            {
                node.Id = attribute.Words;
                continue;
            }

            PlanBinding binding = new PlanBinding();
            binding.Local = node.Local;
            binding.Attribute = attribute.Attribute;
            binding.Place = attribute.Place;
            binding.Parts = new PlanPart[attribute.Parts.Length];
            for (int part = 0; part < binding.Parts.Length; part++)
            {
                binding.Parts[part] = CreateWords(attribute.Parts[part].Words!);
            }

            planned.Add(binding);
        }

        node.Attributes = planned.ToArray();
    }

    private void AddBindings()
    {
        List<TemplateBinding> done = new List<TemplateBinding>();
        for (int scope = 0; scope < Template.Scopes.Count; scope++)
        {
            List<TemplateBinding> bindings = Template.Scopes[scope].Bindings;
            for (int i = 0; i < bindings.Count; i++)
            {
                if (!done.Contains(bindings[i]))
                {
                    done.Add(bindings[i]);
                    AddBinding(bindings[i]);
                }
            }
        }
    }

    private void AddBinding(TemplateBinding binding)
    {
        PlanNode node = Nodes[binding.Node];
        PlanBinding planned = new PlanBinding();
        planned.Local = node.Local;
        planned.Attribute = binding.Attribute;
        planned.Property = binding.Property;
        planned.Class = binding.Class;
        planned.Place = binding.Place;
        planned.Parts = new PlanPart[binding.Parts.Length];
        List<int> read = new List<int>();
        for (int i = 0; i < planned.Parts.Length; i++)
        {
            planned.Parts[i] = CreatePart(node.Block, binding.Parts[i], binding.Place);
            if (planned.Parts[i].Scope >= 0 && !read.Contains(planned.Parts[i].Scope))
            {
                read.Add(planned.Parts[i].Scope);
            }
        }

        switch (binding.Attribute)
        {
            case ElementAttributeType.Press:
                node.Press = planned;
                return;
            case ElementAttributeType.Accept:
                node.Accept = planned;
                return;
            case ElementAttributeType.Focused:
                node.Focused = planned;
                return;
            case ElementAttributeType.Value:
                node.Value = planned;
                break;
            case ElementAttributeType.Zoom:
                node.Zoom = planned;
                break;
            case ElementAttributeType.Center:
                node.Center = planned;
                break;
            case ElementAttributeType.Style:
                node.IsMover |= IsPlace(binding.Property);
                AddLast(ref node.BoundStyles, planned);
                break;
        }

        for (int i = 0; i < read.Count; i++)
        {
            List<PlanBinding> bindings = Blocks[node.Block].Scopes[read[i]].Bindings;
            bool isSaid = false;
            if (binding.Attribute == ElementAttributeType.Style)
            {
                // All that is bound of an element's style is worked out together, so once is enough.
                for (int other = 0; other < bindings.Count; other++)
                {
                    isSaid |= bindings[other].Attribute == ElementAttributeType.Style && bindings[other].Local == node.Local;
                }
            }

            if (!isSaid)
            {
                bindings.Add(planned);
            }
        }
    }

    private static void AddLast(ref PlanBinding[] bindings, PlanBinding binding)
    {
        // A tag's own words replace those of the component it stands for.
        for (int i = 0; i < bindings.Length; i++)
        {
            if (bindings[i].Property == binding.Property)
            {
                bindings[i] = binding;
                return;
            }
        }

        Array.Resize(ref bindings, bindings.Length + 1);
        bindings[bindings.Length - 1] = binding;
    }

    private static PlanPart CreateWords(string words)
    {
        PlanPart part = new PlanPart();
        part.Scope = PlanNode.None;
        part.Words = words;
        if (words.Length > 1 && words[0] == '@')
        {
            string rest = words.Substring(1);
            if (rest[0] == '@')
            {
                part.Words = rest;
            }
            else
            {
                part.Key = rest;
            }
        }

        return part;
    }

    private PlanPart CreatePart(int block, TemplatePart template, MarkupAttribute place)
    {
        if (template.Words != null)
        {
            return CreateWords(template.Words);
        }

        PlanPart part = new PlanPart();
        part.Property = template.Property;
        part.Test = template.Test;
        part.Compared = template.Compared;
        part.Format = template.Format;
        part.Place = place;
        int scope = FindScope(block, template.Scope, place);
        AddPart(block, scope, part);
        return part;
    }

    private void AddPart(int block, int scope, PlanPart part)
    {
        List<PlanPart> parts = Blocks[block].Scopes[scope].Parts;
        part.Scope = scope;
        part.Index = parts.Count;
        parts.Add(part);
    }

    // The place of a model the template reads among those a block's elements do, and of the ones it comes from before it.
    private int FindScope(int block, int scope, MarkupAttribute place)
    {
        int found;
        if (scope == 0 && block == 0)
        {
            return 0;
        }

        if (_scopes[block].TryGetValue(scope, out found))
        {
            return found;
        }

        int home = FindHome(scope);
        PlanScope planned;
        if (home == block)
        {
            TemplateScope template = Template.Scopes[scope];
            int source = FindScope(block, template.Parent, place);
            PlanPart part = new PlanPart();
            part.Property = template.Property;
            part.Place = place;
            AddPart(block, source, part);
            planned = new PlanScope(ScopeType.Property, 0, source, part);
        }
        else
        {
            int source = FindScope(home, scope, place);
            int outward = CountOutward(block, home);
            planned = new PlanScope(ScopeType.Outer, outward, source, null);
        }

        List<PlanScope> scopes = Blocks[block].Scopes;
        scopes.Add(planned);
        _scopes[block].Add(scope, scopes.Count - 1);
        return scopes.Count - 1;
    }

    // The block a model is given to: the one of a list's items, or the view's own.
    private int FindHome(int scope)
    {
        TemplateScope template = Template.Scopes[scope];
        while (template.Property != null)
        {
            template = Template.Scopes[template.Parent];
        }

        if (template.Items == TemplateScope.None)
        {
            return 0;
        }

        return Nodes[template.Items].Items;
    }
}
