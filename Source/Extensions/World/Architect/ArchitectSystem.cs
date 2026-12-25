using Straylight.Framework;

namespace Straylight.Extensions.Architect;

/// <summary>Destroys the parts of buildings whose rows were taken away and not read again and keeps the ground under the others, in play and while editing.</summary>
internal sealed class ArchitectSystem : GameSystem
{
    private readonly BuildingTable _buildings;

    public ArchitectSystem(BuildingTable buildings)
        : base("Architect")
    {
        _buildings = buildings;
        RunsWhileEditing = true;
        RunsWhilePaused = true;
    }

    public override void Update(in FrameTime time)
    {
        _buildings.DestroyReleased();
        _buildings.Ground.Update();
    }
}
