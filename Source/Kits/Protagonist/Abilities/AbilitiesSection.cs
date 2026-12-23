using Straylight.Framework.Saves;

namespace Straylight.Kits.Abilities;

/// <summary>The kit's share of a save: the uses and hours spent of abilities.</summary>
public sealed class AbilitiesSection : SaveSection
{
    private readonly AbilityManager _abilities;

    public AbilitiesSection(AbilityManager abilities)
    {
        _abilities = abilities;
    }

    public override string Name
    {
        get
        {
            return "abilities";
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
        _abilities.Save(writer);
    }

    public override void Read(ref SaveReader reader, int version)
    {
        _abilities.Load(ref reader);
    }

    public override void Reset()
    {
        _abilities.Reset();
    }
}
