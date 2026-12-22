using Straylight.Engine.Managers.Threads;
using Straylight.Framework.Gameplay.Physics.Shapes;

namespace Straylight.Framework.Gameplay.Navigation.Ground;

/// <summary>
/// Builds one tile off the main thread from the triangles gathered for it. A job is kept and used again, with its lists: it reads only
/// its own input and writes only its own output until the path finder takes it back.
/// </summary>
internal sealed class TileJob : BackgroundJob
{
    public readonly TriangleList Input = new TriangleList();
    public readonly NavigationTileData Output = new NavigationTileData();
    public NavigationTile? Tile;

    private readonly TileBuilder _builder;

    public TileJob(TileBuilder builder)
    {
        _builder = builder;
    }

    protected override void Execute()
    {
        _builder.Build(Tile!.X, Tile.Z, Input, Output);
    }
}
