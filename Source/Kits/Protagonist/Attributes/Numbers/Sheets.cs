using System;
using System.Collections.Generic;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Events;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;
using Straylight.Framework.Texts;
using Straylight.Kits.Attributes.Modifiers;

namespace Straylight.Kits.Attributes.Numbers;

/// <summary>
/// Everybody's numbers and what changes them. A kept sheet is found by its person's id whether or not the person is in a scene, any
/// other by its entity. A change is worked out at once, so a number read is never old: the bases stay, and every value is made again
/// from them and the modifiers on the sheet, which is why taking a modifier away leaves nothing behind. A modifier asleep wakes as its
/// conditions come to hold, asked again after every change of its own sheet, and once a frame when anything conditions read moved.
/// Every change is told in the kit's event list.
/// </summary>
public sealed class Sheets
{
    /// <summary>How often the modifiers of one sheet may wake and sleep each other in one change.</summary>
    private const int MostPasses = 8;

    public readonly EventList<SheetEvent> Events;

    private readonly Game _game;
    private readonly AttributesKind _kind;
    private readonly LogCategory _log;
    private readonly List<Sheet> _all = new List<Sheet>();
    private readonly Dictionary<Tag, Sheet> _kept = new Dictionary<Tag, Sheet>();
    private AttributeDefinition[] _attributes = Array.Empty<AttributeDefinition>();
    private float[] _before = Array.Empty<float>();
    private double _nextEnd = AppliedModifier.Never;
    private bool _quiet;

    public Sheets(Game game, AttributesKind kind, EventList<SheetEvent> events)
    {
        _game = game;
        _kind = kind;
        _log = game.Engine.Log.Category("Attributes");
        Events = events;
    }

    /// <summary>Every attribute there is, each after those it is worked out from.</summary>
    public ReadOnlySpan<AttributeDefinition> Attributes
    {
        get
        {
            return _attributes;
        }
    }

    internal IReadOnlyList<Sheet> All
    {
        get
        {
            return _all;
        }
    }

    /// <summary>How many times a sheet was worked out since the game started, for a developer's page.</summary>
    internal long WorkedOut { get; private set; }

    /// <summary>The entity's sheet; null when it has none.</summary>
    public Sheet? Find(Entity entity)
    {
        return _kind.Get(entity);
    }

    /// <summary>The kept sheet of the person of the id, in a scene or not; null when there is none.</summary>
    public Sheet? Find(Tag person)
    {
        Sheet? sheet;
        _kept.TryGetValue(person, out sheet);
        return sheet;
    }

    /// <summary>A number for who the entity is, the same in every save and scene: a kept person's own, else the entity's id; 0 for none.</summary>
    public ulong GetKey(Entity entity)
    {
        if (entity.IsNone)
        {
            return 0;
        }

        Sheet? sheet = Find(entity);
        if (sheet is not null && sheet.IsKept)
        {
            return GetKey(sheet);
        }

        EntityId id = _game.Names.GetId(entity);
        return id.Value;
    }

    /// <summary>The same number for whose sheet it is, also while a kept person is in no scene.</summary>
    public ulong GetKey(Sheet sheet)
    {
        if (!sheet.IsKept)
        {
            return GetKey(sheet.Entity);
        }

        string name = _game.Tags.GetName(sheet.Definition!.Id);
        return RandomStreams.Hash(name);
    }

    /// <summary>The attribute of the id; null when the data has none.</summary>
    public AttributeDefinition? FindAttribute(Tag id)
    {
        AttributeDefinition? attribute;
        _game.Definitions.TryGet<AttributeDefinition>(id, out attribute);
        return attribute;
    }

    /// <summary>The standing modifiers that come from the source, such as what an item gives while it is worn.</summary>
    public void FindBySource(Tag source, List<ModifierDefinition> into)
    {
        ReadOnlySpan<ModifierDefinition> modifiers = _game.Definitions.All<ModifierDefinition>();
        for (int i = 0; i < modifiers.Length; i++)
        {
            if (modifiers[i].Source == source)
            {
                into.Add(modifiers[i]);
            }
        }
    }

