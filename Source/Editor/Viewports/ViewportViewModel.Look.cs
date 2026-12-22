using System.Numerics;
using Straylight.Engine.Managers.Graphics.Rendering.Lights;

using Straylight.Editor.Core.Viewports;

namespace Straylight.Editor.Viewports;

public sealed partial class ViewportViewModel
{
    private readonly LightingMood _workshop = GetWorkshopMood();

    /// <summary>The mood the viewport draws in place of the game's: the workshop's while a creation is made or in Greybox shading; null draws the game's own.</summary>
    public LightingMood? GetDrawnMood()
    {
        if (IsCreating || Shading == ViewportShading.Greybox)
        {
            return _workshop;
        }

        return null;
    }

    /// <summary>The look of a creator (owner, 2026-11-27): a dark room, no sky, sun, moon, stars, fog or canvas, lit by the work light and a little ambient.</summary>
    public static LightingMood GetWorkshopMood()
    {
        Vector3 dark = new Vector3(0.012f, 0.011f, 0.01f);
        LightingMood mood = new LightingMood();
        mood.Ambient = 0.55f;
        mood.SunIntensity = 0;
        mood.MoonIntensity = 0;
        mood.SunDiscIntensity = 0;
        mood.MoonDiscIntensity = 0;
        mood.SunGlow = 0;
        mood.MoonCorona = 0;
        mood.StarIntensity = 0;
        mood.SkyZenith = dark;
        mood.SkyHorizon = dark;
        mood.SkyGround = dark;
        mood.SkyBandColor = dark;
        mood.SkyMaskStrength = 0;
        return mood;
    }
}
