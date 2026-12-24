namespace Straylight.Framework.Elements.Styles;

/// <summary>Whether an element stops the pointer.</summary>
public enum StyleHitsType : byte
{
    /// <summary>Where it can be used, or shows a fill.</summary>
    Auto,

    /// <summary>All over itself, seen or not.</summary>
    All,

    /// <summary>Never, nor does anything in it.</summary>
    None,
}