    /// <summary>Adds to the attribute's base, inside its range; returns what was really added.</summary>
    public float Change(Sheet sheet, AttributeDefinition attribute, float amount)
    {
        float before = sheet.Bases[attribute.Slot];
        Set(sheet, attribute, before + amount);
        return sheet.Bases[attribute.Slot] - before;
    }

    /// <summary>Sets the attribute's base, inside its range; one worked out from others is left as it is, and told.</summary>
    public void Set(Sheet sheet, AttributeDefinition attribute, float value)
    {
        if (attribute.IsDerived)
        {
            _log.Write(LogLevel.Warning, "The attribute '" + _game.Tags.GetName(attribute.Id) + "' is worked out from others, so nothing sets or changes it.");
            return;
        }

        float most = sheet.GetMost(attribute);
        float cut = Math.Clamp(value, attribute.Least, most);
        if (cut == sheet.Bases[attribute.Slot] || float.IsNaN(cut))
        {
            return;
        }

        sheet.Bases[attribute.Slot] = cut;
        Settle(sheet, true);
    }

    /// <summary>
    /// Puts the modifier on the sheet, given by the source (none for nothing in particular), at the level, or, with none written,
    /// a level above the one it is on at from that source. Its end starts again. False when the sheet is full or the modifier stands.
    /// </summary>
    public bool Apply(Sheet sheet, ModifierDefinition modifier, Tag source, int level = 0)
    {
        if (modifier.Standing)
        {
            _log.Write(LogLevel.Warning, "The modifier '" + _game.Tags.GetName(modifier.Id) + "' stands on every kept sheet by itself, so nothing applies it.");
            return false;
        }

        return Put(sheet, modifier, source, level);
    }

    /// <summary>
    /// Takes modifiers off the sheet: the modifier the source gave, the modifier whatever gave it (no source), or everything the source
    /// gave (no modifier). Returns how many went.
    /// </summary>
    public int Remove(Sheet sheet, ModifierDefinition? modifier, Tag source)
    {
        int removed = 0;
        for (int i = sheet.Count - 1; i >= 0; i--)
        {
            ref AppliedModifier item = ref sheet.Items[i];
            bool wanted = (modifier is null || item.Definition == modifier) && (source.IsNone || item.Source == source);
            if (wanted && !item.Definition.Standing && !(modifier is null && source.IsNone))
            {
                TakeOff(sheet, i);
                removed++;
            }
        }

        if (removed > 0)
        {
            Settle(sheet, true);
        }

        return removed;
    }

    /// <summary>
    /// Whether the person can choose the modifier, as a perk, or its next level: what it requires holds, and none of the lines by which
    /// it takes from a number, such as a point spent, would put that below its least. <paramref name="needs"/> says what is lacking when not.
    /// </summary>
    public bool CanTake(Sheet sheet, ModifierDefinition modifier, out LocalizedText needs)
    {
        needs = LocalizedText.Empty;
        int level = sheet.GetLevel(modifier);
        if (level >= modifier.Levels || modifier.Standing)
        {
            needs = AttributeTexts.Taken;
            return false;
        }

        RuleContext context = CreateContext(sheet);
        if (!modifier.Requires.CanTry(in context, _game.Rules.Checks, out needs))
        {
            return false;
        }

        ModifierLine[] lines = modifier.Lines;
        for (int i = 0; i < lines.Length; i++)
        {
            AttributeDefinition? attribute = lines[i].Attribute.Value;
            if (attribute is null || lines[i].Op != ModifierOpType.Add)
            {
                continue;
            }

            float taken = lines[i].Value;
            if (level > 0)
            {
                taken = lines[i].PerLevel;
            }

            if (taken < 0 && sheet.Get(attribute) + taken < attribute.Least)
            {
                needs = attribute.Name;
                return false;
            }
        }

        return true;
    }

