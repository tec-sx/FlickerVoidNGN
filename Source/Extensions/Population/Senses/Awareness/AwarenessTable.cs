using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Senses.Subjects;
using Straylight.Framework;
using Straylight.Framework.Animation.Animators;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Framework.Events;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses.Awareness;

/// <summary>
/// What every perceiver with senses has in mind: up to eight records each, side by side. A record's level rises while its subject is
/// sensed and only ever falls with time, so nothing gets worse because the player waited; crossing a stage is told in the event lists,
/// to the perceiver's state tree by a signal and by the turn of its head. Pattern: data-oriented table.
/// </summary>
public sealed class AwarenessTable
{
    public const int MostRecords = 8;

    /// <summary>The level each stage is entered at; it is left <see cref="StageGap"/> below, so a level resting there does not flicker.</summary>
    public const float CuriousLevel = 0.2f;
    public const float SuspiciousLevel = 0.5f;
    public const float StageGap = 0.05f;

    /// <summary>As far as a level gets by what does not tell who it is: a noise, a dim shape, a hood far off.</summary>
    public const float MostUnsure = 0.99f;

    /// <summary>The level a touch or another's word gives.</summary>
    public const float ToldLevel = 0.6f;

    private const float SureLevel = 0.9999f;

    private readonly EntityMap _map = new EntityMap(64);
    private readonly Game _game;
    private readonly SubjectTable _subjects;
    private readonly MarkList _marks;
    private readonly EventList<AwarenessEvent> _events;
    private readonly EventList<WitnessEvent> _witnessed;
    private readonly SenseSignals _signals;

    // What happened since the last pass ended, told and informed from outside it too.
    private readonly List<AwarenessEvent> _pending = new List<AwarenessEvent>(16);
    private PerceiverRow[] _rows = new PerceiverRow[64];
    private AwarenessRecord[] _records = new AwarenessRecord[64 * MostRecords];

    internal AwarenessTable(Game game, SubjectTable subjects, MarkList marks, EventList<AwarenessEvent> events, EventList<WitnessEvent> witnessed)
    {
        _game = game;
        _subjects = subjects;
        _marks = marks;
        _events = events;
        _witnessed = witnessed;
        _signals = new SenseSignals(game.Tags);
    }

    public int Count
    {
        get
        {
            return _map.Count;
        }
    }

    public ReadOnlySpan<Entity> Entities
    {
        get
        {
            return _map.Entities;
        }
    }

    /// <summary>Gives a Framework perceiver senses, in place of those it had.</summary>
    public void Add(Entity perceiver, in SensesDescription description)
    {
        Remove(perceiver);
        int row = _map.Add(perceiver);
        if (row == _rows.Length)
        {
            Array.Resize(ref _rows, row * 2);
            Array.Resize(ref _records, row * 2 * MostRecords);
        }

        PerceiverRow added = new PerceiverRow();
        added.Description = description;
        added.SightAcuity = 1;
        added.HearingAcuity = 1;
        _rows[row] = added;
    }

    public bool Remove(Entity perceiver)
    {
        int row;
        int moved;
        if (!_map.Remove(perceiver, out row, out moved))
        {
            return false;
        }

        if (row != moved)
        {
            _rows[row] = _rows[moved];
            Array.Copy(_records, moved * MostRecords, _records, row * MostRecords, _rows[moved].Records);
        }

        return true;
    }

    public bool Has(Entity perceiver)
    {
        return _map.Has(perceiver);
    }

    public SensesDescription GetDescription(Entity perceiver)
    {
        return _rows[RowOf(perceiver)].Description;
    }

    /// <summary>How keen its eyes and ears are now, 1 at first: 0 and 0.5 asleep, more on watch, less when drunk; held between 0 and 4.</summary>
    public void SetAcuity(Entity perceiver, float sight, float hearing)
    {
        ref PerceiverRow row = ref _rows[RowOf(perceiver)];
        row.SightAcuity = Math.Clamp(sight, 0, 4);
        row.HearingAcuity = Math.Clamp(hearing, 0, 4);
    }

