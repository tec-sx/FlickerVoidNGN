namespace Straylight.Framework.Elements.Samples;

/// <summary>A property a sample gives by naming what it gives elsewhere, <c>Pages[1]</c>, found once all of it is read.</summary>
internal struct SampleReference
{
    public const int None = -1;

    public SampleModel Model;
    public int Property;

    /// <summary>Its place in the list the property is, or none where it is the property itself.</summary>
    public int Item;
    public string Path;
}
