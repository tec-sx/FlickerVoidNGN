using Straylight.Framework;

namespace Straylight.Kits.Handling;

/// <summary>Has held things follow their holders, before the props' own system moves them, and shows the player where one would go.</summary>
internal sealed class HandlingSystem : GameSystem
{
    private readonly Game _game;
    private readonly Hands _hands;
    private readonly ThrowArc? _arc;

    public HandlingSystem(Game game, Hands hands, ThrowArc? arc)
        : base("Handling")
    {
        _game = game;
        _hands = hands;
        _arc = arc;
    }

    public override void Update(in FrameTime time)
    {
        if (time.Seconds > 0)
        {
            _hands.Update(time.Seconds);
        }

        if (_arc is not null)
        {
            _arc.Show(_game.Player);
        }
    }
}
