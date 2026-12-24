namespace Straylight.Framework.Elements.Styles;

/// <summary>What a row or a column does with the room its items leave.</summary>
public enum StyleJustifyType : byte
{
    /// <summary>It stays after them.</summary>
    Start,

    /// <summary>Half before them and half after.</summary>
    Center,

    /// <summary>It stays before them.</summary>
    End,

    /// <summary>It goes between them, as much between each two.</summary>
    Between,
}
