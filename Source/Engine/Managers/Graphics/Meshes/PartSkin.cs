namespace Straylight.Engine.Managers.Graphics.Meshes;

/// <summary>
/// A skinned part's joints and weights on the GPU, in its mesh's piece of a shared buffer from <see cref="Start"/> on: per vertex the joints as 16-bit indices into the rig, then the
/// weights as 255ths, strongest first (12 bytes for 4 joints a vertex, 24 for 8); a mixed part's blend bytes from the next 4-byte
/// boundary; then its morphs' moves (where the moves start, each vertex's first move with one more after the last, then the
/// moves, 28 bytes each). Every offset counts from the buffer's start.
/// </summary>
internal struct PartSkin
{
    /// <summary>The offset of a part no morph moves.</summary>
    public const uint NoMorphs = uint.MaxValue;

    public uint Start;
    public int Influences;
    public SkinMethod Method;
    public uint BlendsOffset;
    public uint MorphsOffset;

    /// <summary>How many of the rig's joints a pose needs for the part: the highest joint a vertex names, plus one.</summary>
    public int JointCount;

    /// <summary>How many of the model's morphs the part's moves name, so a pose with fewer weights is not read past its end.</summary>
    public int MorphCount;

    public bool IsSkinned
    {
        get
        {
            return Influences > 0;
        }
    }
}