    public float GetSightAcuity(Entity perceiver)
    {
        return _rows[RowOf(perceiver)].SightAcuity;
    }

    public float GetHearingAcuity(Entity perceiver)
    {
        return _rows[RowOf(perceiver)].HearingAcuity;
    }

    public bool TryGet(Entity perceiver, Entity subject, out AwarenessRecord record)
    {
        record = default;
        int row = _map.GetRow(perceiver);
        if (row < 0 || subject.IsNone)
        {
            return false;
        }

        int slot = Find(row, subject, Tag.None);
        if (slot < 0)
        {
            return false;
        }

        record = _records[(row * MostRecords) + slot];
        return true;
    }

    /// <summary>The record with the highest level, the one its tree and its head follow; false with nothing in mind.</summary>
    public bool TryGetTop(Entity perceiver, out AwarenessRecord record)
    {
        record = default;
        int row = _map.GetRow(perceiver);
        if (row < 0)
        {
            return false;
        }

        int top = FindTop(row);
        if (top < 0)
        {
            return false;
        }

        record = _records[(row * MostRecords) + top];
        return true;
    }

    /// <summary>All the perceiver has in mind.</summary>
    public ReadOnlySpan<AwarenessRecord> GetRecords(Entity perceiver)
    {
        int row = _map.GetRow(perceiver);
        if (row < 0)
        {
            return ReadOnlySpan<AwarenessRecord>.Empty;
        }

        return RecordsOf(row);
    }

    /// <summary>Who has the subject in mind, the highest level first, as many as <paramref name="into"/> holds: what a mark over a head is drawn from.</summary>
    public int GetHolders(Entity subject, Span<AwarenessRecord> into)
    {
        int count = 0;
        for (int row = 0; row < _map.Count && !subject.IsNone; row++)
        {
            int slot = Find(row, subject, Tag.None);
            if (slot < 0)
            {
                continue;
            }

            ref readonly AwarenessRecord record = ref _records[(row * MostRecords) + slot];
            int at = count;
            while (at > 0 && into[at - 1].Level < record.Level)
            {
                at--;
            }

            if (at == into.Length)
            {
                continue;
            }

            int kept = Math.Min(count, into.Length - 1);
            into.Slice(at, kept - at).CopyTo(into.Slice(at + 1));
            into[at] = record;
            count = kept + 1;
        }

        return count;
    }

    public AwarenessType GetStage(Entity perceiver, Entity subject)
    {
        AwarenessRecord record;
        TryGet(perceiver, subject, out record);
        return record.Stage;
    }

