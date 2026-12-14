using System.Runtime.CompilerServices;

namespace Straylight.Engine.Services.Memory;

/// <summary>A number for each memory tag, kept inside its owner with no array of its own.</summary>
[InlineArray(MemoryTags.Count)]
internal struct TagLongs
{
    private long _element;
}

/// <summary>A count for each memory tag, kept inside its owner with no array of its own.</summary>
[InlineArray(MemoryTags.Count)]
internal struct TagInts
{
    private int _element;
}

/// <summary>How many memory tags there are.</summary>
internal static class MemoryTags
{
    public const int Count = 8;
}
