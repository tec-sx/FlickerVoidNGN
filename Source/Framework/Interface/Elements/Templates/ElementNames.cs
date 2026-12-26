using Straylight.Framework.Elements.Styles;

namespace Straylight.Framework.Elements.Templates;

/// <summary>The tags and the attributes a view's file can use.</summary>
public static class ElementNames
{
    /// <summary>What a tag of the system's own makes, and how it places what lies in it; false for a component's tag.</summary>
    public static bool TryFind(string tag, out ElementType type, out StyleLayoutType layout)
    {
        type = ElementType.Box;
        layout = StyleLayoutType.Overlay;
        switch (tag)
        {
            case "Box":
                return true;
            case "Row":
                layout = StyleLayoutType.Row;
                return true;
            case "Column":
                layout = StyleLayoutType.Column;
                return true;
            case "Wrap":
                layout = StyleLayoutType.Wrap;
                return true;
            case "Grid":
                layout = StyleLayoutType.Grid;
                return true;
            case "Text":
                type = ElementType.Text;
                return true;
            case "Icon":
                type = ElementType.Icon;
                return true;
            case "Shape":
                type = ElementType.Shape;
                return true;
            case "Picture":
                type = ElementType.Picture;
                return true;
            case "Button":
                type = ElementType.Button;
                return true;
            case "Slider":
                type = ElementType.Slider;
                return true;
            case "Field":
                type = ElementType.Field;
                return true;
            case "Scroll":
                type = ElementType.Scroll;
                return true;
            case "Pages":
                type = ElementType.Pages;
                return true;
            case "PanZoom":
                type = ElementType.PanZoom;
                return true;
            case "Stage":
                type = ElementType.Stage;
                return true;
            case "Each":
                type = ElementType.Each;
                return true;
            case "Show":
                type = ElementType.Show;
                return true;
            default:
                return false;
        }
    }

    /// <summary>Whether what lies in a tag of the type is laid out by it; a text, an icon and the like hold nothing.</summary>
    public static bool CanHold(ElementType type)
    {
        switch (type)
        {
            case ElementType.Text:
            case ElementType.Icon:
            case ElementType.Shape:
            case ElementType.Picture:
            case ElementType.Stage:
            case ElementType.Show:
                return false;
            default:
                return true;
        }
    }

    /// <summary>What an attribute of a name says of an element of the type, or none when it says nothing there.</summary>
    public static ElementAttributeType FindAttribute(string name, ElementType type)
    {
        ElementAttributeType common = FindCommon(name);
        if (common != ElementAttributeType.None && type != ElementType.Each)
        {
            return common;
        }

        switch (type)
        {
            case ElementType.Text:
                return Match(name, "text", ElementAttributeType.Text);
            case ElementType.Icon:
                return Match(name, "name", ElementAttributeType.Name);
            case ElementType.Shape:
                return Match(name, "path", ElementAttributeType.Path);
            case ElementType.Picture:
                return Match(name, "source", ElementAttributeType.Source);
            case ElementType.Each:
                return Match(name, "in", ElementAttributeType.In);
            case ElementType.Show:
                if (name == "view")
                {
                    return ElementAttributeType.View;
                }

                return Match(name, "model", ElementAttributeType.Model);
            case ElementType.Pages:
                if (name == "shown")
                {
                    return ElementAttributeType.Shown;
                }

                return Match(name, "in", ElementAttributeType.In);
            case ElementType.Stage:
                return Match(name, "scene", ElementAttributeType.Scene);
            case ElementType.Slider:
                return FindOfSlider(name);
            case ElementType.Field:
                if (name == "most")
                {
                    return ElementAttributeType.Most;
                }

                return Match(name, "value", ElementAttributeType.Value);
            case ElementType.PanZoom:
                return FindOfPanZoom(name);
            default:
                return ElementAttributeType.None;
        }
    }

    /// <summary>What a word says an element is of the slider, scroll or field it lies in, or none.</summary>
    public static ElementPartType FindPart(string word, ElementType whole)
    {
        if (whole == ElementType.Field)
        {
            switch (word)
            {
                case "words":
                    return ElementPartType.Words;
                case "caret":
                    return ElementPartType.Caret;
                case "fill":
                    return ElementPartType.Fill;
                default:
                    return ElementPartType.None;
            }
        }

        if (word == "thumb")
        {
            return ElementPartType.Thumb;
        }

        if (whole == ElementType.Scroll)
        {
            if (word == "bar")
            {
                return ElementPartType.Bar;
            }

            return ElementPartType.None;
        }

        switch (word)
        {
            case "track":
                return ElementPartType.Track;
            case "fill":
                return ElementPartType.Fill;
            case "less":
                return ElementPartType.Less;
            case "more":
                return ElementPartType.More;
            default:
                return ElementPartType.None;
        }
    }

    private static ElementAttributeType Match(string name, string wanted, ElementAttributeType attribute)
    {
        if (name == wanted)
        {
            return attribute;
        }

        return ElementAttributeType.None;
    }

    private static ElementAttributeType FindCommon(string name)
    {
        switch (name)
        {
            case "id":
                return ElementAttributeType.Id;
            case "press":
                return ElementAttributeType.Press;
            case "accept":
                return ElementAttributeType.Accept;
            case "checked":
                return ElementAttributeType.Checked;
            case "enabled":
                return ElementAttributeType.Enabled;
            case "focusable":
                return ElementAttributeType.Focusable;
            case "first":
                return ElementAttributeType.First;
            case "holds-focus":
                return ElementAttributeType.HoldsFocus;
            case "focused":
                return ElementAttributeType.Focused;
            case "chosen":
                return ElementAttributeType.Chosen;
            case "part":
                return ElementAttributeType.Part;
            default:
                return ElementAttributeType.None;
        }
    }

    private static ElementAttributeType FindOfSlider(string name)
    {
        switch (name)
        {
            case "value":
                return ElementAttributeType.Value;
            case "least":
                return ElementAttributeType.Least;
            case "most":
                return ElementAttributeType.Most;
            case "step":
                return ElementAttributeType.Step;
            default:
                return ElementAttributeType.None;
        }
    }

    private static ElementAttributeType FindOfPanZoom(string name)
    {
        switch (name)
        {
            case "zoom":
                return ElementAttributeType.Zoom;
            case "center":
                return ElementAttributeType.Center;
            case "least-zoom":
                return ElementAttributeType.LeastZoom;
            case "most-zoom":
                return ElementAttributeType.MostZoom;
            default:
                return ElementAttributeType.None;
        }
    }
}