    /// <summary>Whether the perceiver saw the mark, or one under it, on the subject and has not forgotten.</summary>
    public bool HasWitnessed(Entity perceiver, Entity subject, Tag mark)
    {
        AwarenessRecord record;
        if (!TryGet(perceiver, subject, out record))
        {
            return false;
        }

        for (int i = 0; i < _marks.Count; i++)
        {
            if ((record.Marks & (1ul << i)) != 0 && _game.Tags.IsA(_marks.GetTag(i), mark))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The perceiver feels somebody touch it, and turns suspicious of where that is.</summary>
    public void Touch(Entity perceiver, Entity source)
    {
        int row = RowOf(perceiver);
        Tag kind = KindOf(source);
        Vector3 point = _game.Transforms.GetWorldPosition(source);
        Sense(row, source, kind, point, ToldLevel, 0, MostUnsure, SenseType.Touch);
        Raise(row, source, ToldLevel);
    }

    /// <summary>One tells another at once what it knows of the subject; false when it has nothing to tell or the other has no senses.</summary>
    public bool Tell(Entity teller, Entity listener, Entity subject)
    {
        AwarenessRecord told;
        int row = _map.GetRow(listener);
        if (row < 0 || teller == listener || listener == subject || !TryGet(teller, subject, out told))
        {
            return false;
        }

        int slot = Take(row, subject, told.Kind);
        if (slot < 0)
        {
            return false;
        }

        ref AwarenessRecord record = ref _records[(row * MostRecords) + slot];
        record.Level = MathF.Max(record.Level, MathF.Min(ToldLevel, told.Level));
        record.IsKnown |= told.IsKnown;
        record.Marks |= told.Marks;
        if (!record.IsSensed)
        {
            record.Point = told.Point;
            record.Hours = told.Hours;
            record.Sense = SenseType.Told;
            record.From = teller;
            record.Hops = (byte)Math.Min(told.Hops + 1, byte.MaxValue);
            record.Unsensed = 0;
        }

        Add(in record, AwarenessEventType.Told, false);
        return true;
    }

    /// <summary>Puts the subject in the perceiver's mind, at the point, as a story does.</summary>
    public void Inform(Entity perceiver, Entity subject, Vector3 point, AwarenessType stage, bool known)
    {
        int row = RowOf(perceiver);
        Tag kind = KindOf(subject);
        Sense(row, subject, kind, point, 1, 0, 1, SenseType.Told);
        float level = 0;
        if (stage == AwarenessType.Sure)
        {
            level = 1;
        }
        else if (stage == AwarenessType.Suspicious)
        {
            level = ToldLevel;
        }
        else if (stage == AwarenessType.Curious)
        {
            level = CuriousLevel + StageGap;
        }

        Raise(row, subject, level);
        int slot = Find(row, subject, Tag.None);
        if (slot >= 0 && known)
        {
            _records[(row * MostRecords) + slot].IsKnown = true;
        }
    }

    /// <summary>Pins what the perceiver has in mind of the subject: it neither calms nor forgets it until it is let go.</summary>
    public void Keep(Entity perceiver, Entity subject, bool kept)
    {
        int row = RowOf(perceiver);
        int slot = Find(row, subject, Tag.None);
        if (slot >= 0)
        {
            _records[(row * MostRecords) + slot].IsKept = kept;
        }
    }

    public bool Forget(Entity perceiver, Entity subject)
    {
        int row = RowOf(perceiver);
        int slot = Find(row, subject, Tag.None);
        if (slot < 0)
        {
            return false;
        }

        Drop(row, slot);
        return true;
    }

    public void ForgetAll(Entity perceiver)
    {
        int row = RowOf(perceiver);
        while (_rows[row].Records > 0)
        {
            Drop(row, _rows[row].Records - 1);
        }
    }

    internal ref PerceiverRow GetRow(int row)
    {
        return ref _rows[row];
    }

    internal int FindRow(Entity perceiver)
    {
        return _map.GetRow(perceiver);
    }

    internal Span<AwarenessRecord> RecordsOf(int row)
    {
        return new Span<AwarenessRecord>(_records, row * MostRecords, _rows[row].Records);
    }

    /// <summary>At the pass's start: nothing is sensed yet.</summary>
    internal void Begin()
    {
        for (int row = 0; row < _map.Count; row++)
        {
            Span<AwarenessRecord> records = RecordsOf(row);
            for (int i = 0; i < records.Length; i++)
            {
                records[i].IsSensed = false;
                records[i].IsSeen = false;
            }
        }
    }

    /// <summary>
    /// The perceiver senses the subject (or, with none, a noise of the kind) at the point: its level rises by the amount, but not past
    /// the cap, and one above that already stays. What it sees outweighs what it hears and smells in the same pass.
    /// </summary>
    internal void Sense(int row, Entity subject, Tag kind, Vector3 point, float strength, float amount, float cap, SenseType sense)
    {
        int slot = Take(row, subject, kind);
        if (slot < 0)
        {
            return;
        }

        ref AwarenessRecord record = ref _records[(row * MostRecords) + slot];
        if (record.Level < cap)
        {
            record.Level = MathF.Min(record.Level + amount, cap);
        }

        if (record.IsSeen)
        {
            return;
        }

        record.IsSensed = true;
        record.IsSeen = sense == SenseType.Sight;
        record.Point = point;
        record.Strength = strength;
        record.Sense = sense;
        record.Unsensed = 0;
        record.Hours = _game.Clock.TotalHours;
        record.From = Entity.None;
        record.Hops = 0;
    }

    /// <summary>At the pass's end: each perceiver calms, comes to its stages, witnesses, forgets, and tells its tree and its head.</summary>
    internal void Settle(float seconds)
    {
        ReadOnlySpan<Entity> perceivers = _map.Entities;
        for (int row = 0; row < perceivers.Length; row++)
        {
            if (_rows[row].Records == 0 && !_rows[row].HasTop)
            {
                continue;
            }

            bool lost = false;
            for (int slot = _rows[row].Records - 1; slot >= 0; slot--)
            {
                lost |= Settle(row, slot, seconds);
            }

            int top = FindTop(row);
            Follow(perceivers[row], ref _rows[row], top, row, lost);
        }

        for (int i = 0; i < _pending.Count; i++)
        {
            AwarenessEvent happened = _pending[i];
            _events.Add(in happened);
        }

        _pending.Clear();
    }

    internal void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            Remove(destroyed[i]);
        }

        for (int row = 0; row < _map.Count; row++)
        {
            for (int slot = _rows[row].Records - 1; slot >= 0; slot--)
            {
                Entity subject = _records[(row * MostRecords) + slot].Subject;
                if (!subject.IsNone && destroyed.Contains(subject))
                {
                    RemoveRecord(row, slot);
                }
            }
        }
    }

