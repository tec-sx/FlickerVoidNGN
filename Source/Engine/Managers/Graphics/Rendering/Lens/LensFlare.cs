using System.Numerics;

namespace Straylight.Engine.Managers.Graphics.Rendering.Lens;

/// <summary>
/// The glass of a lens flare, after Froyok's: the ghosts it copies bright lights into, how far their colours split, how they fade
/// at the screen's edge, the halo's ring and the glare's star; the mood says how strong it is and what is bright enough.
/// Framework fills it from the lens's flare file.
/// </summary>
public sealed class LensFlare
{
    /// <summary>The most ghosts a flare draws.</summary>
    public const int MaxGhosts = 8;

    /// <summary>Each ghost's scale about the middle (negative mirrors it through the middle, as a lens's ghosts do) and the colour it multiplies the copied light by.</summary>
    public readonly float[] GhostScales = new float[MaxGhosts];
    public readonly Vector3[] GhostColors = new Vector3[MaxGhosts];

    /// <summary>How many of the ghosts it draws, at most <see cref="MaxGhosts"/>.</summary>
    public int GhostCount;

    /// <summary>How far, in screen widths, red and blue part from green away from the middle.</summary>
    public float ChromaShift = 0.004f;

    /// <summary>How much of the screen, from each edge in, a ghost fades over as it leaves the image.</summary>
    public float EdgeFade = 0.1f;

    /// <summary>How far from the middle, in screen heights, the halo's ring lies, and how wide it is.</summary>
    public float HaloRadius = 0.45f;
    public float HaloWidth = 0.05f;

    /// <summary>How strongly the halo shows; 0 draws none.</summary>
    public float HaloIntensity = 0.1f;

    /// <summary>How far, in screen heights, the halo's red and blue rings part from its green one.</summary>
    public float HaloChroma = 0.01f;

    /// <summary>The flare's colour in the middle of the screen, and at its edge, blended from the middle's.</summary>
    public Vector3 CenterColor = Vector3.One;
    public Vector3 EdgeColor = Vector3.One;

    /// <summary>How strongly bright points shine a star of three streaks; 0 draws none.</summary>
    public float GlareIntensity;

    /// <summary>How bright a point must be, past the flare's threshold, to shine a star.</summary>
    public float GlareThreshold = 1;

    /// <summary>How far each streak reaches from its point, and how wide it is, in screen heights.</summary>
    public float GlareLength = 0.1f;
    public float GlareWidth = 0.004f;

    /// <summary>The angle of the first streak, in degrees from level; the others follow 60 degrees apart.</summary>
    public float GlareAngle;

    /// <summary>A flare of eight faint ghosts, mirrored and not, of warm and cool tints, with a faint halo and no glare.</summary>
    public LensFlare()
    {
        SetGhost(0, -1.6f, new Vector3(0.12f, 0.08f, 0.05f));
        SetGhost(1, -1.0f, new Vector3(0.08f, 0.1f, 0.14f));
        SetGhost(2, -0.7f, new Vector3(0.1f, 0.12f, 0.08f));
        SetGhost(3, -0.45f, new Vector3(0.14f, 0.1f, 0.06f));
        SetGhost(4, -0.25f, new Vector3(0.06f, 0.08f, 0.12f));
        SetGhost(5, 0.3f, new Vector3(0.05f, 0.06f, 0.08f));
        SetGhost(6, 0.6f, new Vector3(0.06f, 0.05f, 0.04f));
        SetGhost(7, 1.4f, new Vector3(0.04f, 0.05f, 0.06f));
        GhostCount = MaxGhosts;
    }

    public void SetGhost(int index, float scale, Vector3 color)
    {
        GhostScales[index] = scale;
        GhostColors[index] = color;
    }
}
