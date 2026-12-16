using Straylight.Framework;

namespace Straylight.Kits.Interaction;

/// <summary>Runs the interactions once a frame in Logic, after the actions were read; the kit's events of the frame before are cleared first.</summary>
public sealed class InteractionSystem : GameSystem
{
    private readonly Interactions _interactions;

    public InteractionSystem(Interactions interactions)
        : base("interaction")
    {
        _interactions = interactions;
    }

    public override void Update(in FrameTime time)
    {
        _interactions.Events.Clear();
        _interactions.Update(time.Seconds);
    }
}