    /// <summary>Lays a saved record back, telling nobody.</summary>
    internal void Restore(int row, in AwarenessRecord record)
    {
        int slot = Take(row, record.Subject, record.Kind);
        if (slot >= 0)
        {
            _records[(row * MostRecords) + slot] = record;
        }
    }

    // Whether one it was sure of was lost now.
    private bool Settle(int row, int slot, float seconds)
    {
        ref readonly SensesDescription description = ref _rows[row].Description;
        ref AwarenessRecord record = ref _records[(row * MostRecords) + slot];
        bool lost = false;
        if (!record.IsSensed)
        {
            record.Unsensed += seconds;
            if (record.Unsensed > description.HoldSeconds && description.CalmSeconds > 0 && !record.IsKept)
            {
                record.Level = MathF.Max(record.Level - (seconds / description.CalmSeconds), 0);
            }
        }

        AwarenessType stage = StageOf(record.Level, record.Stage);
        if (stage != record.Stage)
        {
            bool rose = stage > record.Stage;
            record.Stage = stage;
            bool first = false;
            if (stage == AwarenessType.Sure)
            {
                first = !record.IsKnown;
                record.IsKnown = true;
                record.IsFollowed = true;
            }

            AwarenessEventType type = AwarenessEventType.Fell;
            if (rose)
            {
                type = AwarenessEventType.Rose;
            }

            Add(in record, type, first);
            _game.RuleChanges.Move();
        }

        if (record.IsFollowed && record.Unsensed >= description.LoseSeconds && !record.IsSensed)
        {
            record.IsFollowed = false;
            lost = true;
            Add(in record, AwarenessEventType.Lost, false);
        }

        if (record.IsSeen && record.Stage == AwarenessType.Sure)
        {
            Witness(ref record);
        }

        if (record.Level <= 0 && !record.IsKept && !record.IsSensed && IsForgotten(in record, description.RememberHours))
        {
            Drop(row, slot);
        }

        return lost;
    }

    private bool IsForgotten(in AwarenessRecord record, float rememberHours)
    {
        if (!record.IsKnown)
        {
            return true;
        }

        return rememberHours > 0 && _game.Clock.TotalHours - record.Hours >= rememberHours;
    }

    private static AwarenessType StageOf(float level, AwarenessType now)
    {
        if (level >= SureLevel || (now == AwarenessType.Sure && level >= 1 - StageGap))
        {
            return AwarenessType.Sure;
        }

        if (level >= SuspiciousLevel || (now >= AwarenessType.Suspicious && level >= SuspiciousLevel - StageGap))
        {
            return AwarenessType.Suspicious;
        }

        if (level >= CuriousLevel || (now >= AwarenessType.Curious && level >= CuriousLevel - StageGap))
        {
            return AwarenessType.Curious;
        }

        return AwarenessType.None;
    }

