using System;
using System.Collections.Generic;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Events;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;
using Straylight.Kits.Attributes.Modifiers;
using Straylight.Kits.Attributes.Numbers;

namespace Straylight.Kits.Attributes.Rolls;

/// <summary>
/// The checks requirements and rules ask: the instigator rolls, the target is what it is rolled at. The dice of a try come from the
/// game's seed, the check, the two and the try's number alone, and saves keep how each went, so loading a save never rolls again;
/// what was rolled is asked again only as the check's <c>again</c> allows. A check with no dice is a threshold: nothing is rolled or
/// kept, and it stands as the numbers do.
/// </summary>
public sealed class Checks : CheckRoller
{
    public readonly EventList<CheckEvent> Events;

    private readonly Game _game;
    private readonly Sheets _sheets;
    private readonly LogCategory _log;
    private readonly Dictionary<CheckKey, CheckRecord> _records = new Dictionary<CheckKey, CheckRecord>();
    private readonly HashSet<Tag> _told = new HashSet<Tag>();

    public Checks(Game game, Sheets sheets, EventList<CheckEvent> events)
    {
        _game = game;
        _sheets = sheets;
        _log = game.Engine.Log.Category("Attributes");
        Events = events;
    }

    /// <summary>How many tries at a thing are remembered.</summary>
    internal int Count
    {
        get
        {
            return _records.Count;
        }
    }

    /// <summary>The check of the id; null, and told once, when the data has none.</summary>
    public CheckDefinition? Find(Tag id)
    {
        CheckDefinition? check;
        if (!_game.Definitions.TryGet<CheckDefinition>(id, out check) && _told.Add(id))
        {
            _log.Write(LogLevel.Warning, "A requirement names the check '" + _game.Tags.GetName(id) + "', which the data has not, so it stays shut.");
        }

        return check;
    }

    public override bool CanTry(Tag check, in RuleContext context)
    {
        CheckDefinition? definition = Find(check);
        return definition is not null && CanTry(definition, in context);
    }

    public override bool Roll(Tag check, in RuleContext context)
    {
        CheckDefinition? definition = Find(check);
        if (definition is null)
        {
            return false;
        }

        CheckResult result = Roll(definition, in context);
        return result.Passed;
    }

    /// <summary>Whether it is not shut by a failure kept from before.</summary>
    public bool CanTry(CheckDefinition check, in RuleContext context)
    {
        Sheet? sheet = _sheets.Find(context.Instigator);
        if (sheet is null)
        {
            return false;
        }

        CheckRecord record = GetRecord(check, in context);
        if (check.Dice == 0 || record.State != CheckStateType.Failed || check.Again == CheckAgainType.Always)
        {
            return true;
        }

        int advantage;
        float margin = GetNumber(check, sheet, in context, out advantage) - GetDifficulty(check, in context);
        return check.Again == CheckAgainType.Better && margin > record.MarginAtFailure;
    }

