namespace Straylight.Engine.Graphics.Rendering;

/// <summary>What the last frame drew and culled, counted as it is drawn.</summary>
public sealed class RenderStatistics
{
    /// <summary>The scene's meshes.</summary>
    public int Meshes;

    /// <summary>The meshes the camera sees.</summary>
    public int Visible;

    /// <summary>The parts drawn into the view, and those of them with more to them than a flat painting, by the costlier shader.</summary>
    public int Drawn;
    public int LaidDraws;

    /// <summary>The scene's decals, and those handed to the GPU: the ones in view while any of them lies on something there.</summary>
    public int Decals;
    public int DecalsDrawn;

    /// <summary>The scene's coats, and those with paint on something in view.</summary>
    public int Coats;
    public int CoatsDrawn;

    /// <summary>The meshes drawn in a pose, and those of them skinned this frame, as their pose changed.</summary>
    public int Posed;
    public int Skinned;

    /// <summary>The meshes whose skinned parts were drawn as instanced skins, posed as they are drawn.</summary>
    public int InstancedSkins;

    /// <summary>The parts drawn into shadow tiles, once per tile.</summary>
    public int ShadowDrawn;

    /// <summary>The draw calls the single meshes among those parts took: one a pass, shadow view and pipeline for each buffer they lie in.</summary>
    public int MeshCalls;

    /// <summary>Shadow tiles drawn anew, scrolled with their view, and kept as they were.</summary>
    public int ShadowTilesDrawn;
    public int ShadowTilesScrolled;
    public int ShadowTilesKept;

    /// <summary>
    /// While rays are traced: the mesh parts' ray structures built anew this frame, those that wait for a later one, and those no
    /// draw used that are kept for the mesh's return, with their bytes.
    /// </summary>
    public int RayStructuresBuilt;
    public int RayStructuresWaiting;
    public int RayStructuresUnused;
    public long RayStructureBytesUnused;

    /// <summary>Instance batches the camera sees, and those it doesn't.</summary>
    public int BatchesDrawn;
    public int BatchesCulled;

    /// <summary>The copies of the batches the camera sees, before the GPU culls them one by one.</summary>
    public int CopiesSubmitted;

    /// <summary>The copies the GPU kept, read back a few frames late, as the frame's slot comes round again.</summary>
    public int CopiesDrawn;

    /// <summary>The size the scene was drawn at, and the output's; they differ while an upscaler fills the output.</summary>
    public int RenderWidth;
    public int RenderHeight;
    public int OutputWidth;
    public int OutputHeight;

    /// <summary>Whether DLSS filled the output, and whether it also denoised the traced rays.</summary>
    public bool Upscaled;
    public bool Denoised;

    /// <summary>Whether CMAA2 smoothed the graded picture's edges.</summary>
    public bool EdgesSmoothed;

    /// <summary>Whether the edges were mixed by depth at four samples a pixel (MSAA 4x) before CMAA2 smoothed the rest.</summary>
    public bool Covered;

    public void Reset()
    {
        Meshes = 0;
        Visible = 0;
        Drawn = 0;
        LaidDraws = 0;
        Decals = 0;
        DecalsDrawn = 0;
        Coats = 0;
        CoatsDrawn = 0;
        Posed = 0;
        Skinned = 0;
        InstancedSkins = 0;
        ShadowDrawn = 0;
        MeshCalls = 0;
        ShadowTilesDrawn = 0;
        ShadowTilesScrolled = 0;
        ShadowTilesKept = 0;
        BatchesDrawn = 0;
        BatchesCulled = 0;
        CopiesSubmitted = 0;
        RayStructuresBuilt = 0;
        RayStructuresWaiting = 0;
        RayStructuresUnused = 0;
        RayStructureBytesUnused = 0;
    }
}
