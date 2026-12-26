namespace Straylight.Framework.Elements.Templates;

/// <summary>What an element is, which its tag says.</summary>
public enum ElementType : byte
{
    /// <summary>A box, seen or not, that holds others.</summary>
    Box,

    /// <summary>Words.</summary>
    Text,

    /// <summary>A sign from an icon file, by its name.</summary>
    Icon,

    /// <summary>An outline drawn from a path.</summary>
    Shape,

    Picture,

    /// <summary>A box that takes the focus and does something when it is pressed.</summary>
    Button,

    /// <summary>A value between two others, moved by its parts, the pointer and the keys.</summary>
    Slider,

    /// <summary>A line of text the player writes.</summary>
    Field,

    /// <summary>What is higher than its room, moved by the wheel, its bar and the focus.</summary>
    Scroll,

    /// <summary>One of several pages, sliding to the next.</summary>
    Pages,

    /// <summary>What is larger than its room both ways, dragged and scaled, such as a map.</summary>
    PanZoom,

    /// <summary>A scene of its own, drawn in its box.</summary>
    Stage,

    /// <summary>What lies in it, once for each item of a list.</summary>
    Each,

    /// <summary>The view made for a model.</summary>
    Show,
}