    /// <summary>Puts a modifier the person chose on the sheet, or its next level; false when <see cref="CanTake"/> says no.</summary>
    public bool Take(Sheet sheet, ModifierDefinition modifier)
    {
        LocalizedText needs;
        if (!CanTake(sheet, modifier, out needs))
        {
            return false;
        }

        // One the sheet started with goes on from there, rather than standing on it twice.
        Tag source = Tag.None;
        int at = sheet.FindHighest(modifier);
        if (at >= 0)
        {
            source = sheet.Items[at].Source;
        }

        return Put(sheet, modifier, source, 0);
    }

    /// <summary>Tells the sheet something its person did or went through, such as a rest, which ends the modifiers that wait for it or for a branch above it.</summary>
    public void Tell(Sheet sheet, Tag personEvent)
    {
        AddEvent(SheetEventType.Told, sheet, personEvent, Tag.None, 0, 0);
        bool ended = false;
        for (int i = sheet.Count - 1; i >= 0; i--)
        {
            Tag endsOn = sheet.Items[i].Definition.EndsOn;
            if (!endsOn.IsNone && _game.Tags.IsA(personEvent, endsOn))
            {
                TakeOff(sheet, i);
                ended = true;
            }
        }

        if (ended)
        {
            Settle(sheet, true);
        }
    }

    /// <summary>A rolled check counted the attribute: each modifier with uses whose line counts in it is used once, and ends with its last.</summary>
    internal void Spend(Sheet sheet, AttributeDefinition attribute)
    {
        bool ended = false;
        for (int i = sheet.Count - 1; i >= 0; i--)
        {
            ref AppliedModifier item = ref sheet.Items[i];
            if (item.UsesLeft == 0 || !Counts(in item, attribute))
            {
                continue;
            }

            item.UsesLeft--;
            if (item.UsesLeft == 0)
            {
                TakeOff(sheet, i);
                ended = true;
            }
        }

        if (ended)
        {
            Settle(sheet, true);
        }
    }

    /// <summary>Once a frame: ends what the world's clock ended, and asks the sleeping and the waking again when what conditions read moved.</summary>
    internal void Update(bool moved)
    {
        double now = _game.Clock.TotalHours;
        if (now >= _nextEnd)
        {
            EndTimed(now);
        }

        if (!moved)
        {
            return;
        }

        for (int i = 0; i < _all.Count; i++)
        {
            if (_all[i].Sleeps)
            {
                Settle(_all[i], false);
            }
        }
    }

    /// <summary>The data is read: every attribute is given its place, and every kept person a sheet.</summary>
    internal void Start()
    {
        ReadOnlySpan<AttributeDefinition> read = _game.Definitions.All<AttributeDefinition>();
        List<AttributeDefinition> placed = new List<AttributeDefinition>(read.Length);
        List<AttributeDefinition> open = new List<AttributeDefinition>();
        for (int i = 0; i < read.Length; i++)
        {
            Place(read[i], placed, open);
        }

        _attributes = placed.ToArray();
        _before = new float[_attributes.Length];
        ReadOnlySpan<SheetDefinition> definitions = _game.Definitions.All<SheetDefinition>();
        for (int i = 0; i < definitions.Length; i++)
        {
            if (definitions[i].Kept)
            {
                Sheet sheet = Make(definitions[i]);
                Lay(sheet);
                _kept.Add(definitions[i].Id, sheet);
            }
        }
    }

    /// <summary>A sheet with every number at its start and nothing on it yet; <see cref="Lay"/> puts on what it starts with.</summary>
    internal Sheet Make(SheetDefinition? definition)
    {
        Sheet sheet = new Sheet(definition, _attributes.Length);
        for (int i = 0; i < _attributes.Length; i++)
        {
            sheet.Starts[i] = GetStart(definition, _attributes[i]);
        }

        _all.Add(sheet);
        return sheet;
    }

    /// <summary>What a sheet of the definition starts the attribute with.</summary>
    internal static float GetStart(SheetDefinition? definition, AttributeDefinition attribute)
    {
        if (definition is not null)
        {
            for (int i = 0; i < definition.Values.Length; i++)
            {
                if (definition.Values[i].Attribute.Value == attribute)
                {
                    return definition.Values[i].Value;
                }
            }
        }

        return attribute.Start;
    }

