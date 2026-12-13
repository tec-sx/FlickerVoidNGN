namespace FlickerVoid.EngineLegacy.Animation.Logic;

/// <summary>
/// A state of a setup's machine, naming what the character does: the motion it plays, which the character's motion maps resolve
/// to a clip, blend space or variation by its tags, or a file it plays straight; the seconds it blends in over; and what its
/// transitions out do while its play is not done.
/// </summary>
public sealed class SetupState
{
    /// <summary>The motion the state plays (<c>Move</c>, <c>Use.Door</c>); empty is the state's own name.</summary>
    public string Motion { get; set; } = "";

    /// <summary>A clip, model take or blend space played straight, with no motion map; empty plays the motion.</summary>
    public string Plays { get; set; } = "";

    public float BlendIn { get; set; } = 0.2f;

    public WhenBusy WhenBusy { get; set; }

    /// <summary>Where the setup editor draws the state on its machine's canvas.</summary>
    public float X { get; set; }

    public float Y { get; set; }
}
