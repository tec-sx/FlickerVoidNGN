using System;
using System.Numerics;

namespace Straylight.Extensions.Props.Seats;

/// <summary>
/// A seated leg in the plane it bends in, x ahead of the hip and y up, in metres: the foot flat on the ground when the leg comes
/// down to it, hanging below the knee when it does not, and the knee between the two.
/// </summary>
internal struct SeatedLeg
{
    // The share of the leg's length a foot is put within, so a long leg stays bent.
    private const float Reach = 0.96f;

    public Vector2 Foot;
    public Vector2 Knee;

    /// <summary>The leg whose hip is <paramref name="height"/> over where its ankle stands, its foot put <paramref name="further"/> ahead.</summary>
    public static SeatedLeg Find(float thigh, float calf, float height, float further)
    {
        SeatedLeg leg = default(SeatedLeg);
        float down = MathF.Min(height, calf * 0.98f);

        // The lower the seat for the leg, the further ahead the foot goes, so the knee does not rise to the chin.
        float ahead = (thigh * 0.92f) + ((calf - down) * 0.6f) + further;
        float most = Reach * (thigh + calf);
        float room = MathF.Sqrt(MathF.Max((most * most) - (down * down), 0));
        leg.Foot = new Vector2(MathF.Min(ahead, room), -down);
        float distance = leg.Foot.Length();
        float along = ((thigh * thigh) - (calf * calf) + (distance * distance)) / (2 * distance);
        float off = MathF.Sqrt(MathF.Max((thigh * thigh) - (along * along), 0));
        Vector2 way = leg.Foot / distance;
        leg.Knee = (way * along) + (new Vector2(-way.Y, way.X) * off);
        return leg;
    }
}
