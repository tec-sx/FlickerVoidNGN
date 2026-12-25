using System.Collections.Generic;
using Straylight.Framework.Elements.Markup;

namespace Straylight.Framework.Elements;

/// <summary>What is wrong with the views and styles in use, each told once: the interface goes on without what is wrong.</summary>
public sealed class ViewProblems
{
    private readonly List<string> _messages = new List<string>();
    private readonly List<MarkupException?> _places = new List<MarkupException?>();

    public IReadOnlyList<string> Messages
    {
        get
        {
            return _messages;
        }
    }

    /// <summary>Goes up with every new one, and as they are forgotten.</summary>
    public int Version { get; private set; }

    /// <summary>What is wrong at one of the messages with its file and line, or null where it is no file's.</summary>
    public MarkupException? GetPlace(int message)
    {
        return _places[message];
    }

    public void Add(string message)
    {
        Add(message, null);
    }

    /// <summary>Adds what is wrong in a file.</summary>
    public void Add(MarkupException wrong)
    {
        Add(wrong.Message, wrong);
    }

    public void Clear()
    {
        if (_messages.Count > 0)
        {
            _messages.Clear();
            _places.Clear();
            Version++;
        }
    }

    internal void Add(MarkupAttribute place, string problem)
    {
        MarkupException told = new MarkupException(place, problem);
        Add(told);
    }

    private void Add(string message, MarkupException? place)
    {
        if (!_messages.Contains(message))
        {
            _messages.Add(message);
            _places.Add(place);
            Version++;
        }
    }
}
