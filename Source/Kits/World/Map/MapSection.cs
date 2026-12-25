using Straylight.Framework.Saves;

namespace Straylight.Kits.Map;

/// <summary>The maps' share of a save: the waypoint. Markers keep their own state with their scene.</summary>
public sealed class MapSection : SaveSection
{
    private readonly Maps _maps;

    public MapSection(Maps maps)
    {
        _maps = maps;
    }

    public override string Name
    {
        get
        {
            return "map";
        }
    }

    public override int Version
    {
        get
        {
            return 1;
        }
    }

    public override void Write(SaveWriter writer)
    {
        _maps.Save(writer);
    }

    public override void Read(ref SaveReader reader, int version)
    {
        _maps.Load(ref reader);
    }

    public override void Reset()
    {
        _maps.Reset();
    }
}
