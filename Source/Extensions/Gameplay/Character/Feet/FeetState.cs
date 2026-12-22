using System.Numerics;

namespace Straylight.Extensions.Gameplay.Character.Feet;

/// <summary>
/// What one animator keeps of its feet, in its skeleton's space: the ground found under each foot this frame, and where each foot
/// was when its last pose was worked out, for the rays of the next frame. Feet go <see cref="Left"/> and <see cref="Right"/>, then
/// a four-legged character's forefeet.
/// </summary>
public sealed class FeetState
{
    public const int Left = 0;

    public const int Right = 1;

    /// <summary>A four-legged character's left foreleg's foot.</summary>
    public const int FrontLeft = 2;

    public const int FrontRight = 3;

    /// <summary>The most feet a character stands on.</summary>
    public const int MostFeet = 4;

    public readonly GroundHit[] Ground = new GroundHit[MostFeet];

    public readonly Vector3[] Feet = new Vector3[MostFeet];

    /// <summary>Whether <see cref="Feet"/> holds feet worked out by a feet node.</summary>
    public bool HasFeet;

    /// <summary>Whether the feet are off this frame: farther than their distance from the viewpoint, and not kept.</summary>
    public bool Off;
}
