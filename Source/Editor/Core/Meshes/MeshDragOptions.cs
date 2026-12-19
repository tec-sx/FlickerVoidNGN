namespace Straylight.Editor.Core.Meshes;

/// <summary>What a dragged mesh tool takes besides its amount: a bevel's rows and roundness.</summary>
public readonly struct MeshDragOptions
{
    public readonly int Rows;
    public readonly bool Round;

    public MeshDragOptions(int rows, bool round)
    {
        Rows = rows;
        Round = round;
    }
}
