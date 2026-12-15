using Straylight.Framework.Presentation.Direction.Sequences;
using Straylight.Framework.Saves;

namespace Straylight.Framework.Presentation.Direction;

/// <summary>The save section "direction": the sequences playing, where they were. The tools' rows save with their scenes' kinds.</summary>
internal sealed class DirectionSection : SaveSection
{
    private readonly SequencePlayer _sequences;

    public DirectionSection(SequencePlayer sequences)
    {
        _sequences = sequences;
    }

    public override string Name
    {
        get
        {
            return "direction";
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
        _sequences.Save(writer);
    }

    public override void Read(ref SaveReader reader, int version)
    {
        _sequences.Load(ref reader);
    }

    public override void Reset()
    {
        _sequences.Reset();
    }
}
