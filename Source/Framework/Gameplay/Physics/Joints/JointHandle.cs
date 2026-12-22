using Straylight.Engine.Services.Common;

namespace Straylight.Framework.Gameplay.Physics.Joints;

/// <summary>Four bytes naming a joint of the <see cref="JointTable"/>.</summary>
public readonly struct JointHandle
{
    public static readonly JointHandle None;

    public readonly Handle Value;

    public JointHandle(Handle value)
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
