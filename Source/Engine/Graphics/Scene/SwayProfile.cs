namespace Straylight.Engine.Graphics.Scene;

/// <summary>
/// How an instance batch's copies move in the wind, give way to what touches them and fade while they hide the view's focus, the same
/// for every copy; lengths are metres at a copy's scale of 1. How far each vertex goes along is in the mesh's own stream
/// (<see cref="Meshes.VertexSway"/>), and only a master that sways reads either.
/// </summary>
public struct SwayProfile
{
    /// <summary>The share of <see cref="Height"/> the top leans in a wind of 30 metres a second.</summary>
    public float Bend;

    /// <summary>How far a vertex of the whole weight moves in a storm.</summary>
    public float Branch;

    /// <summary>How far a card's corners flutter.</summary>
    public float Flutter;

    /// <summary>How much it gives way to touches, from 0 to 1.</summary>
    public float Touch;

    /// <summary>How high the mesh stands; 0 for a batch that does not sway.</summary>
    public float Height;

    /// <summary>How far the mesh reaches from its middle.</summary>
    public float Radius;

    /// <summary>The share of its pixels drawn while a copy stands between the camera and the focus; 1 never fades.</summary>
    public float FadeTo;

    /// <summary>How far a card turns to face the camera, from 0 to 1.</summary>
    public float Facing;

    /// <summary>A batch that stands still, as every batch does until it is given a profile.</summary>
    public static SwayProfile Still
    {
        get
        {
            SwayProfile still = new SwayProfile();
            still.FadeTo = 1;
            return still;
        }
    }
}
