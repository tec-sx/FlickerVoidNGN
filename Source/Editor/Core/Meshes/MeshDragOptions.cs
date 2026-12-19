namespace Straylight.Editor.Core.Meshes;

/// <summary>What a pending mesh tool takes besides its amount: a bevel's rows and roundness, a loop cut's cuts and the distance its new points weld within.</summary>
public readonly struct MeshDragOptions
{
    public readonly int Rows;
    public readonly bool Round;
    public readonly int Cuts;
    public readonly float Weld;

    public MeshDragOptions(int rows, bool round)
    {
        Rows = rows;
        Round = round;
        Cuts = 1;
        Weld = 0;
    }

    public MeshDragOptions(int rows, bool round, int cuts, float weld)
    {
        Rows = rows;
        Round = round;
        Cuts = cuts;
        Weld = weld;
    }
}
