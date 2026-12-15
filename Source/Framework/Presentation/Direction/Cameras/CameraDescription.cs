using System.Numerics;
using Straylight.Engine.Managers.Graphics.Cameras;

namespace Straylight.Framework.Presentation.Direction.Cameras;

/// <summary>
/// A camera as it is made: how it sees, the lens that finishes its picture, how it shakes and punches when asked, and a box it never
/// leaves. <see cref="Of"/> gives the defaults scene files leave out.
/// </summary>
public struct CameraDescription
{
    public CameraProjection Projection;

    /// <summary>The <c>.sllens</c> file finishing its picture while it is shown; empty for none.</summary>
    public string Lens;

    /// <summary>Metres it moves, across and up, at a full shake.</summary>
    public float ShakePosition;

    /// <summary>Degrees it turns about each axis at a full shake.</summary>
    public float ShakeRotation;

    /// <summary>Shakes a second, roughly.</summary>
    public float ShakeFrequency;

    /// <summary>How a shake dies away over its seconds: 1 evenly, more at first quickly and then lingering.</summary>
    public float ShakeFalloff;

    /// <summary>The strength from 0 to 1 it always shakes with, as a camera held in the hand.</summary>
    public float ShakeConstant;

    /// <summary>How much nearer a punch brings the picture: 0.12 shows it 12% larger at the punch's top.</summary>
    public float PunchAmount;

    /// <summary>Seconds a punch takes to come in.</summary>
    public float PunchAttack;

    /// <summary>Seconds a punch takes to go back.</summary>
    public float PunchRelease;

    public bool HasLimits;
    public Vector3 LimitMin;
    public Vector3 LimitMax;

    /// <summary>The camera a scene's <c>"camera": { }</c> makes: perspective, 50 degrees, from 0.1 to 200 metres.</summary>
    public static CameraDescription CreateDefault()
    {
        CameraProjection projection = CameraProjection.Perspective(50, 0.1f, 200);
        return Of(in projection);
    }

    public static CameraDescription Of(in CameraProjection projection)
    {
        CameraDescription description = new CameraDescription();
        description.Projection = projection;
        description.Lens = "";
        description.ShakePosition = 0.08f;
        description.ShakeRotation = 0.6f;
        description.ShakeFrequency = 9;
        description.ShakeFalloff = 2;
        description.PunchAmount = 0.12f;
        description.PunchAttack = 0.06f;
        description.PunchRelease = 0.35f;
        description.LimitMin = new Vector3(float.MinValue);
        description.LimitMax = new Vector3(float.MaxValue);
        return description;
    }
}
