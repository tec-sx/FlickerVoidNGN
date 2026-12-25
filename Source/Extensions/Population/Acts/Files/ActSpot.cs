namespace Straylight.Extensions.Acts.Files;

/// <summary>
/// Where an act takes place: on somebody who stays where they are, at a place of a thing, or between the first two roles; its forward
/// way is from the first role to the second.
/// </summary>
public sealed class ActSpot
{
    /// <summary>The role that stays put or the thing it takes place at, -1 for between the first two roles.</summary>
    public int At = -1;

    /// <summary>The place of the thing, empty for where it stands.</summary>
    public string Place = string.Empty;

    /// <summary>Whether it may be turned by quarters about the thing where there is no room as the thing stands, for one that is as wide as it is deep.</summary>
    public bool Turns;

    /// <summary>By how many degrees it may turn so that the first two roles are seen from the side.</summary>
    public float TurnToPicture;

    /// <summary>The role whose steps it follows while the act lasts, -1 for none.</summary>
    public int Follows = -1;
}
