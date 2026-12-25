using System;
using System.Globalization;

namespace Straylight.Framework.Entities;

/// <summary>
/// The name an entity keeps in files and saves: eight bytes, written as sixteen hex digits, the same on every run. The runtime
/// <see cref="Entity"/> is never written anywhere.
/// </summary>
public readonly struct EntityId : IEquatable<EntityId>
{
    public const int TextLength = 16;

    public static readonly EntityId None;

    public readonly ulong Value;

    public EntityId(ulong value)
    {
        Value = value;
    }

    public bool IsNone
    {
        get
        {
            return Value == 0;
        }
    }

    /// <summary>Sixteen hex digits, either case; anything else throws a <see cref="FormatException"/>.</summary>
    public static EntityId Parse(ReadOnlySpan<char> text)
    {
        EntityId id;
        if (!TryParse(text, out id))
        {
            throw new FormatException("An entity id is sixteen hex digits.");
        }

        return id;
    }

    public static bool TryParse(ReadOnlySpan<char> text, out EntityId id)
    {
        ulong value;
        if (text.Length == TextLength && ulong.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value))
        {
            id = new EntityId(value);
            return true;
        }

        id = None;
        return false;
    }

    /// <summary>The same as reading characters, from UTF-8 text such as a file's, without making a string.</summary>
    public static bool TryParse(ReadOnlySpan<byte> utf8, out EntityId id)
    {
        ulong value;
        if (utf8.Length == TextLength && ulong.TryParse(utf8, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value))
        {
            id = new EntityId(value);
            return true;
        }

        id = None;
        return false;
    }

    /// <summary>
    /// The id of a part inside a placed template: this id, the placement's, mixed with the part's local one. The same pair gives the
    /// same id on every run, and the result is never <see cref="None"/>.
    /// </summary>
    public EntityId Combine(EntityId local)
    {
        // SplitMix64's finalizer, over the placement and the local id spread by the golden ratio.
        ulong mixed = Value ^ (local.Value * 0x9E3779B97F4A7C15UL);
        mixed = (mixed ^ (mixed >> 30)) * 0xBF58476D1CE4E5B9UL;
        mixed = (mixed ^ (mixed >> 27)) * 0x94D049BB133111EBUL;
        mixed ^= mixed >> 31;
        if (mixed == 0)
        {
            mixed = 1;
        }

        return new EntityId(mixed);
    }

    /// <summary>Sixteen lower-case hex digits; false, writing nothing, when <paramref name="text"/> is shorter.</summary>
    public bool TryFormat(Span<char> text, out int written)
    {
        if (text.Length < TextLength)
        {
            written = 0;
            return false;
        }

        return Value.TryFormat(text, out written, "x16", CultureInfo.InvariantCulture);
    }

    /// <summary>Sixteen hex digits, as files write it.</summary>
    public override string ToString()
    {
        return Value.ToString("x16", CultureInfo.InvariantCulture);
    }

    public static bool operator ==(EntityId left, EntityId right)
    {
        return left.Value == right.Value;
    }

    public static bool operator !=(EntityId left, EntityId right)
    {
        return left.Value != right.Value;
    }

    public bool Equals(EntityId other)
    {
        return Value == other.Value;
    }

    public override bool Equals(object? obj)
    {
        return obj is EntityId && Equals((EntityId)obj);
    }

    public override int GetHashCode()
    {
        return Value.GetHashCode();
    }
}