    private void Witness(ref AwarenessRecord record)
    {
        SubjectState state;
        if (!_subjects.TryGet(record.Subject, out state) || (state.Marks & ~record.Marks) == 0)
        {
            return;
        }

        Vector3 place = _game.Transforms.GetWorldPosition(record.Perceiver);
        float distance = Vector3.Distance(place, record.Point);
        for (int i = 0; i < _marks.Count; i++)
        {
            ulong bit = 1ul << i;
            if ((state.Marks & ~record.Marks & bit) == 0 || distance > _marks.GetRange(i))
            {
                continue;
            }

            record.Marks |= bit;
            WitnessEvent witnessed = new WitnessEvent();
            witnessed.Perceiver = record.Perceiver;
            witnessed.Subject = record.Subject;
            witnessed.Mark = _marks.GetTag(i);
            witnessed.About = _marks.FindAbout(record.Subject, witnessed.Mark);
            witnessed.Point = record.Point;
            witnessed.Hours = record.Hours;
            _witnessed.Add(in witnessed);
            _game.RuleChanges.Move();
        }
    }

    // The tree and the head follow the top record: a signal as it rises, is lost or is let go, never as it only calms, which would
    // send a watchman out again who is on his way back.
    private void Follow(Entity perceiver, ref PerceiverRow row, int top, int index, bool lost)
    {
        bool has = false;
        ref readonly AwarenessRecord record = ref _records[index * MostRecords];
        if (top >= 0)
        {
            record = ref _records[(index * MostRecords) + top];
            has = record.Stage > AwarenessType.None;
        }

        Tag signal = Tag.None;
        if (has)
        {
            bool isNew = !row.HasTop || row.TopSubject != record.Subject;
            if (isNew || record.Stage > row.TopStage)
            {
                signal = _signals.Get(record.Stage);
            }
            else if (lost)
            {
                signal = _signals.Lost;
            }

            row.TopSubject = record.Subject;
            row.TopStage = record.Stage;
            if (record.IsSensed || !signal.IsNone)
            {
                Tell(perceiver, in record, signal);
                Watch(perceiver, ref row, in record);
            }
        }
        else if (row.HasTop)
        {
            row.TopSubject = Entity.None;
            row.TopStage = AwarenessType.None;
            if (_game.Behaviour.Has(perceiver))
            {
                _game.Behaviour.SetValue(perceiver, _signals.Subject, BehaviourValue.None);
                _game.Behaviour.Signal(perceiver, _signals.Calm);
            }

            Unwatch(perceiver, ref row);
        }

        row.HasTop = has;
    }

    private void Tell(Entity perceiver, in AwarenessRecord record, Tag signal)
    {
        if (!_game.Behaviour.Has(perceiver))
        {
            return;
        }

        BehaviourValue subject = BehaviourValue.None;
        if (!record.Subject.IsNone)
        {
            subject = BehaviourValue.From(record.Subject);
        }

        _game.Behaviour.SetValue(perceiver, _signals.Subject, subject);
        _game.Behaviour.SetValue(perceiver, _signals.Point, BehaviourValue.From(record.Point));
        if (!signal.IsNone)
        {
            _game.Behaviour.Signal(perceiver, signal);
        }
    }

    private void Watch(Entity perceiver, ref PerceiverRow row, in AwarenessRecord record)
    {
        AnimatorTable animators = _game.Animation.Animators;
        if (!row.Description.Watch || !animators.Has(perceiver))
        {
            return;
        }

        Vector3 point = record.Point;
        if (!record.Subject.IsNone && _game.Navigation.Perception.IsPerceivable(record.Subject))
        {
            point.Y += _game.Navigation.Perception.GetHeight(record.Subject);
        }

        AnimationTarget target = AnimationTarget.At(point);
        animators.SetTarget(perceiver, AnimationTargets.Look, in target);
        row.IsWatching = true;
    }

