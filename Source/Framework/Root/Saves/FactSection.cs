using System.Collections.Generic;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Saves;

/// <summary>
/// The facts' share of a save: the game facts that differ from their start, by name, and the facts about entities, by name and
/// file id. A fact left at its start is not kept, so a start changed in a later version of the game still counts.
/// </summary>
public sealed class FactSection : SaveSection
{
    private readonly FactDatabase _facts;

    public FactSection(FactDatabase facts)
    {
        _facts = facts;
    }

    public override string Name
    {
        get
        {
            return "facts";
        }
    }

    public override int Version
    {
        get
        {
            return 1;
        }
    }

    public override void Write(SaveWriter writer)
    {
        System.ReadOnlySpan<FactValue> values = _facts.Values;
        int changed = 0;
        for (int slot = 0; slot < values.Length; slot++)
        {
            if (values[slot] != _facts.GetStart(slot))
            {
                changed++;
            }
        }

        writer.Write(changed);
        for (int slot = 0; slot < values.Length; slot++)
        {
            if (values[slot] != _facts.GetStart(slot))
            {
                writer.Write(_facts.GetFact(slot));
                writer.Write(values[slot]);
            }
        }

        int tables = 0;
        for (int index = 1; index < _facts.SubjectTableCount; index++)
        {
            Dictionary<EntityId, FactValue>? table = _facts.GetSubjects(index);
            if (table != null && table.Count > 0)
            {
                tables++;
            }
        }

        writer.Write(tables);
        for (int index = 1; index < _facts.SubjectTableCount; index++)
        {
            Dictionary<EntityId, FactValue>? table = _facts.GetSubjects(index);
            if (table == null || table.Count == 0)
            {
                continue;
            }

            writer.Write(new Tag(index));
            writer.Write(table.Count);
            foreach (KeyValuePair<EntityId, FactValue> pair in table)
            {
                writer.Write(pair.Key);
                writer.Write(pair.Value);
            }
        }
    }

    public override void Read(ref SaveReader reader, int version)
    {
        _facts.Reset();
        int changed = reader.ReadInt();
        for (int i = 0; i < changed; i++)
        {
            Tag fact = reader.ReadTag();
            FactValue value = reader.ReadFact();
            if (!fact.IsNone)
            {
                _facts.Set(fact, value);
            }
        }

        int tables = reader.ReadInt();
        for (int t = 0; t < tables; t++)
        {
            Tag fact = reader.ReadTag();
            int count = reader.ReadInt();
            for (int i = 0; i < count; i++)
            {
                EntityId subject = reader.ReadId();
                FactValue value = reader.ReadFact();
                if (!fact.IsNone)
                {
                    _facts.Set(fact, subject, value);
                }
            }
        }
    }

    public override void Reset()
    {
        _facts.Reset();
    }
}
