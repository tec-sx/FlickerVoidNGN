using FlickerVoid.EngineLegacy.Animation.Skeletons;

namespace FlickerVoid.EditorLegacy.Assets.Characters.Prototypes;

/// <summary>
/// One generated take: its name, whether it loops, its frames (every joint in its parent's space, the last a loop's first again)
/// and the speed over the ground it is made for, played in place.
/// </summary>
public sealed record PrototypeTake(string Name, bool Loop, float FrameRate, IReadOnlyList<JointTransform[]> Frames, float Speed)
{
    public float Duration => (Frames.Count - 1) / FrameRate;
}
