using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Rules;

/// <summary>
/// The tags entities carry, as a row of bits for each entity that carries any: 512 bits, one line of the processor's cache, until more
/// than 512 tags are in use. A tag gets a column the first time an entity is given it, and every tag above it gets one too; giving a
/// tag sets its bit and its ancestors' bits, so whether an entity is under a branch is one bit. Grants are counted, so two sources may
/// give the same tag and each takes back only its own (as Unreal's gameplay tag containers keep their parent tags). The tags given
/// are kept beside the bits, eight to a row in one array until an entity is given more.
/// </summary>
public sealed class TagTable
{
    private const int WordsPerBlock = 8;
    private const int GrantsPerBlock = 8;

    private readonly TagRegistry _registry;
    private readonly RuleChanges _ruleChanges;
    private readonly EntityMap _map = new EntityMap(256);
    private int _stride = WordsPerBlock;
    private ulong[] _bits;
    private int _bitsStart;
    private int _grantStride = GrantsPerBlock;
    private Tag[] _grantTags;
    private int[] _grantCounts;
    private int[] _grantHeld;
    private int[] _grantTotal;
    private int[] _columnOf = new int[64];
    private int _columnCount;
    private int _layout;
    private BranchWatch[] _watches = new BranchWatch[4];
    private int _watchCount;
    private TagChange[] _pending = new TagChange[64];
    private int _pendingCount;
    private TagChange[] _changes = new TagChange[64];
    private int _changeCount;

    public TagTable(TagRegistry registry, RuleChanges ruleChanges)
    {
        _registry = registry;
        _ruleChanges = ruleChanges;
        int capacity = _map.Capacity;
        _bits = CacheLineWords.Allocate(capacity * _stride, out _bitsStart);
        _grantTags = new Tag[capacity * _grantStride];
        _grantCounts = new int[capacity * _grantStride];
        _grantHeld = new int[capacity * _grantStride];
        _grantTotal = new int[capacity];
        Array.Fill(_columnOf, -1);
    }

    /// <summary>The tags some entity has carried, with their ancestors; a row is this many bits rounded up to 512.</summary>
    public int ColumnCount
    {
        get
        {
            return _columnCount;
        }
    }

    /// <summary>Entities that carry any tag.</summary>
    public int Count
    {
        get
        {
            return _map.Count;
        }
    }

    /// <summary>Tags gained and lost between the last two calls of <see cref="Update"/>.</summary>
    public ReadOnlySpan<TagChange> Changes
    {
        get
        {
            return new ReadOnlySpan<TagChange>(_changes, 0, _changeCount);
        }
    }

    /// <summary>Once a frame, on the table's turn: what changed since the last call becomes <see cref="Changes"/>.</summary>
    public void Update()
    {
        TagChange[] published = _changes;
        _changes = _pending;
        _changeCount = _pendingCount;
        _pending = published;
        _pendingCount = 0;
    }

    /// <summary>Gives the entity the tag, which sets the tag's bit and its ancestors'; a tag given twice must be taken back twice.</summary>
    public void Grant(Entity entity, Tag tag)
    {
        Give(entity, tag, 0);
    }

    /// <summary>
    /// Gives the tag for as long as something in play gives it, such as a thing worn or an act under way, until <see cref="LetGo"/>: it
    /// counts as any other, but no save and no scene file keeps it, as whatever gave it gives it again.
    /// </summary>
    public void Hold(Entity entity, Tag tag)
    {
        Give(entity, tag, 1);
    }

    /// <summary>Takes back one grant <see cref="Hold"/> gave.</summary>
    public void LetGo(Entity entity, Tag tag)
    {
        TakeBack(entity, tag, 1);
    }

    /// <summary>Takes back one grant of the tag; the entity loses it with its last grant. A tag it was not granted, or only has held, is skipped.</summary>
    public void Revoke(Entity entity, Tag tag)
    {
        TakeBack(entity, tag, 0);
    }

