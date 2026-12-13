using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Animation.Logic;

/// <summary>
/// One way a character does a motion: what it plays (a clip, model take or blend space) and the tags it is for; the entry whose
/// tags the character holds and that holds the most of them plays.
/// </summary>
public sealed class MotionEntry
{
    public string Name { get; set; } = "";

    public List<Tag> Tags { get; set; } = [];

    public string Plays { get; set; } = "";

    /// <summary>A timeline of the character's setup played in place of <see cref="Plays"/>, by name (<c>Use.Door</c>), Mannequin's fragment.</summary>
    public string Timeline { get; set; } = "";

    /// <summary>The seconds it blends in over when a change of tags picks it while its state plays; none takes the state's.</summary>
    public float? BlendIn { get; set; }
}
