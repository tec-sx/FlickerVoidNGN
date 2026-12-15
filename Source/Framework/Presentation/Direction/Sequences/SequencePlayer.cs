using System;
using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Events;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;

namespace Straylight.Framework.Presentation.Direction.Sequences;

/// <summary>
/// Plays sequences by the game's seconds: each play has its subject and its time, and each frame every track's target is set its
/// value at the track's own time and told the marks passed. A play ends at the sequence's end, or is stopped where it is, or skipped
/// to its end when the sequence may be, its marks still told so what hangs on them happens. What befell the plays since the last
/// update is <see cref="Events"/>, published by each update, each event once. Plays are saved (path, subject, time) and laid back
/// where they were. Pattern: Flyweight (sequences shared), data-oriented slots.
/// </summary>
public sealed class SequencePlayer
{
    /// <summary>The tracks a slot holds room for from the start, so plays of short sequences taking turns in a slot never allocate.</summary>
    private const int SlotTracks = 4;

    private readonly SequenceTargets _targets;
    private readonly EntityNames _names;
    private readonly DirectionLibrary _library;
    private readonly EventList<SequenceEvent> _events = new EventList<SequenceEvent>();
    private readonly EventList<SequenceEvent> _pending = new EventList<SequenceEvent>();
    private Sequence?[] _sequences = new Sequence?[4];
    private Entity[] _subjects = new Entity[4];
    private float[] _times = new float[4];
    private uint[] _generations = new uint[4];
    private SequenceTarget?[][] _trackTargets = new SequenceTarget?[4][];
    private Entity[][] _trackSubjects = new Entity[4][];

    // The slots playing, packed (a row each, the last moved into a gap), and each slot's row, -1 while free; the free slots as a
    // stack, so a play finds its slot at once and an update walks only what plays.
    private int[] _active = new int[4];
    private int[] _rows = new int[4];
    private int[] _free = new int[4];
    private int _freeCount;
    private int _count;

    internal SequencePlayer(SequenceTargets targets, EntityNames names, DirectionLibrary library)
    {
        _targets = targets;
        _names = names;
        _library = library;
        for (int slot = 0; slot < _sequences.Length; slot++)
        {
            _generations[slot] = 1;
            _trackTargets[slot] = new SequenceTarget?[SlotTracks];
            _trackSubjects[slot] = new Entity[SlotTracks];
            _rows[slot] = -1;
        }

        for (int slot = _sequences.Length - 1; slot >= 0; slot--)
        {
            _free[_freeCount] = slot;
            _freeCount++;
        }
    }

    /// <summary>The plays going on.</summary>
    public int Count
    {
        get
        {
            return _count;
        }
    }

    /// <summary>What befell the plays: published by the last update, with what was asked for (stops, skips) before it.</summary>
    public ReadOnlySpan<SequenceEvent> Events
    {
        get
        {
            return _events.AsSpan();
        }
    }

    /// <summary>
    /// Plays the sequence on the subject, whose values its tracks set unless a track names its own; the values at its start are set
    /// at once and its marks at 0 told. A track whose target is registered nowhere is told once and left out.
    /// </summary>
    public SequenceHandle Play(Sequence sequence, Entity subject)
    {
        int slot = Start(sequence, subject);
        Apply(slot, 0, 0, true, _pending);
        return new SequenceHandle(slot, _generations[slot]);
    }

    public bool IsPlaying(SequenceHandle play)
    {
        return !play.IsNone && play.Slot < _sequences.Length && _sequences[play.Slot] is not null && _generations[play.Slot] == play.Generation;
    }

    /// <summary>The play's time in seconds of its sequence; 0 for a play that is over.</summary>
    public float GetTime(SequenceHandle play)
    {
        if (!IsPlaying(play))
        {
            return 0;
        }

        return _times[play.Slot];
    }

    public Entity GetSubject(SequenceHandle play)
    {
        if (!IsPlaying(play))
        {
            return Entity.None;
        }

        return _subjects[play.Slot];
    }