    private void Unwatch(Entity perceiver, ref PerceiverRow row)
    {
        if (row.IsWatching && _game.Animation.Animators.Has(perceiver))
        {
            _game.Animation.Animators.ClearTarget(perceiver, AnimationTargets.Look);
        }

        row.IsWatching = false;
    }

    // The highest level, of equals the one sensed last.
    private int FindTop(int row)
    {
        Span<AwarenessRecord> records = RecordsOf(row);
        int top = -1;
        for (int i = 0; i < records.Length; i++)
        {
            bool higher = top < 0 || records[i].Level > records[top].Level;
            if (higher || (records[i].Level == records[top].Level && records[i].Unsensed < records[top].Unsensed))
            {
                top = i;
            }
        }

        return top;
    }

    private int Find(int row, Entity subject, Tag kind)
    {
        Span<AwarenessRecord> records = RecordsOf(row);
        for (int i = 0; i < records.Length; i++)
        {
            if (records[i].Subject == subject && (!subject.IsNone || records[i].Kind == kind))
            {
                return i;
            }
        }

        return -1;
    }

    // The subject's slot, made when it is new; with all taken the weakest that is neither sensed (last pass or this) nor kept gives way, else the
    // newcomer waits, -1.
    private int Take(int row, Entity subject, Tag kind)
    {
        int slot = Find(row, subject, kind);
        if (slot >= 0)
        {
            return slot;
        }

        Span<AwarenessRecord> records = RecordsOf(row);
        if (records.Length == MostRecords)
        {
            int weakest = -1;
            for (int i = 0; i < records.Length; i++)
            {
                if (records[i].Unsensed <= 0 || records[i].IsKept)
                {
                    continue;
                }

                bool weaker = weakest < 0 || records[i].Level < records[weakest].Level;
                if (weaker || (records[i].Level == records[weakest].Level && records[i].Unsensed > records[weakest].Unsensed))
                {
                    weakest = i;
                }
            }

            if (weakest < 0)
            {
                return -1;
            }

            Drop(row, weakest);
        }

        slot = _rows[row].Records;
        _rows[row].Records = slot + 1;
        AwarenessRecord made = new AwarenessRecord();
        made.Perceiver = _map.GetEntity(row);
        made.Subject = subject;
        made.Kind = kind;
        _records[(row * MostRecords) + slot] = made;
        return slot;
    }

    private void Raise(int row, Entity subject, float level)
    {
        int slot = Find(row, subject, Tag.None);
        if (slot >= 0)
        {
            ref AwarenessRecord record = ref _records[(row * MostRecords) + slot];
            record.Level = MathF.Max(record.Level, level);
        }
    }

    private void Drop(int row, int slot)
    {
        ref AwarenessRecord record = ref _records[(row * MostRecords) + slot];
        record.Level = 0;
        record.Stage = AwarenessType.None;
        Add(in record, AwarenessEventType.Forgotten, false);
        _game.RuleChanges.Move();
        RemoveRecord(row, slot);
    }

    private void RemoveRecord(int row, int slot)
    {
        int last = _rows[row].Records - 1;
        int first = row * MostRecords;
        _records[first + slot] = _records[first + last];
        _rows[row].Records = last;
    }

    private void Add(in AwarenessRecord record, AwarenessEventType type, bool first)
    {
        AwarenessEvent happened = new AwarenessEvent();
        happened.Perceiver = record.Perceiver;
        happened.Subject = record.Subject;
        happened.From = record.From;
        happened.Kind = record.Kind;
        happened.Point = record.Point;
        happened.Type = type;
        happened.Stage = record.Stage;
        happened.Sense = record.Sense;
        happened.IsFirst = first;
        _pending.Add(happened);
    }

    private Tag KindOf(Entity subject)
    {
        if (_game.Navigation.Perception.IsPerceivable(subject))
        {
            return _game.Navigation.Perception.GetKind(subject);
        }

        return Tag.None;
    }

    private int RowOf(Entity perceiver)
    {
        int row = _map.GetRow(perceiver);
        if (row < 0)
        {
            throw new ArgumentException("The entity has no senses.", nameof(perceiver));
        }

        return row;
    }
}
