using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Saves;

/// <summary>The random streams' share of a save: the game's seed and where each stream is, by name, so each goes on as it would have.</summary>
public sealed class RandomSection : SaveSection
{
    private readonly RandomStreams _streams;

    public RandomSection(RandomStreams streams)
    {
        _streams = streams;
    }

    public override string Name
    {
        get
        {
            return "random";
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
        writer.Write(_streams.Seed);
        writer.Write(_streams.Count);
        for (int slot = 0; slot < _streams.Count; slot++)
        {
            writer.Write(_streams.GetStreamTag(slot));
            writer.Write(_streams.GetState(slot));
        }
    }

    public override void Read(ref SaveReader reader, int version)
    {
        ulong seed = reader.ReadLong();
        _streams.Reseed(seed);
        int count = reader.ReadInt();
        for (int i = 0; i < count; i++)
        {
            Tag stream = reader.ReadTag();
            ulong state = reader.ReadLong();
            if (!stream.IsNone)
            {
                _streams.Get(stream).State = state;
            }
        }
    }

    /// <summary>A new game rolls otherwise than the one before it.</summary>
    public override void Reset()
    {
        EntityId next = new EntityId(_streams.Seed).Combine(new EntityId(1));
        _streams.Reseed(next.Value);
    }
}