    /// <summary>Stops the play where it is: its values stay as they were set.</summary>
    public void Stop(SequenceHandle play)
    {
        if (!IsPlaying(play))
        {
            return;
        }

        int slot = play.Slot;
        SequenceEvent stopped = new SequenceEvent(SequenceEventType.Stopped, play, _sequences[slot]!, _subjects[slot], Tag.None);
        _pending.Add(in stopped);
        Free(slot);
    }

    /// <summary>
    /// Jumps a play of a skippable sequence to its end: the values at its end are set and the marks it passes told. False, with the
    /// play going on, for a sequence that may not be skipped.
    /// </summary>
    public bool Skip(SequenceHandle play)
    {
        if (!IsPlaying(play))
        {
            return false;
        }

        int slot = play.Slot;
        Sequence sequence = _sequences[slot]!;
        if (!sequence.IsSkippable)
        {
            return false;
        }

        Apply(slot, _times[slot], sequence.Duration, false, _pending);
        SequenceEvent skipped = new SequenceEvent(SequenceEventType.Skipped, play, sequence, _subjects[slot], Tag.None);
        _pending.Add(in skipped);
        Free(slot);
        return true;
    }

    /// <summary>Once a frame while the game runs, by its seconds: every play on, its tracks set, its marks told, its end told.</summary>
    internal void Update(float seconds)
    {
        _events.Clear();
        ReadOnlySpan<SequenceEvent> asked = _pending.AsSpan();
        for (int i = 0; i < asked.Length; i++)
        {
            _events.Add(in asked[i]);
        }

        _pending.Clear();
        int row = 0;
        while (row < _count)
        {
            int slot = _active[row];
            Sequence sequence = _sequences[slot]!;
            float before = _times[slot];
            float after = MathF.Min(before + seconds, sequence.Duration);
            Apply(slot, before, after, false, _events);
            _times[slot] = after;
            if (after >= sequence.Duration)
            {
                SequenceHandle play = new SequenceHandle(slot, _generations[slot]);
                SequenceEvent ended = new SequenceEvent(SequenceEventType.Ended, play, sequence, _subjects[slot], Tag.None);
                _events.Add(in ended);
                Free(slot);

                // The last play moved into this row; it is looked at next.
                continue;
            }

            row++;
        }
    }

    internal void Save(SaveWriter writer)
    {
        for (int row = 0; row < _count; row++)
        {
            int slot = _active[row];
            Sequence sequence = _sequences[slot]!;
            writer.Write(sequence.Path);
            EntityId subject = _names.GetId(_subjects[slot]);
            writer.Write(subject);
            writer.Write(_times[slot]);
        }
    }

    /// <summary>Every play ends quietly, then the saved ones go on where they were, their values set and no marks told.</summary>
    internal void Load(ref SaveReader reader)
    {
        Reset();
        while (!reader.IsAtEnd)
        {
            string path = reader.ReadText();
            EntityId id = reader.ReadId();
            float time = reader.ReadNumber();
            Sequence? sequence = _library.FindSequence(path);
            if (sequence is null)
            {
                continue;
            }

            Entity subject = _names.Find(id);
            int slot = Start(sequence, subject);
            _times[slot] = time;
            Apply(slot, time, time, false, null);
        }
    }

    /// <summary>Every play ends at once, with nothing told.</summary>
    internal void Reset()
    {
        while (_count > 0)
        {
            int slot = _active[_count - 1];
            Free(slot);
        }

        _events.Clear();
        _pending.Clear();
    }

