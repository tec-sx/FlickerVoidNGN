using Straylight.Framework;

namespace Straylight.Kits.Handling;

/// <summary>Has held things follow their holders, before the props' own system moves them.</summary>
internal sealed class HandlingSystem : GameSystem
{
    private readonly Hands _hands;

    public HandlingSystem(Hands hands)
        : base("Handling")
    {
        _hands = hands;
    }

    public override void Update(in FrameTime time)
    {
        if (time.Seconds > 0)
        {
            _hands.Update(time.Seconds);
        }
    }
}
