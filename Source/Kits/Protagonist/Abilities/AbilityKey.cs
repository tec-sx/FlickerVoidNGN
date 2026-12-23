using System;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Abilities;

/// <summary>An ability and who has it, by the number of a kept person or an entity (<c>Sheets.GetKey</c>).</summary>
internal readonly struct AbilityKey : IEquatable<AbilityKey>
{
    public readonly Tag Ability;
    public readonly ulong Owner;

    public AbilityKey(Tag ability, ulong owner)
    {
        Ability = ability;
        Owner = owner;
    }

    public bool Equals(AbilityKey other)
    {
        return Ability == other.Ability && Owner == other.Owner;
    }

    public override bool Equals(object? obj)
    {
        return obj is AbilityKey && Equals((AbilityKey)obj);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(Ability.Index, Owner);
    }
}
