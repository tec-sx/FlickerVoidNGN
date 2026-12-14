// The haze, the cheap air beyond the view's focus: height fog in closed form, no marching. What lies behind the focus plane by
// more than the haze's start melts toward the haze's colour by 1 - exp(-density x the depth into the haze x the thinning with
// height), up to its most. The focus counts as no nearer than the camera, so the haze never starts nearer the camera than its
// start (an editor camera turning away from the fox otherwise drew it in from the corner), and the haze sets in softly: its
// density grows from nothing at the start to its whole over the start's own length again (at least Onset units). The colour is meant for the screen and is turned back through the mood's grade by the passes
// that lay it. The sky takes the same haze toward its horizon.

#pragma once

#include "Frame.hlsl"

// The sine of the height over the horizon at which the sky is clear of the haze.
static const float SkyHazeHeight = 0.25;
// The shortest stretch over which the haze sets in.
static const float Onset = 1;

// The depth into the haze of a point that far past the haze's start, when its density grows evenly from nothing to its whole
// over the given stretch and stays whole after it.
float HazeDepth(float beyond, float onset)
{
    if (beyond < onset)
    {
        return beyond * beyond / (2 * onset);
    }

    return beyond - onset / 2;
}

// How much of a surface's light the haze replaces at a world position: its depth along the view, less the focus and the haze's
// start, thickened by the density and thinned by the position's height above the haze's.
float HazeAmount(FrameData frame, float3 world)
{
    if (frame.HazeDensity <= 0)
    {
        return 0;
    }

    float focus = max(frame.FocusDepth, 0);
    float beyond = max(dot(float4(world, 1), frame.DepthAxis) - focus - frame.HazeStart, 0);
    float depth = HazeDepth(beyond, max(frame.HazeStart, Onset));
    float above = max(world.y - frame.HazeHeight, 0);
    float thickness = frame.HazeDensity * depth * exp(-above * frame.HazeHeightFalloff);
    return frame.HazeMax * (1 - exp(-thickness));
}

// How much of the sky the haze replaces at a height over the horizon (the view ray's y): all of its most at and below the
// horizon, none from SkyHazeHeight up.
float SkyHazeAmount(FrameData frame, float elevation)
{
    if (frame.HazeDensity <= 0)
    {
        return 0;
    }

    return frame.HazeMax * (1 - smoothstep(0, SkyHazeHeight, elevation));
}
