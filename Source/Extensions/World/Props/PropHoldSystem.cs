using Straylight.Framework;

namespace Straylight.Extensions.Props;

/// <summary>Before the bodies move: brings held props to where their holders want them.</summary>
internal sealed class PropHoldSystem : GameSystem
{
    private readonly PropTable _props;

    public PropHoldSystem(PropTable props)
        : base("Prop holds")
    {
        _props = props;
    }

    public override void Update(in FrameTime time)
    {
        if (time.Seconds > 0)
        {
            _props.Holds.Update(time.Seconds);
        }
    }
}
