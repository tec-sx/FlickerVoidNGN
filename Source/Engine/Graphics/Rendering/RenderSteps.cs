namespace Straylight.Engine.Graphics.Rendering;

/// <summary>The renderer's own steps by their rows in its profile, the CPU's first and then the passes in the order they record.</summary>
internal static class RenderSteps
{
    public const int Setup = 0;
    public const int Culling = 1;
    public const int Lights = 2;
    public const int Draws = 3;
    public const int FrameData = 4;
    public const int Skinning = 5;
    public const int RayTracing = 6;
    public const int Probes = 7;
    public const int LightCulling = 8;
    public const int Instancing = 9;
    public const int Shadows = 10;
    public const int Geometry = 11;
    public const int ScreenShadows = 12;
    public const int ShadowRays = 13;
    public const int Fog = 14;
    public const int Lighting = 15;
    public const int Sky = 16;
    public const int Water = 17;
    public const int Glass = 18;
    public const int Weather = 19;
    public const int Beams = 20;
    public const int DepthFade = 21;
    public const int Upscale = 22;
    public const int Post = 23;
    public const int DebugView = 24;
    public const int Outlines = 25;
    public const int Transition = 26;

    public static readonly string[] Names = new string[]
    {
        "Setup", "Culling", "Lights", "Draws", "Frame data", "Skinning", "Ray tracing", "Probes", "Light culling", "Instancing", "Shadows",
        "Geometry", "Screen shadows", "Shadow rays", "Fog", "Lighting", "Sky", "Water", "Glass", "Weather", "Beams", "Depth fade", "Upscale", "Post",
        "Debug view", "Outlines", "Transition",
    };
}