    private void Give(Entity entity, Tag tag, int held)
    {
        if (tag.IsNone)
        {
            throw new ArgumentException("None is not a tag to give.", nameof(tag));
        }

        int row = _map.GetRow(entity);
        if (row < 0)
        {
            row = AddRow(entity);
        }

        int found = FindGrant(row, tag);
        if (found >= 0)
        {
            _grantCounts[found]++;
            _grantHeld[found] += held;
            return;
        }

        int total = _grantTotal[row];
        if (total == _grantStride)
        {
            WidenGrants();
        }

        int slot = row * _grantStride + total;
        _grantTags[slot] = tag;
        _grantCounts[slot] = 1;
        _grantHeld[slot] = held;
        _grantTotal[row] = total + 1;
        AddColumns(tag);
        SetBits(row, tag);
        AddChange(new TagChange(entity, tag, true));
        for (int i = 0; i < _watchCount; i++)
        {
            BranchWatch watch = _watches[i];
            if (!watch.Carriers.Has(entity) && HasBit(row, watch.Branch))
            {
                watch.Carriers.Add(entity);
            }
        }
    }

    private void TakeBack(Entity entity, Tag tag, int held)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return;
        }

        int found = FindGrant(row, tag);
        if (found < 0 || (held > 0 && _grantHeld[found] == 0) || (held == 0 && _grantHeld[found] == _grantCounts[found]))
        {
            return;
        }

        _grantHeld[found] -= held;
        _grantCounts[found]--;
        if (_grantCounts[found] > 0)
        {
            return;
        }

        int start = row * _grantStride;
        int last = start + _grantTotal[row] - 1;
        _grantTags[found] = _grantTags[last];
        _grantCounts[found] = _grantCounts[last];
        _grantHeld[found] = _grantHeld[last];
        _grantTotal[row]--;
        AddChange(new TagChange(entity, tag, false));
        if (_grantTotal[row] == 0)
        {
            Remove(entity);
            return;
        }

        Array.Clear(_bits, _bitsStart + row * _stride, _stride);
        for (int slot = start; slot < last; slot++)
        {
            SetBits(row, _grantTags[slot]);
        }

        for (int i = 0; i < _watchCount; i++)
        {
            BranchWatch watch = _watches[i];
            if (!HasBit(row, watch.Branch))
            {
                watch.Carriers.Remove(entity, out _, out _);
            }
        }
    }

    /// <summary>The tag itself or one under it: one bit.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Has(Entity entity, Tag tag)
    {
        int row = _map.GetRow(entity);
        return row >= 0 && HasBit(row, tag);
    }

    /// <summary>The tag itself, given and not taken back.</summary>
    public bool HasExact(Entity entity, Tag tag)
    {
        int row = _map.GetRow(entity);
        return row >= 0 && FindGrant(row, tag) >= 0;
    }

    /// <summary>The tags the entity was given, without their ancestors.</summary>
    public ReadOnlySpan<Tag> Get(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return ReadOnlySpan<Tag>.Empty;
        }

        return new ReadOnlySpan<Tag>(_grantTags, row * _grantStride, _grantTotal[row]);
    }

    /// <summary>How many times the entity was given the tag itself and not yet had it taken back; 0 when it was not.</summary>
    public int CountGrants(Entity entity, Tag tag)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return 0;
        }

        int found = FindGrant(row, tag);
        if (found < 0)
        {
            return 0;
        }

        return _grantCounts[found];
    }

    /// <summary>How many of the tag's grants a save keeps: those given with <see cref="Grant"/>.</summary>
    internal int CountKept(Entity entity, Tag tag)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return 0;
        }

        int found = FindGrant(row, tag);
        if (found < 0)
        {
            return 0;
        }

        return _grantCounts[found] - _grantHeld[found];
    }

    /// <summary>The whole question against the entity's row at once, 512 or 256 bits at a time where the processor can.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Matches(Entity entity, TagQuery query)
    {
        if (query.Table != this || query.Layout != _layout)
        {
            Prepare(query);
        }

        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return query.HoldsWithoutTags;
        }

        return !query.Impossible && MatchesRow(row, query);
    }

    /// <summary>One question, many entities: the ones that match, in order, written to <paramref name="matching"/>; returns how many.</summary>
    public int Filter(ReadOnlySpan<Entity> entities, TagQuery query, Span<Entity> matching)
    {
        if (query.Table != this || query.Layout != _layout)
        {
            Prepare(query);
        }

        int count = 0;
        for (int i = 0; i < entities.Length; i++)
        {
            Entity entity = entities[i];
            int row = _map.GetRow(entity);
            bool holds = query.HoldsWithoutTags;
            if (row >= 0)
            {
                holds = !query.Impossible && MatchesRow(row, query);
            }

            if (holds)
            {
                matching[count] = entity;
                count++;
            }
        }

        return count;
    }

    /// <summary>Keeps the list of entities under this branch up as tags come and go, for parts that walk them every frame.</summary>
    public void Watch(Tag branch)
    {
        if (FindWatch(branch) != null)
        {
            return;
        }

        AddColumns(branch);
        BranchWatch watch = new BranchWatch(branch);
        ReadOnlySpan<Entity> entities = _map.Entities;
        for (int row = 0; row < entities.Length; row++)
        {
            if (HasBit(row, branch))
            {
                watch.Carriers.Add(entities[row]);
            }
        }

        if (_watchCount == _watches.Length)
        {
            Array.Resize(ref _watches, _watchCount * 2);
        }

        _watches[_watchCount] = watch;
        _watchCount++;
    }

    /// <summary>The kept list of a watched branch's carriers; throws when the branch is not watched.</summary>
    public ReadOnlySpan<Entity> GetCarriers(Tag branch)
    {
        BranchWatch? watch = FindWatch(branch);
        if (watch == null)
        {
            throw new InvalidOperationException("The branch '" + _registry.GetName(branch) + "' is not watched.");
        }

        return watch.Carriers.Entities;
    }

    /// <summary>Takes every tag from the entity at once, as when it is destroyed; no change is listed.</summary>
    public void Remove(Entity entity)
    {
        int row;
        int last;
        if (!_map.Remove(entity, out row, out last))
        {
            return;
        }

        if (row != last)
        {
            Array.Copy(_bits, _bitsStart + last * _stride, _bits, _bitsStart + row * _stride, _stride);
            Array.Copy(_grantTags, last * _grantStride, _grantTags, row * _grantStride, _grantStride);
            Array.Copy(_grantCounts, last * _grantStride, _grantCounts, row * _grantStride, _grantStride);
            Array.Copy(_grantHeld, last * _grantStride, _grantHeld, row * _grantStride, _grantStride);
            _grantTotal[row] = _grantTotal[last];
        }

        _grantTotal[last] = 0;
        for (int i = 0; i < _watchCount; i++)
        {
            _watches[i].Carriers.Remove(entity, out _, out _);
        }
    }

    /// <summary>At the frame's end, the tags of every entity destroyed in it.</summary>
    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            Remove(destroyed[i]);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool HasBit(int row, Tag tag)
    {
        int index = tag.Index;
        int[] columnOf = _columnOf;
        if ((uint)index >= (uint)columnOf.Length)
        {
            return false;
        }

        int column = columnOf[index];
        if (column < 0)
        {
            return false;
        }

        ulong word = Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(_bits), _bitsStart + row * _stride + (column >> 6));
        return ((word >> (column & 63)) & 1) != 0;
    }

    // The slot of the tag among the row's grants in the grant arrays, or -1: eight grants compared at once (or four by four, which every
    // 64-bit processor we build for can), so the answer costs no guess about how many the entity has.
    private int FindGrant(int row, Tag tag)
    {
        int start = row * _grantStride;
        int total = _grantTotal[row];
        ref int tags = ref Unsafe.As<Tag, int>(ref MemoryMarshal.GetArrayDataReference(_grantTags));
        if (Vector256.IsHardwareAccelerated)
        {
            Vector256<int> wanted = Vector256.Create(tag.Index);
            for (int block = 0; block < total; block += GrantsPerBlock)
            {
                Vector256<int> have = Vector256.LoadUnsafe(ref tags, (nuint)(start + block));
                uint hits = Vector256.Equals(have, wanted).ExtractMostSignificantBits();
                int left = total - block;
                if (left < GrantsPerBlock)
                {
                    hits &= (1u << left) - 1;
                }

                if (hits != 0)
                {
                    return start + block + BitOperations.TrailingZeroCount(hits);
                }
            }

            return -1;
        }

        if (Vector128.IsHardwareAccelerated)
        {
            Vector128<int> wanted = Vector128.Create(tag.Index);
            for (int block = 0; block < total; block += GrantsPerBlock)
            {
                Vector128<int> low = Vector128.LoadUnsafe(ref tags, (nuint)(start + block));
                Vector128<int> high = Vector128.LoadUnsafe(ref tags, (nuint)(start + block + 4));
                uint hits = Vector128.Equals(low, wanted).ExtractMostSignificantBits() | (Vector128.Equals(high, wanted).ExtractMostSignificantBits() << 4);
                int left = total - block;
                if (left < GrantsPerBlock)
                {
                    hits &= (1u << left) - 1;
                }

                if (hits != 0)
                {
                    return start + block + BitOperations.TrailingZeroCount(hits);
                }
            }

            return -1;
        }

        int end = start + total;
        for (int slot = start; slot < end; slot++)
        {
            if (Unsafe.Add(ref tags, slot) == tag.Index)
            {
                return slot;
            }
        }

        return -1;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool MatchesRow(int row, TagQuery query)
    {
        int stride = _stride;
        ref ulong bits = ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(_bits), _bitsStart + row * stride);
        ref ulong masks = ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(query.Masks), query.MaskStart);
        if (Vector512.IsHardwareAccelerated)
        {
            Vector512<ulong> found = Vector512<ulong>.Zero;
            for (int word = 0; word < stride; word += 8)
            {
                Vector512<ulong> have = Vector512.LoadUnsafe(ref bits, (nuint)word);
                Vector512<ulong> wanted = Vector512.LoadUnsafe(ref masks, (nuint)word);
                Vector512<ulong> refused = Vector512.LoadUnsafe(ref masks, (nuint)(stride * 2 + word));
                Vector512<ulong> wrong = Vector512.AndNot(wanted, have) | (have & refused);
                if (wrong != Vector512<ulong>.Zero)
                {
                    return false;
                }

                found |= have & Vector512.LoadUnsafe(ref masks, (nuint)(stride + word));
            }

            return !query.WantsAny || found != Vector512<ulong>.Zero;
        }

        if (Vector256.IsHardwareAccelerated)
        {
            Vector256<ulong> found = Vector256<ulong>.Zero;
            for (int word = 0; word < stride; word += 4)
            {
                Vector256<ulong> have = Vector256.LoadUnsafe(ref bits, (nuint)word);
                Vector256<ulong> wanted = Vector256.LoadUnsafe(ref masks, (nuint)word);
                Vector256<ulong> refused = Vector256.LoadUnsafe(ref masks, (nuint)(stride * 2 + word));
                Vector256<ulong> wrong = Vector256.AndNot(wanted, have) | (have & refused);
                if (wrong != Vector256<ulong>.Zero)
                {
                    return false;
                }

                found |= have & Vector256.LoadUnsafe(ref masks, (nuint)(stride + word));
            }

            return !query.WantsAny || found != Vector256<ulong>.Zero;
        }

        ulong some = 0;
        for (int word = 0; word < stride; word++)
        {
            ulong have = Unsafe.Add(ref bits, word);
            ulong wanted = Unsafe.Add(ref masks, word);
            if ((wanted & ~have) != 0 || (have & Unsafe.Add(ref masks, stride * 2 + word)) != 0)
            {
                return false;
            }

            some |= have & Unsafe.Add(ref masks, stride + word);
        }

        return !query.WantsAny || some != 0;
    }

    // Lays the query's tags out as rows of bits in this table's columns. A wanted tag no entity has ever carried makes it impossible;
    // a tag no entity carries adds nothing to the other two lists.
    private void Prepare(TagQuery query)
    {
        int stride = _stride;
        query.Table = this;
        query.Layout = _layout;
        query.Impossible = false;
        query.WantsAny = query.Any.Length > 0;
        query.HoldsWithoutTags = query.All.Length == 0 && query.Any.Length == 0;
        query.Masks = CacheLineWords.Allocate(stride * 3, out query.MaskStart);
        int start = query.MaskStart;
        ReadOnlySpan<Tag> all = query.All;
        for (int i = 0; i < all.Length; i++)
        {
            int column = ColumnOf(all[i]);
            if (column < 0)
            {
                query.Impossible = true;
                return;
            }

            query.Masks[start + (column >> 6)] |= 1UL << (column & 63);
        }

        MarkColumns(query.Any, query.Masks, start + stride);
        MarkColumns(query.None, query.Masks, start + stride * 2);
    }

    private void MarkColumns(ReadOnlySpan<Tag> tags, ulong[] masks, int start)
    {
        for (int i = 0; i < tags.Length; i++)
        {
            int column = ColumnOf(tags[i]);
            if (column >= 0)
            {
                masks[start + (column >> 6)] |= 1UL << (column & 63);
            }
        }
    }

    private int ColumnOf(Tag tag)
    {
        if ((uint)tag.Index >= (uint)_columnOf.Length)
        {
            return -1;
        }

        return _columnOf[tag.Index];
    }

    private void SetBits(int row, Tag tag)
    {
        int start = _bitsStart + row * _stride;
        Tag above = tag;
        while (!above.IsNone)
        {
            int column = _columnOf[above.Index];
            _bits[start + (column >> 6)] |= 1UL << (column & 63);
            above = _registry.GetParent(above);
        }
    }

    private void AddColumns(Tag tag)
    {
        Tag above = tag;
        while (!above.IsNone)
        {
            int index = above.Index;
            if (index >= _columnOf.Length)
            {
                int old = _columnOf.Length;
                int size = old;
                while (size <= index)
                {
                    size *= 2;
                }

                Array.Resize(ref _columnOf, size);
                Array.Fill(_columnOf, -1, old, size - old);
            }

            if (_columnOf[index] >= 0)
            {
                return;
            }

            if (_columnCount == _stride * 64)
            {
                Widen();
            }

            _columnOf[index] = _columnCount;
            _columnCount++;
            _layout++;
            above = _registry.GetParent(above);
        }
    }

    // Every row grows by another 512 bits.
    private void Widen()
    {
        int stride = _stride + WordsPerBlock;
        int start;
        ulong[] bits = CacheLineWords.Allocate(_grantTotal.Length * stride, out start);
        for (int row = 0; row < _map.Count; row++)
        {
            Array.Copy(_bits, _bitsStart + row * _stride, bits, start + row * stride, _stride);
        }

        _bits = bits;
        _bitsStart = start;
        _stride = stride;
    }

    // Every row makes room for eight more grants.
    private void WidenGrants()
    {
        int stride = _grantStride + GrantsPerBlock;
        int rows = _grantTotal.Length;
        Tag[] tags = new Tag[rows * stride];
        int[] counts = new int[rows * stride];
        int[] held = new int[rows * stride];
        for (int row = 0; row < _map.Count; row++)
        {
            Array.Copy(_grantTags, row * _grantStride, tags, row * stride, _grantStride);
            Array.Copy(_grantCounts, row * _grantStride, counts, row * stride, _grantStride);
            Array.Copy(_grantHeld, row * _grantStride, held, row * stride, _grantStride);
        }

        _grantTags = tags;
        _grantCounts = counts;
        _grantHeld = held;
        _grantStride = stride;
    }

    private int AddRow(Entity entity)
    {
        int row = _map.Add(entity);
        int capacity = _map.Capacity;
        if (_grantTotal.Length < capacity)
        {
            int start;
            ulong[] bits = CacheLineWords.Allocate(capacity * _stride, out start);
            Array.Copy(_bits, _bitsStart, bits, start, _grantTotal.Length * _stride);
            _bits = bits;
            _bitsStart = start;
            Array.Resize(ref _grantTotal, capacity);
            Array.Resize(ref _grantTags, capacity * _grantStride);
            Array.Resize(ref _grantCounts, capacity * _grantStride);
            Array.Resize(ref _grantHeld, capacity * _grantStride);
        }

        Array.Clear(_bits, _bitsStart + row * _stride, _stride);
        _grantTotal[row] = 0;
        return row;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void AddChange(in TagChange change)
    {
        int count = _pendingCount;
        if (count == _pending.Length)
        {
            GrowPending();
        }

        _pending[count] = change;
        _pendingCount = count + 1;
        _ruleChanges.Move();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void GrowPending()
    {
        Array.Resize(ref _pending, _pending.Length * 2);
    }

    private BranchWatch? FindWatch(Tag branch)
    {
        for (int i = 0; i < _watchCount; i++)
        {
            if (_watches[i].Branch == branch)
            {
                return _watches[i];
            }
        }

        return null;
    }

    private sealed class BranchWatch
    {
        public readonly Tag Branch;
        public readonly EntityMap Carriers = new EntityMap(64);

        public BranchWatch(Tag branch)
        {
            Branch = branch;
        }
    }
}
