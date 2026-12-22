namespace Straylight.Engine.Managers.Graphics.Rendering.Shadows;

/// <summary>A square of the shadow atlas, in texels from its top left.</summary>
public readonly struct ShadowTile
{
    public readonly int X;
    public readonly int Y;
    public readonly int Size;

    public ShadowTile(int x, int y, int size)
    {
        X = x;
        Y = y;
        Size = size;
    }

    public bool SameAs(in ShadowTile other)
    {
        return X == other.X && Y == other.Y && Size == other.Size;
    }
}
