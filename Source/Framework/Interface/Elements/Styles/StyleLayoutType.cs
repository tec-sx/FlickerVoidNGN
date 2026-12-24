namespace Straylight.Framework.Elements.Styles;

/// <summary>How an element places what lies in it.</summary>
public enum StyleLayoutType : byte
{
    /// <summary>One over another, each with the whole room.</summary>
    Overlay,

    /// <summary>One beside another.</summary>
    Row,

    /// <summary>One under another.</summary>
    Column,

    /// <summary>One beside another, in as many lines as they need.</summary>
    Wrap,

    /// <summary>In columns and rows that line up.</summary>
    Grid,
}
