using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Attributes.Rolls;

/// <summary>A check was rolled: by whom, at what, and how it went.</summary>
public struct CheckEvent
{
    public Tag Check;
    public Entity Roller;
    public Entity Subject;
    public CheckResult Result;
}
