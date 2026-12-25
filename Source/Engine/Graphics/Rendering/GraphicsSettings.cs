using System;
using Straylight.Engine.Graphics.Rendering.Skinning;
using Straylight.Engine.Services.Configuration;

namespace Straylight.Engine.Graphics.Rendering;

/// <summary>
/// The renderer's switches as configuration variables (<c>r.RayTracing</c>, <c>r.AntiAliasing</c>), which settings files keep:
/// <see cref="Apply"/> copies them into a renderer's own fields, the game's view by <see cref="Apply"/> and an editor viewport by
/// <see cref="ApplyToViewport"/>, and the graphics manager follows <c>r.VSync</c> itself.
/// </summary>
public sealed class GraphicsSettings
{
    public readonly ConfigVariable LocalLights;
    public readonly ConfigVariable GpuLightClusters;
    public readonly ConfigVariable Probes;
    public readonly ConfigVariable RayTracing;
    public readonly ConfigVariable LiveProbes;

    /// <summary>A choice of <see cref="Rendering.AntiAliasing"/> for the game's view.</summary>
    public readonly ConfigVariable AntiAliasing;

    /// <summary>A choice of <see cref="Rendering.AntiAliasing"/> for an editor viewport.</summary>
    public readonly ConfigVariable ViewportAntiAliasing;

    public readonly ConfigVariable RayReconstruction;
    public readonly ConfigVariable DepthFades;
    public readonly ConfigVariable Water;
    public readonly ConfigVariable Parallax;
    public readonly ConfigVariable Decals;
    public readonly ConfigVariable Coats;
    public readonly ConfigVariable SkinWeights;
    public readonly ConfigVariable Anisotropy;

    /// <summary>Megabytes.</summary>
    public readonly ConfigVariable RayStructureBudget;
    public readonly ConfigVariable VSync;
    public readonly ConfigVariable MaxFps;

    /// <summary>The GPU to open by part of its name; read once, as the device is made.</summary>
    public readonly ConfigVariable Adapter;

    /// <summary>A choice of <see cref="Debug.DebugView"/>, never saved.</summary>
    public readonly ConfigVariable DebugView;

    private readonly ConfigVariable[] _variables;

    /// <summary>Settings at a new renderer's defaults, with v-sync as the program asks until a settings file says otherwise.</summary>
    public GraphicsSettings(bool vSync)
    {
        LocalLights = ConfigVariable.CreateBoolean("r.LocalLights", "Draws point and spot lights.", true);
        GpuLightClusters = ConfigVariable.CreateBoolean("r.GpuLightClusters", "Sorts the lights into the light clusters on the GPU each frame, else on the CPU.", true);
        Probes = ConfigVariable.CreateBoolean("r.Probes", "Lights the scene with its irradiance probes.", true);
        RayTracing = ConfigVariable.CreateBoolean("r.RayTracing", "Traces shadows, ambient occlusion and live probes where the GPU has ray queries.", true);
        LiveProbes = ConfigVariable.CreateBoolean("r.LiveProbes", "Updates the irradiance probes with traced rays every frame (with ray tracing).", true);
        AntiAliasing = ConfigVariable.CreateChoice("r.AntiAliasing", "How the game's edges are smoothed: Off, Cmaa2 or Msaa4x (any GPU), Dlaa or DlssQuality (DLSS; drawn with Cmaa2 where the GPU has none).", Rendering.AntiAliasing.DlssQuality);
        ViewportAntiAliasing = ConfigVariable.CreateChoice("r.ViewportAntiAliasing", "How an editor viewport's edges are smoothed: Off, Cmaa2, Msaa4x, Dlaa or DlssQuality.", Rendering.AntiAliasing.Cmaa2);
        RayReconstruction = ConfigVariable.CreateBoolean("r.RayReconstruction", "Denoises traced shadows and occlusion with DLSS Ray Reconstruction while DLSS upscales.", true);
        DepthFades = ConfigVariable.CreateBoolean("r.DepthFades", "Draws the main camera's depth fade.", true);
        Water = ConfigVariable.CreateBoolean("r.Water", "Draws the scene's water.", true);
        Parallax = ConfigVariable.CreateBoolean("r.Parallax", "Shows the reliefs of materials with parallax as depth, with shadows of their own.", true);
        Decals = ConfigVariable.CreateBoolean("r.Decals", "Draws the scene's decals: posters, puddles, moss and marks laid on what stands in their boxes.", true);
        Coats = ConfigVariable.CreateBoolean("r.Coats", "Draws the layers painted on things: moss, soot, worn plaster and the brick under it.", true);
        SkinWeights = ConfigVariable.CreateInteger("r.SkinWeights", "The most joints that move a skinned vertex, 1 to 8, the strongest kept; fewer cost less.", SkinningPass.MostWeights, 1, SkinningPass.MostWeights);
        Anisotropy = ConfigVariable.CreateInteger("r.Anisotropy", "The most texels a material's textures are blended from along the view's slant, 1 to 16; 1 filters plainly.", 8, 1, Renderer.MostAnisotropy);
        RayStructureBudget = ConfigVariable.CreateInteger("r.RayStructureBudget", "The megabytes of ray tracing structures kept for meshes no frame traces now; past it the longest unused are released.", 256, 0, 4096);
        VSync = ConfigVariable.CreateBoolean("r.VSync", "Waits for the display's refresh before showing each frame of the window, capping the frame rate at it.", vSync);
        MaxFps = ConfigVariable.CreateInteger("r.MaxFps", "The most frames begun a second; 0 for no limit.", 0, 0, 1000);
        Adapter = ConfigVariable.CreateText("r.Adapter", "Part of the name of the GPU to open at the next start, such as RTX; empty takes the best there is.", "");
        DebugView = ConfigVariable.CreateChoice("r.DebugView", "Shows a G-buffer target or the depth in place of the lit frame.", Debug.DebugView.Lit, false);
        _variables = new ConfigVariable[]
        {
            LocalLights, GpuLightClusters, Probes, RayTracing, LiveProbes, AntiAliasing, ViewportAntiAliasing, RayReconstruction, DepthFades, Water, Parallax,
            Decals, Coats, SkinWeights, Anisotropy, RayStructureBudget, VSync, MaxFps, DebugView,
        };
        for (int index = 0; index < _variables.Length; index++)
        {
            _variables[index].Changed += OnChanged;
        }
    }

