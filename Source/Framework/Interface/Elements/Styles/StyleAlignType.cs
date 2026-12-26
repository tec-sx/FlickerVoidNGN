namespace Straylight.Framework.Elements.Styles;

/// <summary>Where an element stands in room larger than itself, across or down.</summary>
public enum StyleAlignType : byte
{
    /// <summary>As what it lies in says of its items.</summary>
    Auto,

    /// <summary>It fills the room.</summary>
    Stretch,

    /// <summary>At the left or the top.</summary>
    Start,

    Center,

    /// <summary>At the right or the bottom.</summary>
    End,
}
