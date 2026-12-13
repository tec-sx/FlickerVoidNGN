namespace Straylight.Engine.Managers.Graphics.Rendering;

/// <summary>What the last frame drew and culled, counted as it is drawn.</summary>
public sealed class RenderStatistics
{
    /// <summary>The scene's meshes.</summary>
    public int Meshes;

    /// <summary>The meshes the camera sees.</summary>
    public int Visible;

    /// <summary>The parts drawn into the view.</summary>
    public int Drawn;

    /// <summary>The parts drawn into shadow tiles, once per tile.</summary>
    public int ShadowDrawn;

    /// <summary>Shadow tiles drawn anew, scrolled with their view, and kept as they were.</summary>
    public int ShadowTilesDrawn;
    public int ShadowTilesScrolled;
    public int ShadowTilesKept;

    public void Reset()
    {
        Meshes = 0;
        Visible = 0;
        Drawn = 0;
        ShadowDrawn = 0;
        ShadowTilesDrawn = 0;
        ShadowTilesScrolled = 0;
        ShadowTilesKept = 0;
    }
}
