using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses.Subjects;

/// <summary>
/// The marks a game's people witness on each other, its settings' (up to 64, a bit each): a lasting one is a tag the game grants, such
/// as a drawn weapon's; an act is the same tag shown for some seconds, such as a theft's.
/// </summary>
public sealed class MarkList
{
    public const int MostMarks = 64;
    private const int MostShown = 64;

    private readonly TagTable _tags;
    private readonly SensesSettings _settings;
    private readonly List<ShownMark> _shown = new List<ShownMark>(MostShown);

    internal MarkList(TagTable tags, SensesSettings settings)
    {
        _tags = tags;
        _settings = settings;
    }

    public int Count
    {
        get
        {
            return _settings.Marks.Count;
        }
    }

    internal ReadOnlySpan<ShownMark> Shown
    {
        get
        {
            return CollectionsMarshal.AsSpan(_shown);
        }
    }

    /// <summary>Told as the subject's marks change, so it is sampled at once.</summary>
    internal SubjectTable? Subjects { get; set; }

    public Tag GetTag(int index)
    {
        return _settings.Marks[index].Tag;
    }

    /// <summary>The metres from which the mark is witnessed.</summary>
    public float GetRange(int index)
    {
        return _settings.Marks[index].Number;
    }

    /// <summary>Its number among the settings' marks, -1 when they don't list it.</summary>
    public int IndexOf(Tag mark)
    {
        for (int i = 0; i < _settings.Marks.Count; i++)
        {
            if (_settings.Marks[i].Tag == mark)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Has the subject carry the mark for as many seconds of the senses' time, done to <paramref name="about"/> when it is an act on somebody or something.</summary>
    public void Show(Entity subject, Tag mark, Entity about, float seconds)
    {
        if (subject.IsNone || mark.IsNone)
        {
            return;
        }

        if (_shown.Count == MostShown)
        {
            End(0);
        }

        _tags.Hold(subject, mark);
        _shown.Add(new ShownMark(subject, mark, about, seconds));
        Subjects?.Refresh(subject);
    }

    /// <summary>What the subject did it to; none for a lasting mark.</summary>
    internal Entity FindAbout(Entity subject, Tag mark)
    {
        for (int i = _shown.Count - 1; i >= 0; i--)
        {
            if (_shown[i].Subject == subject && _shown[i].Mark == mark)
            {
                return _shown[i].About;
            }
        }

        return Entity.None;
    }

    internal ulong FindCarried(Entity subject)
    {
        ulong marks = 0;
        for (int i = 0; i < _settings.Marks.Count; i++)
        {
            if (_tags.Has(subject, _settings.Marks[i].Tag))
            {
                marks |= 1ul << i;
            }
        }

        return marks;
    }

    internal void Update(float seconds)
    {
        for (int i = _shown.Count - 1; i >= 0; i--)
        {
            ShownMark shown = _shown[i];
            float left = shown.Left - seconds;
            if (left <= 0)
            {
                End(i);
                continue;
            }

            _shown[i] = new ShownMark(shown.Subject, shown.Mark, shown.About, left);
        }
    }

    internal void Clear()
    {
        for (int i = _shown.Count - 1; i >= 0; i--)
        {
            End(i);
        }
    }

    // A destroyed subject's tags are gone already.
    internal void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = _shown.Count - 1; i >= 0; i--)
        {
            if (destroyed.Contains(_shown[i].Subject))
            {
                _shown.RemoveAt(i);
            }
        }
    }

    private void End(int index)
    {
        ShownMark shown = _shown[index];
        _shown.RemoveAt(index);
        _tags.LetGo(shown.Subject, shown.Mark);
        Subjects?.Refresh(shown.Subject);
    }
}
