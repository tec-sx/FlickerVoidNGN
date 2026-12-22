using System.Numerics;

namespace Straylight.Framework.Presentation.Graphics.Volumes;

/// <summary>An indoor volume: an unturned box around its entity, the light inside it and how much of the world outside it mutes.</summary>
public struct IndoorDescription
{
    /// <summary>Width, height and length of the box, centred on the entity.</summary>
    public Vector3 Size;

    /// <summary>The share of the mood's ambient light that reaches inside.</summary>
    public float Ambient;

    /// <summary>How much the world outside the box fades while the camera looks into it, from 0 to 1.</summary>
    public float OutsideMuted;

    public IndoorDescription(Vector3 size, float ambient, float outsideMuted)
    {
        Size = size;
        Ambient = ambient;
        OutsideMuted = outsideMuted;
    }
}
