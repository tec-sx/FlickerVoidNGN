namespace FlickerVoid.EngineLegacy.Rendering.Pipeline;

/// <summary>
/// How many mesh parts the last frame drew, and skipped as wholly outside, in its view and summed over its shadow views, how many
/// instance batches and copies, how many posed meshes were skinned, held and drawn as instanced skins and at which levels of
/// detail, and the size it was drawn at for the output's.
/// </summary>
public sealed class RenderStatistics
{
    private readonly int[] _posedLevels = new int[4];

    public int Drawn { get; internal set; }

    public int Culled { get; internal set; }

    public int ShadowDrawn { get; internal set; }

    public int ShadowCulled { get; internal set; }

    /// <summary>Shadow atlas tiles drawn anew this frame, and kept from the frame before as nothing in them changed.</summary>
    public int ShadowTilesDrawn { get; internal set; }

    public int ShadowTilesKept { get; internal set; }

    /// <summary>Shadow atlas tiles whose view moved by whole texels, so they kept what they drew, moved it and drew only the new strip.</summary>
    public int ShadowTilesScrolled { get; internal set; }

    /// <summary>Instance batches drawn in the view, and skipped as wholly outside it.</summary>
    public int BatchesDrawn { get; internal set; }

    public int BatchesCulled { get; internal set; }

    /// <summary>The copies of the batches in view, which the GPU then culls one by one.</summary>
    public int CopiesSubmitted { get; internal set; }

    /// <summary>
    /// The copies the GPU kept after culling them one by one, read back from the last frame drawn in this frame's slot, so
    /// <see cref="SceneRenderer.MaxFramesInFlight"/> frames late.
    /// </summary>
    public int CopiesDrawn { get; internal set; }

    /// <summary>Posed meshes the skinning compute work posed anew this frame; a held pose is not posed again.</summary>
    public int Skinned { get; internal set; }

    /// <summary>Posed meshes drawn from posed vertex buffers of their own, posed anew this frame (<see cref="Skinned"/>) or held.</summary>
    public int Posed { get; internal set; }

    /// <summary>Posed meshes drawn as instanced skins, posed by the vertex shaders as they are drawn, seen or not.</summary>
    public int InstancedSkins { get; internal set; }

    /// <summary>Posed meshes of both kinds by the level of detail they drew at, the last counting every level from it on.</summary>
    public IReadOnlyList<int> PosedLevels => _posedLevels;

    /// <summary>The width the scene was drawn at: the output's, or an upscaler's smaller one.</summary>
    public int RenderWidth { get; internal set; }

    public int RenderHeight { get; internal set; }

    public int OutputWidth { get; internal set; }

    public int OutputHeight { get; internal set; }

    /// <summary>Whether an upscaler filled the output in from the scene.</summary>
    public bool Upscaled { get; internal set; }

    /// <summary>Whether the upscaler also denoised the scene's ray traced light, with DLSS Ray Reconstruction.</summary>
    public bool Denoised { get; internal set; }

    internal void Reset()
    {
        Drawn = 0;
        Culled = 0;
        ShadowDrawn = 0;
        ShadowCulled = 0;
        ShadowTilesDrawn = 0;
        ShadowTilesKept = 0;
        ShadowTilesScrolled = 0;
        BatchesDrawn = 0;
        BatchesCulled = 0;
        CopiesSubmitted = 0;
        Skinned = 0;
        Posed = 0;
        InstancedSkins = 0;
        Array.Clear(_posedLevels);
    }

    /// <summary>Counts a posed mesh drawn at the level of detail.</summary>
    internal void CountPosedLevel(int level)
    {
        int last = _posedLevels.Length - 1;
        _posedLevels[Math.Min(level, last)]++;
    }
}
