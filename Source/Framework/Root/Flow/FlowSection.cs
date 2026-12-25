using Straylight.Framework.Saves;

namespace Straylight.Framework.Flow;

/// <summary>The flows' share of a save: each run's graph, whom it is about, and each live node with its time and state.</summary>
public sealed class FlowSection : SaveSection
{
    private readonly FlowManager _flow;

    public FlowSection(FlowManager flow)
    {
        _flow = flow;
    }

    public override string Name
    {
        get
        {
            return "flow";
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
        _flow.SaveState(writer);
    }

    public override void Read(ref SaveReader reader, int version)
    {
        _flow.LoadState(ref reader);
    }

    public override void Reset()
    {
        _flow.StopAll();
    }
}
