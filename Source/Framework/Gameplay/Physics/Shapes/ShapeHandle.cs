using Straylight.Engine.Services.Common;

namespace Straylight.Framework.Gameplay.Physics.Shapes;

/// <summary>Four bytes naming a shape of the <see cref="ShapeTable"/>.</summary>
public readonly struct ShapeHandle
{
    public static readonly ShapeHandle None;

    public readonly Handle Value;

    public ShapeHandle(Handle value)
    {
        Value = value;
    }

    public bool IsNone
    {
        get
        {
            return Value.IsNone;
        }
    }
}
