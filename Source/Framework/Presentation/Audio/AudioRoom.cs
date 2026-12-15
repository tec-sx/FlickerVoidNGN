using Straylight.Framework.Rules;

namespace Straylight.Framework.Presentation.Audio;

/// <summary>How a room rings and what it does to the mix while the ears are in it: the reverb's wet mix, size and damping (0 to 1) and the mix state it holds.</summary>
public struct AudioRoom
{
    public float Wet;
    public float Size;
    public float Damping;

    /// <summary>The mix state held while the ears are in it; <see cref="MixStates.Indoors"/> unless the room names another.</summary>
    public Tag Mix;

    public AudioRoom(float wet, float size, float damping, Tag mix)
    {
        Wet = wet;
        Size = size;
        Damping = damping;
        Mix = mix;
    }
}