    /// <summary>Rolls the check, or gives the outcome kept from before. Whoever has no sheet fails it, and is told.</summary>
    public CheckResult Roll(CheckDefinition check, in RuleContext context)
    {
        CheckResult result = default;
        Sheet? sheet = _sheets.Find(context.Instigator);
        if (sheet is null)
        {
            string name = _game.Names.GetName(context.Instigator);
            _log.Write(LogLevel.Warning, "'" + name + "' has no sheet, so the check '" + _game.Tags.GetName(check.Id) + "' fails.");
            return result;
        }

        int advantage;
        float number = GetNumber(check, sheet, in context, out advantage);
        result.Total = number;
        result.Difficulty = GetDifficulty(check, in context);
        if (check.Dice == 0)
        {
            result.Passed = result.Total >= result.Difficulty;
            return result;
        }

        CheckKey key = GetKey(check, in context);
        CheckRecord record;
        _records.TryGetValue(key, out record);
        bool isKept = record.State == CheckStateType.Passed && check.Again != CheckAgainType.Always;
        if (isKept || !CanTry(check, in context))
        {
            result.Passed = isKept;
            result.WasKept = true;
            result.Attempt = record.Attempts;
            return result;
        }

        record.Attempts++;
        result.Attempt = record.Attempts;
        EntityId occasion = new EntityId(key.Roller).Combine(new EntityId(key.Subject)).Combine(new EntityId((ulong)record.Attempts));
        SeededRandom random = _game.Random.Make(check.Id, occasion.Value);
        result.Dice = CheckDice.Roll(ref random, check.Dice, check.Sides, advantage);
        result.Total = number + result.Dice;
        result.Passed = CheckDice.Passes(result.Dice, check.Dice, check.Sides, result.Difficulty - number, check.Extremes);
        record.State = CheckStateType.Passed;
        if (!result.Passed)
        {
            record.State = CheckStateType.Failed;
            record.MarginAtFailure = number - result.Difficulty;
        }

        _records[key] = record;
        CheckEvent rolled = new CheckEvent();
        rolled.Check = check.Id;
        rolled.Roller = context.Instigator;
        rolled.Subject = context.Target;
        rolled.Result = result;
        Events.Add(in rolled);
        if (check.Attribute.Value is not null)
        {
            _sheets.Spend(sheet, check.Attribute.Value);
        }

        _game.RuleChanges.Move();
        return result;
    }

    /// <summary>The exact chance to pass now, from 0 to 1; 0 or 1 for a threshold.</summary>
    public float GetOdds(CheckDefinition check, in RuleContext context)
    {
        Sheet? sheet = _sheets.Find(context.Instigator);
        if (sheet is null)
        {
            return 0;
        }

        int advantage;
        float needed = GetDifficulty(check, in context) - GetNumber(check, sheet, in context, out advantage);
        if (check.Dice > 0)
        {
            return CheckDice.GetChance(check.Dice, check.Sides, needed, check.Extremes, advantage);
        }

        if (needed <= 0)
        {
            return 1;
        }

        return 0;
    }

    public CheckStateType GetState(CheckDefinition check, in RuleContext context)
    {
        CheckRecord record = GetRecord(check, in context);
        return record.State;
    }

    /// <summary>Whether the number and the bonuses alone reach the difficulty, whatever dice the check has.</summary>
    public bool Reaches(CheckDefinition check, in RuleContext context)
    {
        Sheet? sheet = _sheets.Find(context.Instigator);
        int advantage;
        return sheet is not null && GetNumber(check, sheet, in context, out advantage) >= GetDifficulty(check, in context);
    }

    /// <summary>What the roller brings, whose counted lines and the dice make the total: the attribute and every bonus, asleep while its conditions fail.</summary>
    public void Explain(CheckDefinition check, in RuleContext context, List<BreakdownLine> into)
    {
        Sheet? sheet = _sheets.Find(context.Instigator);
        AttributeDefinition? attribute = check.Attribute.Value;
        if (sheet is not null && attribute is not null)
        {
            BreakdownLine line = new BreakdownLine(attribute.Name, ModifierOpType.Add, sheet.Get(attribute));
            into.Add(line);
        }

        for (int i = 0; i < check.Bonuses.Length; i++)
        {
            CheckBonus bonus = check.Bonuses[i];
            BreakdownLine line = new BreakdownLine(bonus.Name, ModifierOpType.Add, bonus.Value);
            line.Advantage = bonus.Advantage;
            if (!bonus.Conditions.Evaluate(in context))
            {
                line.State = BreakdownStateType.Asleep;
            }

            into.Add(line);
        }
    }

