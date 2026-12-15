using System.Collections.Generic;

namespace Straylight.Framework.Gameplay.Animation.Animators;

/// <summary>
/// What an animated character plays: its character file (whose setup, skeleton, motion maps and procedural set-up it takes), or a
/// setup, skeleton and model of its own, what plays in each scope game code fills, the cross-fade when that changes, how fast it
/// plays and whether its <c>Speed</c> and <c>Direction</c> are measured from how it moves.
/// </summary>
public sealed class AnimatorDescription
{
    /// <summary>The scope an animator without a setup plays into, and the usual name of the whole body's.</summary>
    public const string FullBody = "FullBody";

    /// <summary>The parameter measured motion sets to how fast the character goes.</summary>
    public const string SpeedParameter = "Speed";

    /// <summary>The parameter measured motion sets to the degrees from straight ahead it goes.</summary>
    public const string DirectionParameter = "Direction";

    /// <summary>The character file (<c>.slcharacter</c>); empty for a character of a setup and model alone.</summary>
    public string Character = "";

    /// <summary>The setup (<c>.slanim</c>); empty takes the character file's, else plays the <see cref="FullBody"/> scope alone.</summary>
    public string Setup = "";

    /// <summary>The skeleton (<c>.slskeleton</c>); empty takes the character file's, else the setup's, else the model's rig's, else the rig itself.</summary>
    public string Skeleton = "";

    /// <summary>The model whose rig (<c>.slrig</c>) is skinned; empty takes the character file's body.</summary>
    public string Model = "";

    /// <summary>What plays in each scope no machine plays into, by the scope's name: a clip, a model's take (<c>Fox.glb#Walk</c>) or a blend space.</summary>
    public Dictionary<string, string> Plays = new Dictionary<string, string>();

    /// <summary>The motion maps (<c>.slmotions</c>) pushed over the character file's, the top first.</summary>
    public List<string> Motions = new List<string>();

    /// <summary>The seconds a scope cross-fades over when what plays in it changes.</summary>
    public float Fade = 0.2f;

    /// <summary>How many seconds of animation play per second of game time.</summary>
    public float Speed = 1;

    /// <summary>Whether <see cref="SpeedParameter"/> and <see cref="DirectionParameter"/> are measured from how the character moves; values the game sets win.</summary>
    public bool MeasureMotion = true;
}
