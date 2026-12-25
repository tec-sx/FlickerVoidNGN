using System;
using System.Collections.Generic;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;
using Straylight.Kits.Attributes.Modifiers;

namespace Straylight.Kits.Attributes.Numbers;

/// <summary>
/// The value of an attribute: its base, or its terms when it is worked out from others, plus every line that adds, times every line
/// that multiplies, unless a line sets it, then cut to its range and made whole. The one method gives the value and, asked for them,
/// the lines it came from, so the breakdown a player reads can't differ from the number.
/// </summary>
internal static class SheetMath
{
    public static float WorkOut(Sheet sheet, AttributeDefinition attribute, List<BreakdownLine>? lines)
    {
        int first = 0;
        if (lines is not null)
        {
            first = lines.Count;
        }

        float sum = SumBase(sheet, attribute, lines);
        float product = 1;
        float set = 0;
        int setAt = -1;
        bool isSet = false;
        for (int i = 0; i < sheet.Count; i++)
        {
            ref AppliedModifier item = ref sheet.Items[i];
            ModifierLine[] all = item.Definition.Lines;
            for (int l = 0; l < all.Length; l++)
            {
                if (all[l].Attribute.Value != attribute)
                {
                    continue;
                }

                float value = all[l].GetValue(item.Level);
                BreakdownStateType state = GetState(sheet, i, l, value);
                if (state == BreakdownStateType.Counted)
                {
                    switch (all[l].Op)
                    {
                        case ModifierOpType.Add:
                            sum += value;
                            break;
                        case ModifierOpType.Times:
                            product *= value;
                            break;
                        default:
                            set = value;
                            isSet = true;
                            break;
                    }
                }

                if (lines is null)
                {
                    continue;
                }

                if (state == BreakdownStateType.Counted && all[l].Op == ModifierOpType.Set)
                {
                    setAt = lines.Count;
                }

                BreakdownLine line = new BreakdownLine(item.Definition.Name, all[l].Op, value);
                line.Modifier = item.Definition;
                line.Source = item.Source;
                line.State = state;
                lines.Add(line);
            }
        }

        float result = sum * product;
        if (isSet)
        {
            result = set;
            Override(lines, first, setAt);
        }

        return Finish(sheet, attribute, result, lines);
    }

    private static float SumBase(Sheet sheet, AttributeDefinition attribute, List<BreakdownLine>? lines)
    {
        if (!attribute.IsDerived)
        {
            float start = sheet.Bases[attribute.Slot];
            Add(lines, AttributeTexts.Base, ModifierOpType.Add, start);
            return start;
        }

        float sum = attribute.Offset;
        if (sum != 0)
        {
            Add(lines, AttributeTexts.Base, ModifierOpType.Add, sum);
        }

        for (int i = 0; i < attribute.From.Length; i++)
        {
            AttributeTerm term = attribute.From[i];
            AttributeDefinition? from = term.Attribute.Value;
            if (from is null)
            {
                continue;
            }

            float part = term.Times * sheet.Values[from.Slot];
            sum += part;
            Add(lines, from.Name, ModifierOpType.Add, part);
        }

        return sum;
    }

    private static float Finish(Sheet sheet, AttributeDefinition attribute, float value, List<BreakdownLine>? lines)
    {
        float result = value;
        float most = sheet.GetMost(attribute);
        if (result > most)
        {
            result = most;
            Add(lines, AttributeTexts.Most, ModifierOpType.Set, result);
        }
        else if (result < attribute.Least)
        {
            result = attribute.Least;
            Add(lines, AttributeTexts.Least, ModifierOpType.Set, result);
        }

        float rounded = Round(result, attribute.Rounding);
        if (rounded != result)
        {
            Add(lines, AttributeTexts.Rounded, ModifierOpType.Set, rounded);
        }

        return rounded;
    }

    public static float Round(float value, RoundingType rounding)
    {
        switch (rounding)
        {
            case RoundingType.Nearest:
                return MathF.Round(value, MidpointRounding.AwayFromZero);
            case RoundingType.Down:
                return MathF.Floor(value);
            case RoundingType.Up:
                return MathF.Ceiling(value);
            default:
                return value;
        }
    }

    private static BreakdownStateType GetState(Sheet sheet, int item, int line, float value)
    {
        ref AppliedModifier applied = ref sheet.Items[item];
        if (!applied.IsLineAwake(line))
        {
            return BreakdownStateType.Asleep;
        }

        if (!applied.Definition.Group.IsNone && IsOutdone(sheet, item, line, value))
        {
            return BreakdownStateType.Outdone;
        }

        return BreakdownStateType.Counted;
    }

    // Whether another awake line of the modifier's group does more to the attribute the same way, or as much and came first.
    private static bool IsOutdone(Sheet sheet, int item, int line, float value)
    {
        ModifierDefinition definition = sheet.Items[item].Definition;
        ModifierLine asked = definition.Lines[line];
        if (asked.Op == ModifierOpType.Set)
        {
            return false;
        }

        float neutral = 0;
        if (asked.Op == ModifierOpType.Times)
        {
            neutral = 1;
        }

        float gain = value - neutral;
        for (int i = 0; i < sheet.Count; i++)
        {
            ref AppliedModifier other = ref sheet.Items[i];
            if (other.Definition.Group != definition.Group)
            {
                continue;
            }

            ModifierLine[] lines = other.Definition.Lines;
            for (int l = 0; l < lines.Length; l++)
            {
                bool same = i == item && l == line;
                if (same || lines[l].Op != asked.Op || lines[l].Attribute.Value != asked.Attribute.Value || !other.IsLineAwake(l))
                {
                    continue;
                }

                float otherGain = lines[l].GetValue(other.Level) - neutral;
                bool sameWay = otherGain > 0 == gain > 0;
                bool earlier = i < item || (i == item && l < line);
                float more = MathF.Abs(otherGain) - MathF.Abs(gain);
                if (sameWay && (more > 0 || (more == 0 && earlier)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static void Add(List<BreakdownLine>? lines, LocalizedText name, ModifierOpType op, float value)
    {
        if (lines is not null)
        {
            BreakdownLine line = new BreakdownLine(name, op, value);
            lines.Add(line);
        }
    }

    // Every line that counted but the one that set the number last.
    private static void Override(List<BreakdownLine>? lines, int first, int setAt)
    {
        if (lines is null)
        {
            return;
        }

        for (int i = first; i < lines.Count; i++)
        {
            BreakdownLine line = lines[i];
            if (i != setAt && line.State == BreakdownStateType.Counted)
            {
                line.State = BreakdownStateType.Overridden;
                lines[i] = line;
            }
        }
    }
}
