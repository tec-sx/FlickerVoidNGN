namespace Straylight.Framework.Elements.Templates;

/// <summary>What an element is of the slider, the scroll or the field it lies in, which <c>part="thumb"</c> says.</summary>
public enum ElementPartType : byte
{
    None,

    /// <summary>What a slider's value runs along, from its left to its right; the slider itself where none is said.</summary>
    Track,

    /// <summary>Reaches from the track's left to the value, or lies behind what is selected of a field's words.</summary>
    Fill,

    /// <summary>Stands at the value, or beside what a scroll shows, and is dragged.</summary>
    Thumb,

    /// <summary>Pressed, takes a slider a step down or up.</summary>
    Less,
    More,

    /// <summary>What a scroll's thumb runs along, there only while not all fits.</summary>
    Bar,

    /// <summary>What is written in a field, and where the next letter goes, there only while it is written in.</summary>
    Words,
    Caret,
}
