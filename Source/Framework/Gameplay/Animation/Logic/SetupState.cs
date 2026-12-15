using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Logic;

/// <summary>
/// A state of a setup's machine, naming what the character does: the motion it plays, which the character's motion maps resolve
/// to a clip, blend space or variation by its tags, or a file it plays straight; the seconds it blends in over; and what its
/// transitions out do while its play is not done.
/// </summary>
public sealed class SetupState : IAnimationData
{
    /// <summary>The motion the state plays (<c>Move</c>, <c>Use.Door</c>); empty is the state's own name.</summary>
    public string Motion = "";

    /// <summary>A clip, model take or blend space played straight, with no motion map; empty plays the motion.</summary>
    public string Plays = "";

    public float BlendIn = 0.2f;

    public WhenBusy WhenBusy;

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Motion = reader.ReadString(data, "motion", Motion);
        Plays = reader.ReadString(data, "plays", Plays);
        BlendIn = reader.ReadFloat(data, "blendIn", BlendIn);
        WhenBusy = reader.ReadEnum(data, "whenBusy", WhenBusy);
    }
}
