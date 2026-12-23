using System;
using System.Text.Json;
using Straylight.Extensions.Senses.Subjects;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Perception;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Senses.Awareness;

/// <summary>
/// A perceiver's senses in scene files: <c>"senses": { "focusAngle": 60, "periphery": 0.5, "smellRange": 0, "noticeSeconds": 1.5,
/// "holdSeconds": 2, "loseSeconds": 3, "calmSeconds": 20, "rememberHours": 24, "watch": true, "circle": "Circle.Inn", "tellRange": 6 }</c>
/// beside its <c>perceiver</c>, all left out at will; the angle in degrees, 0 seconds never calms and 0 hours never forgets. Saves
/// keep what each has in mind and how keen it is.
/// </summary>
internal sealed class SensesKind : ComponentKind
{
    public const string Key = "senses";

    private readonly AwarenessTable _awareness;
    private readonly SubjectTable _subjects;
    private readonly MarkList _marks;
    private readonly PerceptionTable _perception;
    private readonly TagRegistry _tags;

    public SensesKind(AwarenessTable awareness, SubjectTable subjects, MarkList marks, PerceptionTable perception, TagRegistry tags)
        : base(Key, 21)
    {
        BelongsToWorld = true;
        _awareness = awareness;
        _subjects = subjects;
        _marks = marks;
        _perception = perception;
        _tags = tags;
        SetRange("focusAngle", 1, 360);
        SetRange("periphery", 0, 1);
        SetRange("smellRange", 0, PerceptionTable.MostRange);
        SetRange("noticeSeconds", 0.05, 60);
        SetRange("holdSeconds", 0, 600);
        SetRange("loseSeconds", 0, 600);
        SetRange("calmSeconds", 0, 3600);
        SetRange("rememberHours", 0, 100000);
        SetRange("tellRange", 0, 50);
        SetTag("circle");
        SetDefaults("{ \"focusAngle\": 60, \"periphery\": 0.5, \"smellRange\": 0, \"noticeSeconds\": 1.5, \"holdSeconds\": 2, \"loseSeconds\": 3, \"calmSeconds\": 20, \"rememberHours\": 24, \"watch\": true, \"circle\": \"\", \"tellRange\": 6 }");
    }

    public override bool IsSaved
    {
        get
        {
            return true;
        }
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);
            SensesDescription description = SensesDescription.Default();
            float focus = fields.Number("focusAngle"u8, float.RadiansToDegrees(description.FocusAngle));
            description.FocusAngle = float.DegreesToRadians(focus);
            description.Periphery = fields.Number("periphery"u8, description.Periphery);
            description.SmellRange = fields.Number("smellRange"u8, description.SmellRange);
            description.NoticeSeconds = fields.Number("noticeSeconds"u8, description.NoticeSeconds);
            description.HoldSeconds = fields.Number("holdSeconds"u8, description.HoldSeconds);
            description.LoseSeconds = fields.Number("loseSeconds"u8, description.LoseSeconds);
            description.CalmSeconds = fields.Number("calmSeconds"u8, description.CalmSeconds);
            description.RememberHours = fields.Number("rememberHours"u8, description.RememberHours);
            description.Watch = fields.Switch("watch"u8, description.Watch);
            description.Circle = fields.KnownTag("circle"u8, context.Tags);
            description.TellRange = fields.Number("tellRange"u8, description.TellRange);
            if (!_perception.IsPerceiver(entities[i]))
            {
                fields.TellWhole("needs a perceiver on the same entity, so it does nothing.");
            }
            else if (description.FocusAngle > _perception.GetPerceiver(entities[i]).SightAngle + 1e-4f)
            {
                fields.Tell("focusAngle"u8, "is wider than its perceiver's sightAngle, so it sees its whole view as well as it can.");
            }

            _awareness.Add(entities[i], in description);
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        SensesDescription description = _awareness.GetDescription(entity);
        writer.WriteStartObject();
        writer.WriteNumber("focusAngle", MathF.Round(float.RadiansToDegrees(description.FocusAngle), 3));
        writer.WriteNumber("periphery", description.Periphery);
        writer.WriteNumber("smellRange", description.SmellRange);
        writer.WriteNumber("noticeSeconds", description.NoticeSeconds);
        writer.WriteNumber("holdSeconds", description.HoldSeconds);
        writer.WriteNumber("loseSeconds", description.LoseSeconds);
        writer.WriteNumber("calmSeconds", description.CalmSeconds);
        writer.WriteNumber("rememberHours", description.RememberHours);
        writer.WriteBoolean("watch", description.Watch);
        if (!description.Circle.IsNone)
        {
            writer.WriteString("circle", _tags.GetName(description.Circle));
        }

