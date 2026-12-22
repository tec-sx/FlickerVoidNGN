using System.Numerics;

using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Managers.Graphics.Rendering.Post;

/// <summary>
/// A painter's tone by depth, measured along the view from a focus such as the protagonist, whole objects at a time by their
/// object depth: what stands nearer than the focus falls into shadow (its direct light goes) and is burned (its mid-tones sink),
/// and what lies farther loses its colour, each ramping in between its start and end distances up to its amount.
/// </summary>
public readonly struct DepthFade
{
    public readonly float NearStart;
    public readonly float NearEnd;
    public readonly float NearAmount;
    public readonly float NearBurn;
    public readonly float FarStart;
    public readonly float FarEnd;
    public readonly float FarAmount;

    public DepthFade(float nearStart, float nearEnd, float nearAmount, float nearBurn, float farStart, float farEnd, float farAmount)
    {
        NearStart = nearStart;
        NearEnd = nearEnd;
        NearAmount = nearAmount;
        NearBurn = nearBurn;
        FarStart = farStart;
        FarEnd = farEnd;
        FarAmount = farAmount;
    }

    /// <summary>Whether every one of its numbers is finite.</summary>
    public bool IsWhole
    {
        get
        {
            Vector4 near = new Vector4(NearStart, NearEnd, NearAmount, NearBurn);
            Vector3 far = new Vector3(FarStart, FarEnd, FarAmount);
            return Finite.Is(near) && Finite.Is(far);
        }
    }

    /// <summary>Whether it changes the image at all.</summary>
    public bool IsVisible
    {
        get
        {
            return NearAmount > 0 || NearBurn > 0 || FarAmount > 0;
        }
    }
}
