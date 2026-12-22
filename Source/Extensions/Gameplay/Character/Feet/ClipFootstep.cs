using Straylight.Framework.Gameplay.Animation.Clips;

namespace Straylight.Extensions.Gameplay.Character.Feet;

/// <summary>A time a foot of a clip stays on the ground: which foot, from and to when, in seconds.</summary>
public readonly struct ClipFootstep
{
    public readonly string Side;

    public readonly double Start;

    public readonly double End;

    public ClipFootstep(string side, double start, double end)
    {
        Side = side;
        Start = start;
        End = end;
    }
}