    /// <summary>What the roller must reach: the check's own difficulty and what the target adds to it.</summary>
    public void ExplainDifficulty(CheckDefinition check, in RuleContext context, List<BreakdownLine> into)
    {
        BreakdownLine own = new BreakdownLine(AttributeTexts.Difficulty, ModifierOpType.Add, check.Difficulty);
        into.Add(own);
        AttributeDefinition? against = check.Against.Value;
        Sheet? target = _sheets.Find(context.Target);
        if (against is not null && target is not null)
        {
            BreakdownLine line = new BreakdownLine(against.Name, ModifierOpType.Add, target.Get(against));
            into.Add(line);
        }
    }

    /// <summary>Opens the check again as if it was never tried, but for its count, so the next try has dice of its own.</summary>
    public void Forget(CheckDefinition check, in RuleContext context)
    {
        CheckKey key = GetKey(check, in context);
        CheckRecord record;
        if (_records.TryGetValue(key, out record))
        {
            record.State = CheckStateType.Untried;
            _records[key] = record;
            _game.RuleChanges.Move();
        }
    }

    internal void Reset()
    {
        _records.Clear();
    }

    internal void Save(SaveWriter writer)
    {
        writer.Write(_records.Count);
        foreach (KeyValuePair<CheckKey, CheckRecord> pair in _records)
        {
            writer.Write(pair.Key.Check);
            writer.Write(pair.Key.Roller);
            writer.Write(pair.Key.Subject);
            writer.Write(pair.Value.Attempts);
            writer.Write((byte)pair.Value.State);
            writer.Write(pair.Value.MarginAtFailure);
        }
    }

    internal void Load(ref SaveReader reader)
    {
        _records.Clear();
        int count = reader.ReadCount(29);
        for (int i = 0; i < count; i++)
        {
            Tag check = reader.ReadTag();
            ulong roller = reader.ReadLong();
            ulong subject = reader.ReadLong();
            CheckRecord record = default;
            record.Attempts = reader.ReadInt();
            record.State = (CheckStateType)reader.ReadByte();
            record.MarginAtFailure = reader.ReadNumber();
            if (!check.IsNone)
            {
                _records[new CheckKey(check, roller, subject)] = record;
            }
        }
    }

    private CheckRecord GetRecord(CheckDefinition check, in RuleContext context)
    {
        CheckKey key = GetKey(check, in context);
        CheckRecord record;
        _records.TryGetValue(key, out record);
        return record;
    }

    private CheckKey GetKey(CheckDefinition check, in RuleContext context)
    {
        ulong roller = GetKey(context.Instigator);
        ulong subject = GetKey(context.Target);
        return new CheckKey(check.Id, roller, subject);
    }

    private ulong GetKey(Entity entity)
    {
        if (entity.IsNone)
        {
            return 0;
        }

        Sheet? sheet = _sheets.Find(entity);
        if (sheet is not null && sheet.IsKept)
        {
            string name = _game.Tags.GetName(sheet.Definition!.Id);
            return RandomStreams.Hash(name);
        }

        EntityId id = _game.Names.GetId(entity);
        return id.Value;
    }

    // The roller's number and the bonuses that hold.
    private static float GetNumber(CheckDefinition check, Sheet sheet, in RuleContext context, out int advantage)
    {
        float number = 0;
        if (check.Attribute.Value is not null)
        {
            number = sheet.Get(check.Attribute.Value);
        }

        int sum = 0;
        for (int i = 0; i < check.Bonuses.Length; i++)
        {
            CheckBonus bonus = check.Bonuses[i];
            if (bonus.Conditions.Evaluate(in context))
            {
                number += bonus.Value;
                sum += bonus.Advantage;
            }
        }

        advantage = Math.Clamp(sum, -1, 1);
        return number;
    }

    private float GetDifficulty(CheckDefinition check, in RuleContext context)
    {
        AttributeDefinition? against = check.Against.Value;
        if (against is null)
        {
            return check.Difficulty;
        }

        Sheet? target = _sheets.Find(context.Target);
        if (target is null)
        {
            return check.Difficulty;
        }

        return check.Difficulty + target.Get(against);
    }
}
