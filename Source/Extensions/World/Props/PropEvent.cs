using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Props;

/// <summary>What happened to a prop in the last frame, in the game's list of them (<c>game.Events.Get&lt;PropEvent&gt;()</c>).</summary>
public struct PropEvent
{
    public PropEventType Type;
    public Entity Prop;

    /// <summary>Who did it; none when the world did.</summary>
    public Entity Who;

    /// <summary>The part by its number in the file, -1 when it is about none.</summary>
    public int Part;
    public Vector3 Point;

    /// <summary>How fast it met what broke it or what it landed on, in metres a second.</summary>
    public float Speed;
}
