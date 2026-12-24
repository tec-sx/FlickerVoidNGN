namespace Straylight.Framework.Elements.Templates;

/// <summary>What a tag can say of its element that is no style.</summary>
public enum ElementAttributeType : byte
{
    None,

    /// <summary>A name code finds it by.</summary>
    Id,

    /// <summary>A Text's words.</summary>
    Text,

    /// <summary>An Icon's name in the icon files.</summary>
    Name,

    /// <summary>A Shape's outline, as SVG writes one.</summary>
    Path,

    /// <summary>A Picture's file or texture.</summary>
    Source,

    /// <summary>The model's method that runs as it is pressed.</summary>
    Press,

    /// <summary>The method that runs as the keys take it, where that is not what a press does.</summary>
    Accept,

    Checked,
    Enabled,

    /// <summary>Whether it takes the focus.</summary>
    Focusable,

    /// <summary>Whether it is the one of its part of the view that takes the focus first.</summary>
    First,

    /// <summary>Whether the focus goes to it as it shows and back where it was as it hides, and does not leave it by the keys.</summary>
    HoldsFocus,

    /// <summary>The model's property that is told the item whose element in it has the focus.</summary>
    Focused,

    /// <summary>The one that is told it only as the keys go there or it is pressed, not as the pointer passes over it.</summary>
    Chosen,

    /// <summary>An Each's or Pages' list.</summary>
    In,

    /// <summary>A Show's model.</summary>
    Model,

    /// <summary>A Show's view, where it is not the one made for the model.</summary>
    View,

    /// <summary>The page shown, one of the list's.</summary>
    Shown,

    /// <summary>A Slider's value and what it moves between.</summary>
    Value,
    Least,
    Most,
    Step,

    /// <summary>What an element in a Slider or a Scroll is of it, an <see cref="ElementPartType"/>.</summary>
    Part,

    Zoom,
    LeastZoom,
    MostZoom,

    /// <summary>The point of a PanZoom's content at its middle.</summary>
    Center,

    /// <summary>A Stage's scene.</summary>
    Scene,

    /// <summary>A class worn while a value holds, <c>class.off</c>.</summary>
    Class,

    /// <summary>A style's property said by the tag itself.</summary>
    Style,
}
