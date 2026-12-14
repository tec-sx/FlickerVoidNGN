using System;

namespace Straylight.Framework.Rules;

/// <summary>
/// A question about an entity's tags, made once and asked many times: all of these, any of these, none of those (each tag or one
/// under it). The <see cref="TagTable"/> it is asked of keeps each list as a row of bits laid out as its own rows are.
/// </summary>
public sealed class TagQuery
{
    private readonly Tag[] _all;
    private readonly Tag[] _any;
    private readonly Tag[] _none;

    // Laid out by the table last asked: the three lists as rows of bits, one after the other in one array (all, any, none) from a
    // cache line's start, so a question reads three neighbouring lines.
    internal TagTable? Table;
    internal int Layout = -1;
    internal ulong[] Masks = Array.Empty<ulong>();
    internal int MaskStart;
    internal bool Impossible;
    internal bool WantsAny;
    internal bool HoldsWithoutTags;

    public TagQuery(ReadOnlySpan<Tag> all, ReadOnlySpan<Tag> any, ReadOnlySpan<Tag> none)
    {
        _all = all.ToArray();
        _any = any.ToArray();
        _none = none.ToArray();
    }

    public ReadOnlySpan<Tag> All
    {
        get
        {
            return _all;
        }
    }

    public ReadOnlySpan<Tag> Any
    {
        get
        {
            return _any;
        }
    }

    public ReadOnlySpan<Tag> None
    {
        get
        {
            return _none;
        }
    }
}
