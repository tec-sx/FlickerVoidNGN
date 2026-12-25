using Straylight.Framework;

namespace Straylight.Extensions.Architect.Elevators;

/// <summary>Runs the lifts, before the physics step that moves their cabs and their doors.</summary>
internal sealed class ElevatorSystem : GameSystem
{
    private readonly ElevatorTable _elevators;

    public ElevatorSystem(ElevatorTable elevators)
        : base("Elevators")
    {
        _elevators = elevators;
    }

    public override void Update(in FrameTime time)
    {
        _elevators.Update(time.Seconds);
    }
}
