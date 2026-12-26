using System.Collections.Generic;
using Straylight.Framework.Elements.Markup;
using Straylight.Framework.Elements.Styles;

namespace Straylight.Framework.Elements.Templates;

/// <summary>An element as its view's file makes it, with the rules that can speak of it already found.</summary>
public sealed class TemplateNode
{
    public const int None = -1;

    public readonly int Index;
    public readonly int Parent;
    public readonly ElementType Type;
    public readonly StyleLayoutType Layout;

    /// <summary>The tag that made it, and where.</summary>
    public readonly MarkupElement Element;

    /// <summary>The tags of the components it is the outermost element of, the innermost first.</summary>
    public readonly List<MarkupElement> Uses = new List<MarkupElement>();

    /// <summary>The first element after it that does not lie in it.</summary>
    public int End;

    /// <summary>The scope of what lies in it, for an Each or Pages.</summary>
    public int ItemScope = TemplateScope.None;

    /// <summary>What it is of the slider or scroll it lies in, and that one.</summary>
    public ElementPartType Part;
    public int PartOf = None;

    /// <summary>The classes it always wears.</summary>
    public readonly List<string> Classes = new List<string>();

    /// <summary>The classes it may wear for a time, with their places among the states.</summary>
    public readonly Dictionary<string, ElementStates> TimedClasses = new Dictionary<string, ElementStates>();

    public readonly List<TemplateAttribute> Attributes = new List<TemplateAttribute>();

    /// <summary>What its styles say, in order.</summary>
    public readonly List<StyleStep> Steps = new List<StyleStep>();

    /// <summary>The style's properties a view model gives, which have the last word.</summary>
    public readonly List<TemplateBinding> BoundStyles = new List<TemplateBinding>();

    /// <summary>The states of its own that some rule asks for, of it or of what lies in it.</summary>
    public ElementStates Watched;

    /// <summary>Whether what lies in it asks for its states too.</summary>
    public bool IsWatchedFromInside;

    internal TemplateNode(int index, int parent, ElementType type, StyleLayoutType layout, MarkupElement element)
    {
        Index = index;
        Parent = parent;
        Type = type;
        Layout = layout;
        Element = element;
    }

    /// <summary>Whether it is what a tag's name makes, by itself or as a component's outermost element.</summary>
    public bool IsCalled(string name)
    {
        if (Element.Name == name)
        {
            return true;
        }

        for (int i = 0; i < Uses.Count; i++)
        {
            if (Uses[i].Name == name)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>What the tag says an attribute is, or null.</summary>
    public string? Find(ElementAttributeType attribute)
    {
        for (int i = 0; i < Attributes.Count; i++)
        {
            if (Attributes[i].Attribute == attribute)
            {
                return Attributes[i].Words;
            }
        }

        return null;
    }
}
