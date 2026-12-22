using Straylight.Framework;

namespace Straylight.Kits.Map;

/// <summary>Runs the maps once a frame after the simulation, when the navigator stands where it will be drawn; the kit's events of the frame before are cleared first.</summary>
public sealed class MapSystem : GameSystem
{
    private readonly Maps _maps;

    public MapSystem(Maps maps)
        : base("map")
    {
        _maps = maps;
    }

    public override void Update(in FrameTime time)
    {
        _maps.Events.Clear();
        _maps.Update();
    }
}
