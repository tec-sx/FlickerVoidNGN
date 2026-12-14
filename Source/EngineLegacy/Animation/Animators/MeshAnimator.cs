using System.Text.Json.Serialization;

using FlickerVoid.EngineLegacy.Animation.Clips;

namespace FlickerVoid.EngineLegacy.Animation.Animators;

/// <summary>
/// Plays one of a skinned mesh's own takes on the mesh's own rig, the simplest use of animation, with no setup: looping or held
/// at its end as the take was built, at a speed; the animation system advances its time while the game runs.
/// </summary>
public struct MeshAnimator
{
    public MeshAnimator()
    {
    }

    /// <summary>The take's name in the model; null plays the first one.</summary>
    public string? Animation { get; set; }

    /// <summary>A clip in memory played in place of the named take, such as the editor's compare plays compressed with a preset; never saved.</summary>
    [JsonIgnore]
    public Clip? Clip { get; set; }

    /// <summary>How far into the take the mesh is, in seconds.</summary>
    public float Time { get; set; }

    /// <summary>How many seconds of animation play per second of game time.</summary>
    public float Speed { get; set; } = 1;
}
