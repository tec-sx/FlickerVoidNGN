namespace FlickerVoid.Engine.Animation.Timelines;

/// <summary>
/// Where a timeline's player stands before it plays: in front of a place, at the distance the limb it reaches with reaches it, or
/// at a distance given for a player without one.
/// </summary>
public sealed class TimelineStance
{
    /// <summary>The place it stands before, as <c>Door · Reach</c>.</summary>
    public TimelinePlace At { get; set; } = new();

    /// <summary>The limb that reaches the place, in the character file (<c>Foreleg.Right</c>); empty for none.</summary>
    public string Limb { get; set; } = "";

    /// <summary>Metres to stand from the place without a limb; zero takes the caller's.</summary>
    public float Distance { get; set; }
}
