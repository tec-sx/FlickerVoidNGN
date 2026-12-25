using System;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Attributes.Rolls;

/// <summary>Which check, who rolls it and at what: a person by its id's name, a thing by its file id, the same on every run.</summary>
internal readonly struct CheckKey : IEquatable<CheckKey>
{
    public readonly Tag Check;
    public readonly ulong Roller;
    public readonly ulong Subject;

    public CheckKey(Tag check, ulong roller, ulong subject)
    {
        Check = check;
        Roller = roller;
        Subject = subject;
    }

    public bool Equals(CheckKey other)
    {
        return Check == other.Check && Roller == other.Roller && Subject == other.Subject;
    }

    public override bool Equals(object? obj)
    {
        return obj is CheckKey && Equals((CheckKey)obj);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(Check, Roller, Subject);
    }
}
