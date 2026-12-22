using System.Numerics;

using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Managers.Graphics.Rendering.Post;

/// <summary>
/// What lies over a view's picture between two shots, under its interface: the picture held by <see cref="Renderer.HoldPicture"/>
/// dissolving away, and a colour faded over both. Nothing is drawn while both amounts are 0.
/// </summary>
public struct ScreenTransition
{
    /// <summary>The colour faded to, in display values.</summary>
    public Vector3 FadeColor;

    /// <summary>How far the picture is faded to the colour, from 0 to 1.</summary>
    public float Fade;

    /// <summary>How much of the picture held still lies over the one drawn, from 0 to 1.</summary>
    public float Dissolve;

    /// <summary>Whether every one of its numbers is finite.</summary>
    public readonly bool IsWhole
    {
        get
        {
            Vector2 amounts = new Vector2(Fade, Dissolve);
            return Finite.Is(FadeColor) && Finite.Is(amounts);
        }
    }

    public static ScreenTransition FadeTo(Vector3 color, float amount)
    {
        ScreenTransition transition = new ScreenTransition();
        transition.FadeColor = color;
        transition.Fade = amount;
        return transition;
    }

    public static ScreenTransition DissolveFrom(float amount)
    {
        ScreenTransition transition = new ScreenTransition();
        transition.Dissolve = amount;
        return transition;
    }
}
