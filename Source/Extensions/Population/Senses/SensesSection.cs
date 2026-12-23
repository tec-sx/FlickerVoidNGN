using System;
using System.Collections.Generic;
using Straylight.Extensions.Senses.Subjects;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;

namespace Straylight.Extensions.Senses;

/// <summary>What a save keeps of the senses beside each perceiver's mind: who holds them, and the marks shown with the time each has left.</summary>
internal sealed class SensesSection : SaveSection
{
    private readonly List<Tag> _holds;
    private readonly MarkList _marks;
    private readonly EntityNames _names;

    public SensesSection(List<Tag> holds, MarkList marks, EntityNames names)
    {
        _holds = holds;
        _marks = marks;
        _names = names;
    }

    public override string Name
    {
        get
        {
            return "senses";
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
        writer.Write(_holds.Count);
        for (int i = 0; i < _holds.Count; i++)
        {
            writer.Write(_holds[i]);
        }

        ReadOnlySpan<ShownMark> shown = _marks.Shown;
        writer.Write(shown.Length);
        for (int i = 0; i < shown.Length; i++)
        {
            writer.Write(_names.GetId(shown[i].Subject));
            writer.Write(shown[i].Mark);
            EntityId about = EntityId.None;
            if (!shown[i].About.IsNone)
            {
                about = _names.GetId(shown[i].About);
            }

            writer.Write(about);
            writer.Write(shown[i].Left);
        }
    }

    public override void Read(ref SaveReader reader, int version)
    {
        Reset();
        int holds = reader.ReadCount(1);
        for (int i = 0; i < holds; i++)
        {
            Tag reason = reader.ReadTag();
            if (!reason.IsNone)
            {
                _holds.Add(reason);
            }
        }

        int shown = reader.ReadCount(1);
        for (int i = 0; i < shown; i++)
        {
            Entity subject = _names.Find(reader.ReadId());
            Tag mark = reader.ReadTag();
            Entity about = _names.Find(reader.ReadId());
            float left = reader.ReadNumber();
            _marks.Show(subject, mark, about, left);
        }
    }

    public override void Reset()
    {
        _holds.Clear();
        _marks.Clear();
    }
}
