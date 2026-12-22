namespace Straylight.Engine.Managers.Graphics.Rendering.Skinning;

/// <summary>Where a posed mesh's draws read their vertices, by bindless index: its positions now and the frame before, and its attributes.</summary>
internal struct PosedVertices
{
    public uint Positions;
    public uint PreviousPositions;
    public uint Attributes;
}
