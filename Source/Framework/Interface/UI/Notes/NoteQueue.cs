using System;
using System.Collections.Generic;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Texts;

namespace Straylight.Framework.UI.Notes;

/// <summary>
/// Short notes of what just happened (an item taken, a quest begun, a save written), the oldest first, each leaving after its time on
/// show; a new one past the most shown pushes the oldest out.
/// </summary>
public sealed partial class NoteQueue : ViewModel
{
    /// <summary>Whether the notes wait, as while nobody sees them.</summary>
    public bool IsHeld;

    private readonly List<Note> _notes = new List<Note>();
    private int _most = 3;

    internal NoteQueue()
    {
    }

    /// <summary>The notes on show, oldest first.</summary>
    public IReadOnlyList<Note> Notes
    {
        get
        {
            return _notes;
        }
    }

    /// <summary>How many show at once, at least one; 3 unless set. Fewer keeps the newest.</summary>
    public int Most
    {
        get
        {
            return _most;
        }

        set
        {
            if (value < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "At least one note shows.");
            }

            _most = value;
            PushOut();
        }
    }

    /// <summary>Notes a text, with the icon the views know by its name, for the seconds.</summary>
    public void Post(in LocalizedText text, string? icon, float seconds)
    {
        Post(text, LocalizedText.Empty, icon, seconds);
    }

    /// <summary>Notes a text and what happened to it (the word, such as TAKEN), with the icon, for the seconds.</summary>
    public void Post(in LocalizedText text, in LocalizedText word, string? icon, float seconds)
    {
        if (!(seconds > 0))
        {
            throw new ArgumentOutOfRangeException(nameof(seconds), "A note shows for some time.");
        }

        Note note = new Note(text, word, icon, seconds);
        _notes.Add(note);
        PushOut();
        Changed();
    }

    /// <summary>Takes every note off, as a load starts the notes anew.</summary>
    public void Clear()
    {
        _notes.Clear();
        Changed();
    }

    internal void Update(float seconds)
    {
        if (IsHeld)
        {
            return;
        }

        for (int i = _notes.Count - 1; i >= 0; i--)
        {
            Note note = _notes[i];
            note.SecondsLeft -= seconds;
            if (note.SecondsLeft <= 0)
            {
                _notes.RemoveAt(i);
                Changed();
            }
        }
    }

    private void PushOut()
    {
        int over = _notes.Count - _most;
        if (over > 0)
        {
            _notes.RemoveRange(0, over);
            Changed();
        }
    }
}