    /// <summary>The sheet as a new game starts it: its bases, the standing modifiers of a kept one, and those its definition names.</summary>
    internal void Lay(Sheet sheet)
    {
        bool quiet = _quiet;
        _quiet = true;
        Clear(sheet);
        PutStanding(sheet);
        SheetDefinition? definition = sheet.Definition;
        if (definition is not null)
        {
            for (int i = 0; i < definition.Modifiers.Length; i++)
            {
                ModifierDefinition? modifier = definition.Modifiers[i].Value;
                if (modifier is not null && !(definition.Kept && modifier.Standing))
                {
                    Put(sheet, modifier, definition.Id, 0);
                }
            }
        }

        Settle(sheet, true);
        _quiet = quiet;
    }

    /// <summary>One more modifier, or level of it, a sheet starts with, given by nothing in particular.</summary>
    internal void PutQuietly(Sheet sheet, ModifierDefinition modifier)
    {
        bool quiet = _quiet;
        _quiet = true;
        Put(sheet, modifier, Tag.None, 0);
        _quiet = quiet;
    }

    internal void TellKept(Tag personEvent)
    {
        foreach (Sheet sheet in _kept.Values)
        {
            Tell(sheet, personEvent);
        }
    }

    /// <summary>A new game: every kept sheet starts again.</summary>
    internal void Reset()
    {
        foreach (Sheet sheet in _kept.Values)
        {
            Lay(sheet);
        }
    }

    internal void Drop(Sheet sheet)
    {
        Unbind(sheet);
        if (!sheet.IsKept)
        {
            _all.Remove(sheet);
        }
    }

    /// <summary>The person is in a scene now: the entity carries what the awake modifiers give. False when another living entity has the sheet.</summary>
    internal bool Bind(Sheet sheet, Entity entity)
    {
        if (sheet.Entity == entity)
        {
            return true;
        }

        if (_game.Entities.IsAlive(sheet.Entity))
        {
            return false;
        }

        sheet.Entity = entity;
        for (int i = 0; i < sheet.Count; i++)
        {
            if (sheet.Items[i].IsAwake)
            {
                GiveTags(sheet, sheet.Items[i].Definition, true);
            }
        }

        bool quiet = _quiet;
        _quiet = true;
        Settle(sheet, false);
        _quiet = quiet;
        return true;
    }

    internal void Unbind(Sheet sheet)
    {
        for (int i = 0; i < sheet.Count; i++)
        {
            if (sheet.Items[i].IsAwake)
            {
                GiveTags(sheet, sheet.Items[i].Definition, false);
            }
        }

        sheet.Entity = Entity.None;
    }

    /// <summary>What play changed of a sheet: the bases away from their start, and the modifiers on it.</summary>
    internal void Save(Sheet sheet, SaveWriter writer)
    {
        int changed = 0;
        for (int i = 0; i < _attributes.Length; i++)
        {
            if (sheet.Bases[i] != sheet.Starts[i])
            {
                changed++;
            }
        }

        writer.Write(changed);
        for (int i = 0; i < _attributes.Length; i++)
        {
            if (sheet.Bases[i] != sheet.Starts[i])
            {
                writer.Write(_attributes[i].Id);
                writer.Write(sheet.Bases[i]);
            }
        }

        writer.Write(sheet.Count);
        for (int i = 0; i < sheet.Count; i++)
        {
            ref AppliedModifier item = ref sheet.Items[i];
            writer.Write(item.Definition.Id);
            writer.Write(item.Source);
            writer.Write(item.Level);
            writer.Write(item.UsesLeft);
            writer.Write(item.EndsAtHour);
            writer.Write(item.IsAwake);
            writer.Write(item.AwakeLines);
        }
    }