        writer.WriteNumber("tellRange", description.TellRange);
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _awareness.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        _awareness.Remove(entity);
    }

    // For all that the senses keep of an entity, whether or not it perceives.
    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        _awareness.RemoveDestroyed(destroyed);
        _subjects.RemoveDestroyed(destroyed);
        _marks.RemoveDestroyed(destroyed);
    }

    public override void Save(ReadOnlySpan<Entity> entities, EntityNames names, SaveWriter writer)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            Entity entity = entities[i];
            if (!_awareness.Has(entity))
            {
                continue;
            }

            ReadOnlySpan<AwarenessRecord> records = _awareness.GetRecords(entity);
            float sight = _awareness.GetSightAcuity(entity);
            float hearing = _awareness.GetHearingAcuity(entity);
            if (records.Length == 0 && sight == 1 && hearing == 1)
            {
                continue;
            }

            writer.Write(names.GetId(entity));
            writer.Write(sight);
            writer.Write(hearing);
            writer.Write(records.Length);
            for (int r = 0; r < records.Length; r++)
            {
                Write(writer, names, in records[r]);
            }
        }
    }

    // The senses of the entities the save has nothing of are as they were made: a load reads the scene anew first.
    public override void Load(ReadOnlySpan<Entity> entities, EntityNames names, ref SaveReader reader)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            if (_awareness.Has(entities[i]))
            {
                SensesDescription description = _awareness.GetDescription(entities[i]);
                _awareness.Add(entities[i], in description);
            }
        }

        while (!reader.IsAtEnd)
        {
            Entity perceiver = names.Find(reader.ReadId());
            float sight = reader.ReadNumber();
            float hearing = reader.ReadNumber();
            int count = reader.ReadInt();
            int row = -1;
            if (!perceiver.IsNone)
            {
                row = _awareness.FindRow(perceiver);
            }

            if (row >= 0)
            {
                _awareness.SetAcuity(perceiver, sight, hearing);
            }

            for (int r = 0; r < count; r++)
            {
                AwarenessRecord record;
                bool isWhole = TryRead(ref reader, names, out record);
                record.Perceiver = perceiver;
                if (row >= 0 && isWhole)
                {
                    _awareness.Restore(row, in record);
                }
            }
        }
    }

    // The marks go by their names, so the settings may list them in another order by the time the save is read.
    private void Write(SaveWriter writer, EntityNames names, in AwarenessRecord record)
    {
        writer.Write(!record.Subject.IsNone);
        writer.Write(IdOf(names, record.Subject));
        writer.Write(IdOf(names, record.From));
        writer.Write(record.Kind);
        writer.Write(record.Point.X);
        writer.Write(record.Point.Y);
        writer.Write(record.Point.Z);
        writer.Write(record.Level);
        writer.Write(record.Unsensed);
        writer.Write(record.Hours);
        writer.Write((byte)record.Stage);
        writer.Write((byte)record.Sense);
        writer.Write(record.Hops);
        writer.Write(record.IsKnown);
        writer.Write(record.IsKept);
        writer.Write(record.IsFollowed);
        writer.Write(System.Numerics.BitOperations.PopCount(record.Marks));
        for (int i = 0; i < _marks.Count; i++)
        {
            if ((record.Marks & (1ul << i)) != 0)
            {
                writer.Write(_marks.GetTag(i));
            }
        }
    }

    // False for a record of one that is no more.
    private bool TryRead(ref SaveReader reader, EntityNames names, out AwarenessRecord record)
    {
        record = new AwarenessRecord();
        bool hasSubject = reader.ReadBool();
        record.Subject = names.Find(reader.ReadId());
        record.From = names.Find(reader.ReadId());
        record.Kind = reader.ReadTag();
        record.Point.X = reader.ReadNumber();
        record.Point.Y = reader.ReadNumber();
        record.Point.Z = reader.ReadNumber();
        record.Level = reader.ReadNumber();
        record.Unsensed = reader.ReadNumber();
        record.Hours = reader.ReadDouble();
        record.Stage = (AwarenessType)Math.Min(reader.ReadByte(), (byte)AwarenessType.Sure);
        record.Sense = (SenseType)Math.Min(reader.ReadByte(), (byte)SenseType.Told);
        record.Hops = reader.ReadByte();
        record.IsKnown = reader.ReadBool();
        record.IsKept = reader.ReadBool();
        record.IsFollowed = reader.ReadBool();
        int marks = reader.ReadInt();
        for (int i = 0; i < marks; i++)
        {
            int mark = _marks.IndexOf(reader.ReadTag());
            if (mark >= 0)
            {
                record.Marks |= 1ul << mark;
            }
        }

        return !hasSubject || !record.Subject.IsNone;
    }

    private static EntityId IdOf(EntityNames names, Entity entity)
    {
        if (entity.IsNone)
        {
            return EntityId.None;
        }

        return names.GetId(entity);
    }
}
