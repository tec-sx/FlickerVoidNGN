namespace Straylight.Framework.Elements.Markup;

/// <summary>What a binding asks of the value it reads instead of showing it.</summary>
public enum BindingTestType : byte
{
    /// <summary>Nothing: the value itself.</summary>
    None,

    /// <summary>Whether it is empty: false, nothing, 0 or a text without letters.</summary>
    IsEmpty,

    /// <summary>Whether it is anything but empty.</summary>
    IsGiven,

    /// <summary>Whether it is the name or number written beside it.</summary>
    IsEqual,

    /// <summary>Whether it is another than the one written beside it.</summary>
    IsOther,
}
