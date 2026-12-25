using System;

namespace Straylight.Framework.Elements.Styles;

/// <summary>What an element is right now, which a style asks for with a colon, and from <see cref="FirstClass"/> up the classes it wears for a time.</summary>
[Flags]
public enum ElementStates : uint
{
    None = 0,

    /// <summary>The pointer is over it.</summary>
    Hover = 1 << 0,

    /// <summary>The keys act on it.</summary>
    Focus = 1 << 1,

    /// <summary>It or something in it has the focus.</summary>
    FocusWithin = 1 << 2,

    /// <summary>A press that began on it is held.</summary>
    Pressed = 1 << 3,

    Checked = 1 << 4,

    /// <summary>It can't be used now, by itself or by what it lies in.</summary>
    Disabled = 1 << 5,

    /// <summary>It was not on the screen in the picture before; it is so for one picture, which it changes from as its style takes time to.</summary>
    New = 1 << 6,

    /// <summary>The player writes in it.</summary>
    Writing = 1 << 7,

    /// <summary>The first of the classes a view puts on and takes off while it shows.</summary>
    FirstClass = 1 << 8,
}
