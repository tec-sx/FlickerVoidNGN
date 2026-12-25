using Straylight.Kits.Attributes.Numbers;

namespace Straylight.Kits.Attributes;

/// <summary>A row of the <c>attributes</c> kind: the entity's sheet; null while another entity has the kept one it names.</summary>
public struct AttributesRow
{
    public Sheet? Sheet;

    /// <summary>The sheet the row names, for one it was refused.</summary>
    public SheetDefinition? Definition;
}
