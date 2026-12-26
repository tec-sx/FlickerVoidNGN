using System;

namespace Straylight.Framework.Elements.Samples;

/// <summary>What a view does with a property of its models, as far as a sample has to know it.</summary>
[Flags]
internal enum SampleUses : byte
{
    None = 0,

    /// <summary>A model properties of which are read.</summary>
    Model = 1 << 0,

    /// <summary>A model shown by the view made for it.</summary>
    Shown = 1 << 1,

    /// <summary>A list whose items are shown by the views made for them.</summary>
    ShownItems = 1 << 2,

    /// <summary>One of the items of a list, such as the page shown.</summary>
    Picked = 1 << 3,

    /// <summary>A method.</summary>
    Run = 1 << 4,

    /// <summary>A list of models, properties of which are read.</summary>
    Items = 1 << 5,
}
