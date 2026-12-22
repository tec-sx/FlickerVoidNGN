using System;

namespace Straylight.Framework.Gameplay.Navigation;

/// <summary>Turns between the degrees scene files write and the radians the navigation tables keep.</summary>
internal static class NavigationScenes
{
    public static float ToDegrees(float radians)
    {
        return radians * (180 / MathF.PI);
    }

    public static float ToRadians(float degrees)
    {
        return degrees * (MathF.PI / 180);
    }
}
