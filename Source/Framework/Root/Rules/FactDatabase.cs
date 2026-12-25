using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Rules;

/// <summary>
/// What is true in the game, as values under tags: the one store kits read each other's state through. A fact about the game is a
/// slot in one array, found from its tag's number through one small array: two reads. A fact about one entity is a table for that
/// fact keyed by the entity's file id, because such facts outlive the scene the entity is in. Pattern: Blackboard.
/// </summary>
public sealed class FactDatabase
{
    private readonly TagRegistry _registry;
    private readonly RuleChanges _ruleChanges;
    private int[] _slotOf = new int[64];
    private FactValue[] _values = new FactValue[64];
    private FactValue[] _starts = new FactValue[64];
    private Tag[] _factOf = new Tag[64];
    private int _slotCount;
    private Dictionary<EntityId, FactValue>?[] _subjects = new Dictionary<EntityId, FactValue>?[64];
    private FactChange[] _pending = new FactChange[64];
    private int _pendingCount;
    private FactChange[] _changes = new FactChange[64];
    private int _changeCount;

    public FactDatabase(TagRegistry registry, RuleChanges ruleChanges)
    {
        _registry = registry;
        _ruleChanges = ruleChanges;
        Array.Fill(_slotOf, -1);
    }

    /// <summary>Facts that changed between the last two calls of <see cref="Update"/>.</summary>
    public ReadOnlySpan<FactChange> Changes
    {
        get
        {
            return new ReadOnlySpan<FactChange>(_changes, 0, _changeCount);
        }
    }

    /// <summary>Facts about the game that have a slot.</summary>
    public int Count
    {
        get
        {
            return _slotCount;
        }
    }

    /// <summary>Once a frame, on the database's turn: what changed since the last call becomes <see cref="Changes"/>.</summary>
    public void Update()
    {
        FactChange[] published = _changes;
        _changes = _pending;
        _changeCount = _pendingCount;
        _pending = published;
        _pendingCount = 0;
    }

    /// <summary>Gives the fact its slot and the value it starts with, and goes back to; declaring it again changes only its start.</summary>
    public void Declare(Tag fact, FactValue start)
    {
        int slot = SlotOf(fact);
        if (slot < 0)
        {
            slot = AddSlot(fact);
            _values[slot] = start;
            _ruleChanges.Move();
        }

        _starts[slot] = start;
    }

    /// <summary>The fact's value: none when it was never declared or set.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public FactValue Get(Tag fact)
    {
        int slot = SlotOf(fact);
        if (slot < 0)
        {
            return FactValue.None;
        }

        return _values[slot];
    }

    public bool GetBool(Tag fact)
    {
        return Get(fact).AsBool;
    }

    public int GetInt(Tag fact)
    {
        return Get(fact).AsInt;
    }

    public float GetNumber(Tag fact)
    {
        return Get(fact).AsNumber;
    }

    /// <summary>Sets the fact, giving it a slot if it had none (starting from none); a change is listed when the value differs.</summary>
    public void Set(Tag fact, FactValue value)
    {
        int slot = SlotOf(fact);
        if (slot < 0)
        {
            slot = AddSlot(fact);
        }

        FactValue before = _values[slot];
        if (before == value)
        {
            return;
        }

        _values[slot] = value;
        AddChange(new FactChange(fact, EntityId.None, before, value));
    }

    /// <summary>Adds to a number: a whole one stays whole while what is added is whole too.</summary>
    public void Add(Tag fact, FactValue amount)
    {
        FactValue now = Get(fact);
        if (now.Kind == FactKindType.Number || amount.Kind == FactKindType.Number)
        {
            Set(fact, FactValue.From(now.AsNumber + amount.AsNumber));
            return;
        }

        Set(fact, FactValue.From(now.AsInt + amount.AsInt));
    }

    /// <summary>A fact about one entity, by its file id; none when it was never set.</summary>
    public FactValue Get(Tag fact, EntityId subject)
    {
        Dictionary<EntityId, FactValue>? table = TableOf(fact);
        FactValue value;
        if (table != null && table.TryGetValue(subject, out value))
        {
            return value;
        }

        return FactValue.None;
    }