    private int Start(Sequence sequence, Entity subject)
    {
        int slot = FindFreeSlot();
        _sequences[slot] = sequence;
        _subjects[slot] = subject;
        _times[slot] = 0;
        ReadOnlySpan<SequenceTrack> tracks = sequence.Tracks;
        if (_trackTargets[slot].Length < tracks.Length)
        {
            uint wanted = (uint)tracks.Length;
            int size = (int)BitOperations.RoundUpToPowerOf2(wanted);
            _trackTargets[slot] = new SequenceTarget?[size];
            _trackSubjects[slot] = new Entity[size];
        }

        SequenceTarget?[] targets = _trackTargets[slot];
        Entity[] subjects = _trackSubjects[slot];
        for (int t = 0; t < tracks.Length; t++)
        {
            SequenceTrack track = tracks[t];
            SequenceTarget? target = _targets.Find(track.Target);
            if (target is null)
            {
                _library.Warn(sequence.Path + ": a track aims at a value no one drives, so it is left out.");
            }

            targets[t] = target;
            subjects[t] = subject;
            if (!track.Subject.IsNone)
            {
                subjects[t] = _names.Find(track.Subject);
            }
        }

        _active[_count] = slot;
        _rows[slot] = _count;
        _count++;
        return slot;
    }

    // Sets every track's value at its own time for the play's time "after" and tells the marks in between into the list (none tells
    // none); from the start, a mark at the start itself is told too.
    private void Apply(int slot, float before, float after, bool fromStart, EventList<SequenceEvent>? told)
    {
        Sequence sequence = _sequences[slot]!;
        ReadOnlySpan<SequenceTrack> tracks = sequence.Tracks;
        SequenceTarget?[] targets = _trackTargets[slot];
        Entity[] subjects = _trackSubjects[slot];
        SequenceHandle play = new SequenceHandle(slot, _generations[slot]);
        for (int t = 0; t < tracks.Length; t++)
        {
            SequenceTarget? target = targets[t];
            if (target is null)
            {
                continue;
            }

            SequenceTrack track = tracks[t];
            Entity subject = subjects[t];
            float to = track.GetLocalTime(after);
            if (told is not null)
            {
                float from = track.GetLocalTime(before);
                ReadOnlySpan<SequenceMark> list = track.Marks;
                for (int m = 0; m < list.Length; m++)
                {
                    float at = list[m].Time;
                    bool passed = at > from || (fromStart && at >= from);
                    if (passed && at <= to)
                    {
                        target.Mark(subject, list[m].Mark);
                        SequenceEvent marked = new SequenceEvent(SequenceEventType.Marked, play, sequence, subject, list[m].Mark);
                        told.Add(in marked);
                    }
                }
            }

            if (track.Value.Count > 0)
            {
                float value = track.Value.Evaluate(to);
                target.Set(subject, value);
            }
        }
    }

    private int FindFreeSlot()
    {
        if (_freeCount > 0)
        {
            _freeCount--;
            return _free[_freeCount];
        }

        int free = _sequences.Length;
        int size = free * 2;
        Array.Resize(ref _sequences, size);
        Array.Resize(ref _subjects, size);
        Array.Resize(ref _times, size);
        Array.Resize(ref _generations, size);
        Array.Resize(ref _trackTargets, size);
        Array.Resize(ref _trackSubjects, size);
        Array.Resize(ref _active, size);
        Array.Resize(ref _rows, size);
        Array.Resize(ref _free, size);
        for (int slot = free; slot < size; slot++)
        {
            _generations[slot] = 1;
            _trackTargets[slot] = new SequenceTarget?[SlotTracks];
            _trackSubjects[slot] = new Entity[SlotTracks];
            _rows[slot] = -1;
        }

        for (int slot = size - 1; slot > free; slot--)
        {
            _free[_freeCount] = slot;
            _freeCount++;
        }

        return free;
    }

    private void Free(int slot)
    {
        _sequences[slot] = null;
        _generations[slot]++;
        if (_generations[slot] == 0)
        {
            _generations[slot] = 1;
        }

        int row = _rows[slot];
        int last = _count - 1;
        int moved = _active[last];
        _active[row] = moved;
        _rows[moved] = row;
        _rows[slot] = -1;
        _count--;
        _free[_freeCount] = slot;
        _freeCount++;
    }
}