    /// <summary>Lays what <see cref="Save"/> wrote over the sheet, or reads past it for a sheet that is no more; what the data no longer has is told and left out.</summary>
    internal void Load(Sheet? sheet, ref SaveReader reader)
    {
        bool quiet = _quiet;
        _quiet = true;
        if (sheet is not null)
        {
            Clear(sheet);
        }

        int bases = reader.ReadCount(8);
        for (int i = 0; i < bases; i++)
        {
            Tag id = reader.ReadTag();
            float value = reader.ReadNumber();
            AttributeDefinition? attribute = FindAttribute(id);
            if (attribute is null)
            {
                _log.Write(LogLevel.Warning, "The save keeps an attribute the data no longer has; it is left out.");
            }
            else if (sheet is not null)
            {
                sheet.Bases[attribute.Slot] = value;
            }
        }

        int count = reader.ReadCount(8);
        for (int i = 0; i < count; i++)
        {
            AppliedModifier item = default;
            Tag id = reader.ReadTag();
            item.Source = reader.ReadTag();
            item.Level = reader.ReadInt();
            item.UsesLeft = reader.ReadInt();
            item.EndsAtHour = reader.ReadDouble();
            bool awake = reader.ReadBool();
            item.AwakeLines = reader.ReadInt();
            ModifierDefinition? modifier;
            if (!_game.Definitions.TryGet<ModifierDefinition>(id, out modifier))
            {
                _log.Write(LogLevel.Warning, "The save keeps a modifier the data no longer has; it is left out.");
            }
            else if (sheet is not null && sheet.Count < Sheet.MostModifiers)
            {
                item.Definition = modifier!;
                item.Level = Math.Clamp(item.Level, 1, modifier!.Levels);
                Add(sheet, in item);
                SetAwake(sheet, ref sheet.Items[sheet.Count - 1], awake);
            }
        }

        if (sheet is not null)
        {
            PutStanding(sheet);
            Settle(sheet, true);
        }

        _quiet = quiet;
    }

