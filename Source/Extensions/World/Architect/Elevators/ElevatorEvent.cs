using Straylight.Framework.Entities;

namespace Straylight.Extensions.Architect.Elevators;

/// <summary>What happened to a lift in the last frame, in the game's list of them (<c>game.Events.Get&lt;ElevatorEvent&gt;()</c>).</summary>
public struct ElevatorEvent
{
    public ElevatorEventType Type;
    public Elevator Elevator;
    public int Stop;

    /// <summary>Who stepped in or out; none for the rest.</summary>
    public Entity Who;
}
