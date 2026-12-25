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
    public const int Decals = 9;
    public const int Instancing = 10;
    public const int WaterSimulation = 11;
    public const int Shadows = 12;
    public const int Geometry = 13;
    public const int Coverage = 14;
    public const int ScreenShadows = 15;
    public const int ShadowRays = 16;
    public const int Fog = 17;
    public const int Lighting = 18;
    public const int Sky = 19;
    public const int Water = 20;
    public const int Glass = 21;
    public const int Weather = 22;
    public const int Beams = 23;
    public const int DepthFade = 24;
    public const int Underwater = 25;
    public const int Upscale = 26;
    public const int Post = 27;
    public const int AntiAliasing = 28;
    public const int DebugView = 29;
    public const int Outlines = 30;
    public const int Transition = 31;

    public static readonly string[] Names = new string[]
    {
        "Setup", "Culling", "Lights", "Draws", "Frame data", "Skinning", "Ray tracing", "Probes", "Light culling", "Decals and coats",
        "Instancing", "Water simulation", "Shadows", "Geometry", "Coverage", "Screen shadows", "Shadow rays", "Fog", "Lighting", "Sky", "Water", "Glass",
        "Weather", "Beams", "Depth fade", "Under water", "Upscale", "Post", "Anti-aliasing", "Debug view", "Outlines", "Transition",
    };
}
