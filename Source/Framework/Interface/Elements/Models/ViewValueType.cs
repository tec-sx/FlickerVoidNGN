namespace Straylight.Framework.Elements.Models;

/// <summary>What kind of value a view model's property has, as far as a view can use it.</summary>
public enum ViewValueType : byte
{
    /// <summary>None: a text left out, a model that isn't there.</summary>
    Nothing,

    /// <summary>Yes or no.</summary>
    Switch,

    Number,

    /// <summary>One of an enum's names.</summary>
    Choice,

    /// <summary>Words, as they stand or by their key.</summary>
    Text,

    /// <summary>A place or a size, across and down.</summary>
    Point,

    Color,

    /// <summary>Another view model.</summary>
    Model,

    /// <summary>A list of view models or of texts.</summary>
    List,

    /// <summary>An object only an element knows what to do with, such as a texture or a stage.</summary>
    Object,

    /// <summary>A method the view can run.</summary>
    Action,
}
