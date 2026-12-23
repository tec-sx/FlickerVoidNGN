using Straylight.Framework;

namespace Straylight.Extensions.Acts;

/// <summary>Brings the acts on once a frame, after everybody walked and before anybody is posed.</summary>
internal sealed class ActSystem : GameSystem
{
    private readonly ActTable _acts;

    public ActSystem(ActTable acts)
        : base("Acts")
    {
        _acts = acts;
    }

    public override void Update(in FrameTime time)
    {
        _acts.Update(time.Seconds);
    }
}