    private static bool Counts(in AppliedModifier item, AttributeDefinition attribute)
    {
        ModifierLine[] lines = item.Definition.Lines;
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].Attribute.Value == attribute && item.IsLineAwake(i))
            {
                return true;
            }
        }

        return false;
    }

    // After everything it reads; one found again before it was placed reads itself, and the part that asks for it is left out.
    private void Place(AttributeDefinition attribute, List<AttributeDefinition> placed, List<AttributeDefinition> open)
    {
        if (attribute.Slot != AttributeDefinition.Unplaced)
        {
            return;
        }

        open.Add(attribute);
        for (int i = attribute.From.Length - 1; i >= 0; i--)
        {
            AttributeDefinition? from = attribute.From[i].Attribute.Value;
            if (from is not null && !TryPlaceRead(attribute, from, placed, open))
            {
                attribute.From[i].Attribute = new DefinitionRef<AttributeDefinition>();
            }
        }

        AttributeDefinition? most = attribute.MostFrom.Value;
        if (most is not null && !TryPlaceRead(attribute, most, placed, open))
        {
            attribute.MostFrom = new DefinitionRef<AttributeDefinition>();
        }

        open.Remove(attribute);
        attribute.Slot = placed.Count;
        placed.Add(attribute);
    }

    private bool TryPlaceRead(AttributeDefinition attribute, AttributeDefinition read, List<AttributeDefinition> placed, List<AttributeDefinition> open)
    {
        if (open.Contains(read))
        {
            _log.Write(LogLevel.Warning, "The attribute '" + _game.Tags.GetName(attribute.Id) + "' is worked out from itself through '" + _game.Tags.GetName(read.Id) + "', which is left out of it.");
            return false;
        }

        Place(read, placed, open);
        return true;
    }

    private void Clear(Sheet sheet)
    {
        for (int i = sheet.Count - 1; i >= 0; i--)
        {
            TakeOff(sheet, i);
        }

        Array.Copy(sheet.Starts, sheet.Bases, sheet.Starts.Length);
    }

    private void PutStanding(Sheet sheet)
    {
        if (!sheet.IsKept)
        {
            return;
        }

        ReadOnlySpan<ModifierDefinition> modifiers = _game.Definitions.All<ModifierDefinition>();
        for (int i = 0; i < modifiers.Length; i++)
        {
            if (modifiers[i].Standing && sheet.Find(modifiers[i], modifiers[i].Source) < 0)
            {
                Put(sheet, modifiers[i], modifiers[i].Source, 0);
            }
        }
    }

    private bool Put(Sheet sheet, ModifierDefinition modifier, Tag source, int level)
    {
        int at = sheet.Find(modifier, source);
        int before = 0;
        if (at >= 0)
        {
            before = sheet.Items[at].Level;
        }
        else if (sheet.Count == Sheet.MostModifiers)
        {
            _log.Write(LogLevel.Warning, "The modifier '" + _game.Tags.GetName(modifier.Id) + "' is not applied: a sheet holds " + Sheet.MostModifiers + ".");
            return false;
        }
        else
        {
            AppliedModifier item = default;
            item.Definition = modifier;
            item.Source = source;
            item.EndsAtHour = AppliedModifier.Never;
            at = sheet.Count;
            Add(sheet, in item);
        }

        ref AppliedModifier put = ref sheet.Items[at];
        put.Level = before + 1;
        if (level > 0)
        {
            put.Level = level;
        }

        put.Level = Math.Min(put.Level, modifier.Levels);
        put.UsesLeft = modifier.Uses;
        put.EndsAtHour = AppliedModifier.Never;
        if (modifier.Hours > 0)
        {
            put.EndsAtHour = _game.Clock.TotalHours + modifier.Hours;
            _nextEnd = Math.Min(_nextEnd, put.EndsAtHour);
        }

        if (before == 0)
        {
            RuleContext context = CreateContext(sheet);
            bool quiet = _quiet;
            _quiet = true;
            Ask(sheet, ref put, in context);
            _quiet = quiet;
            AddEvent(SheetEventType.Applied, sheet, modifier.Id, source, 0, put.Level);
        }
        else if (put.Level != before)
        {
            AddEvent(SheetEventType.LevelChanged, sheet, modifier.Id, source, before, put.Level);
        }

        _game.RuleChanges.Move();
        Settle(sheet, true);
        return true;
    }

    private void Add(Sheet sheet, in AppliedModifier item)
    {
        if (sheet.Count == sheet.Items.Length)
        {
            Array.Resize(ref sheet.Items, sheet.Count * 2);
        }

        sheet.Items[sheet.Count] = item;
        sheet.Count++;
        sheet.Sleeps |= item.Definition.Sleeps;
        _nextEnd = Math.Min(_nextEnd, item.EndsAtHour);
    }

    private void TakeOff(Sheet sheet, int at)
    {
        AppliedModifier item = sheet.Items[at];
        if (item.IsAwake)
        {
            GiveTags(sheet, item.Definition, false);
        }

        sheet.Count--;
        Array.Copy(sheet.Items, at + 1, sheet.Items, at, sheet.Count - at);
        sheet.Items[sheet.Count] = default;
        sheet.Sleeps = false;
        for (int i = 0; i < sheet.Count; i++)
        {
            sheet.Sleeps |= sheet.Items[i].Definition.Sleeps;
        }

        AddEvent(SheetEventType.Removed, sheet, item.Definition.Id, item.Source, item.Level, 0);
        _game.RuleChanges.Move();
    }

    private void EndTimed(double now)
    {
        _nextEnd = AppliedModifier.Never;
        for (int s = 0; s < _all.Count; s++)
        {
            Sheet sheet = _all[s];
            bool ended = false;
            for (int i = sheet.Count - 1; i >= 0; i--)
            {
                double end = sheet.Items[i].EndsAtHour;
                if (now >= end)
                {
                    TakeOff(sheet, i);
                    ended = true;
                }
                else
                {
                    _nextEnd = Math.Min(_nextEnd, end);
                }
            }

            if (ended)
            {
                Settle(sheet, true);
            }
        }
    }

    // Works the sheet out, when it changed or a modifier woke or slept, until nothing on it moves any more, and tells what moved.
    private void Settle(Sheet sheet, bool changed)
    {
        Array.Copy(sheet.Values, _before, _before.Length);
        bool ask = sheet.Sleeps && !sheet.Entity.IsNone;
        bool settled = false;
        for (int pass = 0; pass < MostPasses && !settled; pass++)
        {
            bool woke = ask && AskAll(sheet);
            bool moved = false;
            if (changed || woke)
            {
                moved = WorkOutAll(sheet);
                changed = false;
            }

            settled = !ask || (!woke && !moved);
        }

        if (!settled && !sheet.IsRestless)
        {
            sheet.IsRestless = true;
            string name = "an entity's";
            if (sheet.Definition is not null)
            {
                name = "'" + _game.Tags.GetName(sheet.Definition.Id) + "'";
            }

            _log.Write(LogLevel.Warning, "The modifiers of the sheet " + name + " wake and sleep each other without end, such as one that takes away what it waits for.");
        }

        bool told = false;
        for (int i = 0; i < _attributes.Length; i++)
        {
            if (sheet.Values[i] != _before[i])
            {
                AddEvent(SheetEventType.NumberChanged, sheet, _attributes[i].Id, Tag.None, _before[i], sheet.Values[i]);
                told = true;
            }
        }

        if (told)
        {
            _game.RuleChanges.Move();
        }
    }

    private bool WorkOutAll(Sheet sheet)
    {
        WorkedOut++;
        bool moved = false;
        for (int i = 0; i < _attributes.Length; i++)
        {
            float value = SheetMath.WorkOut(sheet, _attributes[i], null);
            moved |= value != sheet.Values[i];
            sheet.Values[i] = value;
        }

        return moved;
    }

    private bool AskAll(Sheet sheet)
    {
        RuleContext context = CreateContext(sheet);
        bool changed = false;
        for (int i = 0; i < sheet.Count; i++)
        {
            if (sheet.Items[i].Definition.Sleeps)
            {
                changed |= Ask(sheet, ref sheet.Items[i], in context);
            }
        }

        return changed;
    }

    // Asks the conditions of a modifier and its lines; whether that woke or put to sleep any of it.
    private bool Ask(Sheet sheet, ref AppliedModifier item, in RuleContext context)
    {
        ModifierLine[] lines = item.Definition.Lines;
        int awakeLines = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].While.Evaluate(in context))
            {
                awakeLines |= 1 << i;
            }
        }

        bool changed = awakeLines != item.AwakeLines;
        item.AwakeLines = awakeLines;
        bool awake = item.Definition.While.Evaluate(in context);
        if (awake == item.IsAwake)
        {
            return changed;
        }

        SetAwake(sheet, ref item, awake);
        SheetEventType type = SheetEventType.Slept;
        if (awake)
        {
            type = SheetEventType.Woke;
        }

        AddEvent(type, sheet, item.Definition.Id, item.Source, 0, item.Level);
        _game.RuleChanges.Move();
        return true;
    }

    private void SetAwake(Sheet sheet, ref AppliedModifier item, bool awake)
    {
        if (item.IsAwake != awake)
        {
            item.IsAwake = awake;
            GiveTags(sheet, item.Definition, awake);
        }
    }

    // Held, as no save need keep what the sheet, which is saved, gives again.
    private void GiveTags(Sheet sheet, ModifierDefinition modifier, bool give)
    {
        if (sheet.Entity.IsNone)
        {
            return;
        }

        Tag[] tags = modifier.Tags;
        for (int i = 0; i < tags.Length; i++)
        {
            if (give)
            {
                _game.EntityTags.Hold(sheet.Entity, tags[i]);
            }
            else
            {
                _game.EntityTags.LetGo(sheet.Entity, tags[i]);
            }
        }
    }

    private RuleContext CreateContext(Sheet sheet)
    {
        return new RuleContext(sheet.Entity, sheet.Entity, _game.Facts, _game.EntityTags, _game.Entities);
    }

    private void AddEvent(SheetEventType type, Sheet sheet, Tag subject, Tag source, float old, float now)
    {
        if (_quiet)
        {
            return;
        }

        SheetEvent change = new SheetEvent();
        change.Type = type;
        change.Sheet = sheet;
        change.Entity = sheet.Entity;
        change.Subject = subject;
        change.Source = source;
        change.Old = old;
        change.New = now;
        Events.Add(in change);
    }
}
