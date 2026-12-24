using System;

namespace Straylight.Framework.Elements.Tree;

/// <summary>What the system remembers of an element beside its states.</summary>
[Flags]
internal enum ElementFlags : ushort
{
    None = 0,

    /// <summary>It, or something in it, has to be measured again, and placed again.</summary>
    Unmeasured = 1 << 0,
    Unplaced = 1 << 1,

    /// <summary>Its style is a row of its own, as a model says some of it.</summary>
    OwnStyle = 1 << 2,

    /// <summary>It is on its way from one look to another.</summary>
    InMotion = 1 << 3,

    /// <summary>It takes the focus.</summary>
    Focusable = 1 << 4,

    /// <summary>It is the one of its part of the view that takes the focus first.</summary>
    First = 1 << 5,

    /// <summary>The focus goes to it as it shows and does not leave it by the keys.</summary>
    HoldsFocus = 1 << 6,

    /// <summary>It was painted in a group of its own.</summary>
    Grouped = 1 << 7,

    /// <summary>It was painted.</summary>
    Seen = 1 << 8,

    /// <summary>It is said itself to be of no use now; what lies in it is not either.</summary>
    Off = 1 << 9,
}
