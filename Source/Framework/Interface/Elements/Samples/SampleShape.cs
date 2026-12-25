using System;
using System.Collections.Generic;
using Straylight.Framework.Elements.Templates;

namespace Straylight.Framework.Elements.Samples;

/// <summary>All that a view reads of its models, by name, whichever of them has it.</summary>
internal sealed class SampleShape
{
    public readonly ViewTemplate Template;

    /// <summary>The names in the order they are first read.</summary>
    public readonly List<string> Names = new List<string>();

    private readonly Dictionary<string, SampleUses> _uses = new Dictionary<string, SampleUses>(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _views = new Dictionary<string, string>(StringComparer.Ordinal);

    public SampleShape(ViewTemplate template)
    {
        Template = template;
        List<TemplateScope> scopes = template.Scopes;
        for (int i = 0; i < scopes.Count; i++)
        {
            string? property = scopes[i].Property;
            if (property != null)
            {
                Add(property, SampleUses.Model);
                AddItems(scopes[i].Parent);
            }

            List<TemplateBinding> bindings = scopes[i].Bindings;
            for (int binding = 0; binding < bindings.Count; binding++)
            {
                AddBinding(i, bindings[binding]);
            }
        }
    }

    public SampleUses GetUses(string name)
    {
        SampleUses uses;
        _uses.TryGetValue(name, out uses);
        return uses;
    }

    /// <summary>The view that the tag showing a model names, or null where its kind of model has one of its own.</summary>
    public string? FindView(string name)
    {
        string? view;
        _views.TryGetValue(name, out view);
        return view;
    }

    public void Add(string name, SampleUses uses)
    {
        SampleUses known;
        if (!_uses.TryGetValue(name, out known))
        {
            Names.Add(name);
        }

        _uses[name] = known | uses;
    }

    /// <summary>Whether something reads a name of the model of one of the scopes.</summary>
    public bool IsRead(List<int> scopes, string name)
    {
        for (int i = 0; i < Template.Scopes.Count; i++)
        {
            if (Template.Scopes[i].Property == name && scopes.Contains(Template.Scopes[i].Parent))
            {
                return true;
            }
        }

        for (int i = 0; i < scopes.Count; i++)
        {
            List<TemplateBinding> bindings = Template.Scopes[scopes[i]].Bindings;
            for (int binding = 0; binding < bindings.Count; binding++)
            {
                TemplatePart[] parts = bindings[binding].Parts;
                for (int part = 0; part < parts.Length; part++)
                {
                    if (parts[part].Words == null && parts[part].Scope == scopes[i] && parts[part].Property == name)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>Adds the scopes that what a property of some scopes is, or an item of it, is read by.</summary>
    public void FindInner(List<int> scopes, string property, List<int> models, List<int> items)
    {
        for (int i = 0; i < Template.Scopes.Count; i++)
        {
            TemplateScope scope = Template.Scopes[i];
            if (scope.Items == TemplateNode.None)
            {
                if (scope.Property == property && scopes.Contains(scope.Parent))
                {
                    models.Add(i);
                }

                continue;
            }

            // The list may be a property of another model than the one around it, as in {Menu.Pages}.
            TemplatePart? list = FindListOf(scope.Items);
            if (list != null && list.Property == property && scopes.Contains(list.Scope))
            {
                items.Add(i);
            }
        }
    }

    // A property is read of what the scope is, so where that is a list's item, the list is one of models.
    private void AddItems(int scope)
    {
        string? list = FindList(scope);
        if (list != null)
        {
            Add(list, SampleUses.Items);
        }
    }

    // The property whose items a scope is for, if any.
    private string? FindList(int scope)
    {
        if (Template.Scopes[scope].Items == TemplateNode.None)
        {
            return null;
        }

        TemplatePart? list = FindListOf(Template.Scopes[scope].Items);
        if (list == null)
        {
            return null;
        }

        return list.Property;
    }

    // What an Each or Pages goes through: a property, or none for the items of a list that is an item itself.
    private TemplatePart? FindListOf(int node)
    {
        for (int i = 0; i < Template.Scopes.Count; i++)
        {
            List<TemplateBinding> bindings = Template.Scopes[i].Bindings;
            for (int binding = 0; binding < bindings.Count; binding++)
            {
                if (bindings[binding].Node == node && bindings[binding].Attribute == ElementAttributeType.In)
                {
                    return bindings[binding].Parts[0];
                }
            }
        }

        return null;
    }

    private void AddBinding(int scope, TemplateBinding binding)
    {
        SampleUses uses = SampleUses.None;
        switch (binding.Attribute)
        {
            case ElementAttributeType.Model:
                uses = SampleUses.Shown;
                break;
            case ElementAttributeType.Shown:
            case ElementAttributeType.Focused:
            case ElementAttributeType.Chosen:
                uses = SampleUses.Picked;
                break;
            case ElementAttributeType.Press:
            case ElementAttributeType.Accept:
                uses = SampleUses.Run;
                break;
        }

        for (int i = 0; i < binding.Parts.Length; i++)
        {
            TemplatePart part = binding.Parts[i];
            if (part.Words != null || part.Scope != scope)
            {
                continue;
            }

            string? name = part.Property;
            if (name != null)
            {
                AddItems(scope);
            }
            else if (uses == SampleUses.Shown)
            {
                name = FindList(scope);
                uses = SampleUses.ShownItems;
            }

            if (name == null)
            {
                continue;
            }

            Add(name, uses);
            string? view = Template.Nodes[binding.Node].Find(ElementAttributeType.View);
            if (view != null && (uses & (SampleUses.Shown | SampleUses.ShownItems)) != 0)
            {
                _views[name] = view;
            }
        }
    }
}
