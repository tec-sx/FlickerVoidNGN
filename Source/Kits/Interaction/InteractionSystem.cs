using Straylight.Framework;
using Straylight.Framework.Entities;

namespace Straylight.Kits.Interaction;

/// <summary>Runs the interactions once a frame in Logic, after the actions were read; the kit's events of the frame before are cleared first. The game is heard from the player's interactor.</summary>
public sealed class InteractionSystem : GameSystem
{
    private readonly Game _game;
    private readonly Interactions _interactions;
    private Entity _ears;

    public InteractionSystem(Game game, Interactions interactions)
        : base("interaction")
    {
        _game = game;
        _interactions = interactions;
    }

    public override void Update(in FrameTime time)
    {
        _interactions.Events.Clear();
        _interactions.Update(time.Seconds);
        HearFromPlayer();
    }

    private void HearFromPlayer()
    {
        Entity player = _interactions.FindPlayer();
        if (_game.Audio is null || player == _ears)
        {
            return;
        }

        float height = 0;
        int at;
        if (_interactions.Interactors.Table.TryGetRow(player, out at))
        {
            height = _interactions.Interactors.Table.Rows[at].Definition.EyeHeight;
        }

        _ears = player;
        _game.Audio.SetListener(player, height);
    }
}
