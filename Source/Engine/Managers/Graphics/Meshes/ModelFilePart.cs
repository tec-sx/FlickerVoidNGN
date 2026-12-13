using System.Numerics;

namespace Straylight.Engine.Managers.Graphics.Meshes;

/// <summary>Where one part's data lies in a model file, as <see cref="ModelFile"/> found it: offsets and counts, nothing copied.</summary>
internal sealed class ModelFilePart
{
    public int VertexCount;
    public int VerticesAt;
    public int IndexCount;
    public int IndicesAt;
    public bool Skinned;
    public int Influences;
    public SkinMethod Method;
    public int SkinAt;
    public int SkinLength;
    public int BlendsAt;
    public int BlendsLength;
    public bool Morphed;
    public int MorphStartsAt;
    public int MorphStartCount;
    public int DeltasAt;
    public int DeltaCount;
    public Vector4 BaseColor;
    public int TextureAt;
    public int TextureLength;
    public string[] Nodes = System.Array.Empty<string>();
}
