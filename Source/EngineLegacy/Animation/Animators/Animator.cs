using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Animation.Animators;

/// <summary>
/// Plays a skinned mesh as a character: its setup (the scopes things play into and the pose graph over them), the skeleton it is
/// posed on, what plays in each scope (a clip, a model's take or a blend space), the cross-fade when that changes, and how fast it
/// plays. Game code changes what plays and the character's <see cref="AnimationParameters"/>; the animation system plays it while
/// the game runs.
/// </summary>
public struct Animator
{
    /// <summary>The scope an animator without a setup plays into, and the usual name of the whole body's.</summary>
    public const string FullBody = "FullBody";

    /// <summary>The parameter <see cref="MeasureMotion"/> sets to how fast the character goes.</summary>
    public const string SpeedParameter = "Speed";

    /// <summary>The parameter <see cref="MeasureMotion"/> sets to the degrees from straight ahead it goes.</summary>
    public const string DirectionParameter = "Direction";

    public Animator()
    {
    }

    /// <summary>The setup (<c>.fvanim</c>); empty takes the character file's, else plays the <see cref="FullBody"/> scope alone.</summary>
    [ContentFile(PoseGraphFile.Extension)]
    public string Setup { get; set; } = "";

    /// <summary>
    /// The character file (<c>.fvcharacter</c>) whose limbs, look, feet, jiggle and impulses the setup's procedural nodes use, and
    /// whose setup and skeleton play where the animator names none; empty leaves those nodes doing nothing.
    /// </summary>
    [ContentFile(CharacterFile.Extension)]
    public string Character { get; set; } = "";

    /// <summary>The skeleton the character is posed on (<c>.fvskeleton</c>); empty takes the character file's, else the setup's, else the one the mesh's import settings name, else the mesh's own rig.</summary>
    [ContentFile(SkeletonFile.Extension)]
    public string Skeleton { get; set; } = "";

    /// <summary>
    /// What plays in each scope, by the scope's name: a clip (<c>Walk.fvclip</c>), a model's take (<c>Fox.glb#Walk</c>, or
    /// <c>Fox.glb</c> for its first) or a blend space (<c>Move.fvblend</c>); a scope with nothing fades to rest.
    /// </summary>
    public Dictionary<string, string> Plays { get; set; } = [];

    /// <summary>
    /// The motion maps (<c>.fvmotions</c>) the game pushed over the character file's, the top first, which the setup's machines
    /// find their motions in: a held weapon's map over the character's own.
    /// </summary>
    public List<string> Motions { get; set; } = [];

    /// <summary>The seconds a scope cross-fades over when what plays in it changes.</summary>
    public float Fade { get; set; } = 0.2f;

    /// <summary>How many seconds of animation play per second of game time.</summary>
    public float Speed { get; set; } = 1;

    /// <summary>
    /// Whether the character's <c>Speed</c> and <c>Direction</c> parameters are measured from how it moves: how fast it goes along the
    /// ground, in its own units a second (metres at a scale of one), and the degrees from straight ahead, positive to the left, as
    /// blend spaces measuring speed and direction read them. Values game code sets win.
    /// </summary>
    public bool MeasureMotion { get; set; } = true;
}
