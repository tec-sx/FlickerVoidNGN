using System;
using System.Collections.ObjectModel;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Interface.UI.Hud;

/// <summary>
/// Short notes of what just happened (an item taken, a quest begun, a save written), the oldest first, each leaving after its time
/// of the HUD showing; a new one past those shown pushes the oldest out. A kit's panel shows <see cref="Slots"/>, always
/// <see cref="Shown"/> of them, filled in place, so the panel's list makes no element as notes come and go.
/// </summary>
public sealed class NoteQueue
{
    private readonly TextManager _texts;
    private readonly ObservableCollection<Note> _slots = new ObservableCollection<Note>();
    private LocalizedText[] _said;
    private LocalizedText[] _words;
    private string?[] _icons;
    private float[] _remaining;
    private int _count;

    internal NoteQueue(TextManager texts)
    {
        _texts = texts;
        _said = Array.Empty<LocalizedText>();
        _words = Array.Empty<LocalizedText>();
        _icons = Array.Empty<string?>();
        _remaining = Array.Empty<float>();
        Shown = 3;
        texts.CultureChanged += OnCultureChanged;
    }

    /// <summary>The notes on show, oldest first; a slot with no note in it is not shown.</summary>
    public ObservableCollection<Note> Slots
    {
        get
        {
            return _slots;
        }
    }

    /// <summary>How many notes are in the slots.</summary>
    public int Count
    {
        get
        {
            return _count;
        }
    }

    /// <summary>How many show at once, at least one; 3 unless set. Fewer keeps the newest.</summary>
    public int Shown
    {
        get
        {
            return _slots.Count;
        }
        set
        {
            if (value < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "At least one note shows.");
            }

            int keep = Math.Min(_count, value);
            int drop = _count - keep;
            LocalizedText[] said = new LocalizedText[value];
            LocalizedText[] words = new LocalizedText[value];
            string?[] icons = new string?[value];
            float[] remaining = new float[value];
            Array.Copy(_said, drop, said, 0, keep);
            Array.Copy(_words, drop, words, 0, keep);
            Array.Copy(_icons, drop, icons, 0, keep);
            Array.Copy(_remaining, drop, remaining, 0, keep);
            _said = said;
            _words = words;
            _icons = icons;
            _remaining = remaining;
            _count = keep;
            while (_slots.Count > value)
            {
                _slots.RemoveAt(_slots.Count - 1);
            }

            while (_slots.Count < value)
            {
                _slots.Add(new Note());
            }

            Fill();
        }
    }

    /// <summary>Notes the text, in the chosen language, with the icon the kit's panel shows by its name, for the seconds.</summary>
    public void Post(in LocalizedText text, string? icon, float seconds)
    {
        LocalizedText none = default;
        Post(in text, in none, icon, seconds);
    }

    /// <summary>Notes the text and what happened to it (the word, such as TAKEN), with the icon, for the seconds.</summary>
    public void Post(in LocalizedText text, in LocalizedText word, string? icon, float seconds)
    {
        if (!(seconds > 0))
        {
            throw new ArgumentOutOfRangeException(nameof(seconds), "A note shows for some time.");
        }

        if (_count == _said.Length)
        {
            Drop(0);
        }

        _said[_count] = text;
        _words[_count] = word;
        _icons[_count] = icon;
        _remaining[_count] = seconds;
        _count++;
        Fill();
    }

    /// <summary>Takes every note off, as a load starts the notes anew.</summary>
    public void Clear()
    {
        for (int i = 0; i < _count; i++)
        {
            _said[i] = default;
            _words[i] = default;
            _icons[i] = null;
        }

        _count = 0;
        Fill();
    }

    internal void Update(float seconds)
    {
        bool left = false;
        for (int i = _count - 1; i >= 0; i--)
        {
            _remaining[i] -= seconds;
            if (_remaining[i] <= 0)
            {
                Drop(i);
                left = true;
            }
        }

        if (left)
        {
            Fill();
        }
    }

    internal void Dispose()
    {
        _texts.CultureChanged -= OnCultureChanged;
    }

    private void Drop(int index)
    {
        int after = _count - index - 1;
        Array.Copy(_said, index + 1, _said, index, after);
        Array.Copy(_words, index + 1, _words, index, after);
        Array.Copy(_icons, index + 1, _icons, index, after);
        Array.Copy(_remaining, index + 1, _remaining, index, after);
        _count--;
        _said[_count] = default;
        _words[_count] = default;
        _icons[_count] = null;
    }

    private void Fill()
    {
        for (int i = 0; i < _slots.Count; i++)
        {
            Note slot = _slots[i];
            if (i < _count)
            {
                string text = _texts.Get(in _said[i]);
                string word = string.Empty;
                if (!_words[i].IsEmpty)
                {
                    word = _texts.Get(in _words[i]);
                }

                slot.Fill(text, word, _icons[i], true);
            }
            else
            {
                slot.Fill(string.Empty, string.Empty, null, false);
            }
        }
    }

    private void OnCultureChanged()
    {
        Fill();
    }
}