    /// <summary>Raised when any of the variables is set.</summary>
    public event Action? Changed;

    public ReadOnlySpan<ConfigVariable> Variables
    {
        get { return _variables; }
    }

    public void Register(ConfigurationManager configuration)
    {
        for (int index = 0; index < _variables.Length; index++)
        {
            configuration.Add(_variables[index]);
        }

        configuration.Add(Adapter);
        AddOldNames(configuration, "r.Upscaling", AntiAliasing);
        AddOldNames(configuration, "r.ViewportUpscaling", ViewportAntiAliasing);
    }

    /// <summary>Sets the game's renderer as the variables say.</summary>
    public void Apply(Renderer renderer)
    {
        renderer.LocalLights = LocalLights.Boolean;
        renderer.GpuLightClusters = GpuLightClusters.Boolean;
        renderer.Probes = Probes.Boolean;
        renderer.RayTracing = RayTracing.Boolean;
        renderer.LiveProbes = LiveProbes.Boolean;
        renderer.AntiAliasing = (Rendering.AntiAliasing)AntiAliasing.Integer;
        renderer.RayReconstruction = RayReconstruction.Boolean;
        renderer.DepthFades = DepthFades.Boolean;
        renderer.Water = Water.Boolean;
        renderer.Parallax = Parallax.Boolean;
        renderer.Decals = Decals.Boolean;
        renderer.Coats = Coats.Boolean;
        renderer.MaxSkinWeights = SkinWeights.Integer;
        renderer.Anisotropy = Anisotropy.Integer;
        renderer.RayStructureBudget = RayStructureBudget.Integer;
        renderer.DebugView = (Debug.DebugView)DebugView.Integer;
    }

    /// <summary>Sets an editor viewport's renderer as the variables say, with the viewport's upscaling.</summary>
    public void ApplyToViewport(Renderer renderer)
    {
        Apply(renderer);
        renderer.AntiAliasing = (Rendering.AntiAliasing)ViewportAntiAliasing.Integer;
    }

    /// <summary>The three values the variable had as upscaling, before it became anti-aliasing.</summary>
    private static void AddOldNames(ConfigurationManager configuration, string oldName, ConfigVariable variable)
    {
        configuration.AddOldName(oldName, "Off", variable, "Off");
        configuration.AddOldName(oldName, "Quality", variable, "DlssQuality");
        configuration.AddOldName(oldName, "Dlaa", variable, "Dlaa");
    }

    private void OnChanged(ConfigVariable variable)
    {
        if (Changed != null)
        {
            Changed();
        }
    }
}
