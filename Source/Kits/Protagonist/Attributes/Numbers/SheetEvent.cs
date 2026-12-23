using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Attributes.Numbers;

/// <summary>Something that happened to a sheet: an attribute, a modifier or a person event, named by its tag.</summary>
public struct SheetEvent
{
    public SheetEventType Type;
    public Sheet Sheet;

    /// <summary>The sheet's person in a loaded scene; none while there is none.</summary>
    public Entity Entity;
    public Tag Subject;

    /// <summary>What gave the modifier.</summary>
    public Tag Source;
    public float Old;
    public float New;
}