    /// <summary>Sets a fact about one entity; setting none forgets it.</summary>
    public void Set(Tag fact, EntityId subject, FactValue value)
    {
        int index = fact.Index;
        if (index >= _subjects.Length)
        {
            Array.Resize(ref _subjects, GrownSize(_subjects.Length, index));
        }

        Dictionary<EntityId, FactValue>? table = _subjects[index];
        if (table == null)
        {
            table = new Dictionary<EntityId, FactValue>();
            _subjects[index] = table;
        }

        FactValue before;
        table.TryGetValue(subject, out before);
        if (before == value)
        {
            return;
        }

        if (value.Kind == FactKindType.None)
        {
            table.Remove(subject);
        }
        else
        {
            table[subject] = value;
        }

        AddChange(new FactChange(fact, subject, before, value));
    }

    /// <summary>Every fact under the branch goes back to its start: game facts to their declared value, facts about entities forgotten.</summary>
    public void Clear(Tag branch)
    {
        for (int slot = 0; slot < _slotCount; slot++)
        {
            Tag fact = _factOf[slot];
            if (_registry.IsA(fact, branch))
            {
                Set(fact, _starts[slot]);
            }
        }

        for (int index = 1; index < _subjects.Length; index++)
        {
            Dictionary<EntityId, FactValue>? table = _subjects[index];
            Tag fact = new Tag(index);
            if (table == null || table.Count == 0 || !_registry.IsA(fact, branch))
            {
                continue;
            }

            foreach (KeyValuePair<EntityId, FactValue> pair in table)
            {
                AddChange(new FactChange(fact, pair.Key, pair.Value, FactValue.None));
            }

            table.Clear();
        }
    }

    /// <summary>The game facts with slots, by slot, with <see cref="GetFact"/>: for saves and tools.</summary>
    public ReadOnlySpan<FactValue> Values
    {
        get
        {
            return new ReadOnlySpan<FactValue>(_values, 0, _slotCount);
        }
    }

    public Tag GetFact(int slot)
    {
        return _factOf[slot];
    }

    /// <summary>A new game: every game fact back to its declared start, every fact about an entity forgotten.</summary>
    public void Reset()
    {
        for (int slot = 0; slot < _slotCount; slot++)
        {
            Set(_factOf[slot], _starts[slot]);
        }

        for (int index = 1; index < _subjects.Length; index++)
        {
            Dictionary<EntityId, FactValue>? table = _subjects[index];
            if (table == null || table.Count == 0)
            {
                continue;
            }

            Tag fact = new Tag(index);
            foreach (KeyValuePair<EntityId, FactValue> pair in table)
            {
                AddChange(new FactChange(fact, pair.Key, pair.Value, FactValue.None));
            }

            table.Clear();
        }
    }

    internal FactValue GetStart(int slot)
    {
        return _starts[slot];
    }

    /// <summary>The facts about entities of the fact with this tag index, or null; for saves.</summary>
    internal Dictionary<EntityId, FactValue>? GetSubjects(int index)
    {
        if (index >= _subjects.Length)
        {
            return null;
        }

        return _subjects[index];
    }

    internal int SubjectTableCount
    {
        get
        {
            return _subjects.Length;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int SlotOf(Tag fact)
    {
        int index = fact.Index;
        if ((uint)index >= (uint)_slotOf.Length)
        {
            return -1;
        }

        return _slotOf[index];
    }

    private Dictionary<EntityId, FactValue>? TableOf(Tag fact)
    {
        int index = fact.Index;
        if ((uint)index >= (uint)_subjects.Length)
        {
            return null;
        }

        return _subjects[index];
    }

    private int AddSlot(Tag fact)
    {
        if (fact.IsNone)
        {
            throw new ArgumentException("None is not a fact.", nameof(fact));
        }

        int index = fact.Index;
        if (index >= _slotOf.Length)
        {
            int old = _slotOf.Length;
            Array.Resize(ref _slotOf, GrownSize(old, index));
            Array.Fill(_slotOf, -1, old, _slotOf.Length - old);
        }

        if (_slotCount == _values.Length)
        {
            Array.Resize(ref _values, _slotCount * 2);
            Array.Resize(ref _starts, _slotCount * 2);
            Array.Resize(ref _factOf, _slotCount * 2);
        }

        int slot = _slotCount;
        _slotOf[index] = slot;
        _factOf[slot] = fact;
        _values[slot] = FactValue.None;
        _starts[slot] = FactValue.None;
        _slotCount++;
        return slot;
    }

    private static int GrownSize(int size, int index)
    {
        while (size <= index)
        {
            size *= 2;
        }

        return size;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void AddChange(in FactChange change)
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
}
