using System;

namespace Straylight.Framework.Elements.Texts;

/// <summary>What a letter means to the line it stands in.</summary>
[Flags]
internal enum GlyphBreaks : byte
{
    None = 0,

    /// <summary>A line may end after it.</summary>
    CanEnd = 1 << 0,

    /// <summary>A line ends after it.</summary>
    Ends = 1 << 1,

    /// <summary>It is a space, which takes no room at a line's end.</summary>
    IsSpace = 1 << 2,
}
